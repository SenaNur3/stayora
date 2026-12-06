using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Stayora.Domain;
using Stayora.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, log) => log.MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .WriteTo.Console(new RenderedCompactJsonFormatter()));
builder.Services.AddDbContext<StayoraDb>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Database")));
builder.Services.AddHostedService<EventWorker>();
builder.Services.AddSingleton<WorkerStatus>();
var app = builder.Build();
app.MapGet("/health", (WorkerStatus status) => status.Connected ? Results.Ok() : Results.StatusCode(503));
await app.RunAsync();

sealed class WorkerStatus
{
    public volatile bool Connected;
}

sealed class EventWorker(IServiceScopeFactory scopes, IConfiguration config, WorkerStatus status, ILogger<EventWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunConnectionAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Event worker connection failed"); }
            finally { status.Connected = false; }

            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }

    private async Task RunConnectionAsync(CancellationToken ct)
    {
        await using var connection = await Broker.Create(config["RabbitMq:Url"]!).CreateConnectionAsync(ct);
        await using var publisher = await connection.CreateChannelAsync(new CreateChannelOptions(true, true), ct);
        await using var receiver = await connection.CreateChannelAsync(cancellationToken: ct);
        await Broker.DeclareAsync(publisher, ct);
        await receiver.BasicQosAsync(0, 8, false, ct);
        var consumer = new AsyncEventingBasicConsumer(receiver);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                var message = JsonSerializer.Deserialize<OutboxMessage>(delivery.Body.Span)
                    ?? throw new JsonException("Missing outbox message");
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<StayoraDb>();
                var body = message.Type switch
                {
                    "ReservationCreated" => $"{message.Reference} numaralı rezervasyonunuz incelemeye alındı.",
                    "ReservationConfirmed" => $"{message.Reference} numaralı rezervasyonunuz onaylandı.",
                    "ReservationRejected" => $"{message.Reference} numaralı rezervasyonunuz reddedildi.",
                    "ReservationCancelled" => $"{message.Reference} numaralı rezervasyonunuz iptal edildi.",
                    "ReservationCompleted" => $"{message.Reference} numaralı konaklamanız tamamlandı.",
                    "UserRegistered" => "Stayora’ya hoş geldiniz.",
                    "HotelCreated" => $"Yeni tesis eklendi: {message.Reference}.",
                    _ => throw new JsonException("Unknown event type")
                };
                await InsertNotificationAsync(db, message, body, ct);
                await receiver.BasicAckAsync(delivery.DeliveryTag, false, ct);
                logger.LogInformation("Processed {EventType} {EventId}", message.Type, message.Id);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Event delivery failed {MessageId}", delivery.BasicProperties.MessageId);
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
                await receiver.BasicNackAsync(delivery.DeliveryTag, false, ex is not JsonException, ct);
            }
        };

        await receiver.BasicConsumeAsync(Broker.Queue, false, consumer, ct);
        status.Connected = true;
        while (connection.IsOpen && receiver.IsOpen && publisher.IsOpen && !ct.IsCancellationRequested)
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<StayoraDb>();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var batch = await db.Outbox.FromSqlRaw("""
                SELECT * FROM stayora."Outbox" WHERE "PublishedAt" IS NULL
                ORDER BY "CreatedAt" LIMIT 20 FOR UPDATE SKIP LOCKED
                """).ToListAsync(ct);
            foreach (var message in batch)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                await publisher.BasicPublishAsync("", Broker.Queue, true,
                    new BasicProperties { Persistent = true, MessageId = message.Id.ToString(), ContentType = "application/json" },
                    JsonSerializer.SerializeToUtf8Bytes(message), timeout.Token);
                message.PublishedAt = DateTimeOffset.UtcNow;
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            if (batch.Count < 20) await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }

    private static Task<int> InsertNotificationAsync(StayoraDb db, OutboxMessage message, string body, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO stayora."Notifications" ("Id","UserId","Type","Message","CreatedAt")
            VALUES ({message.Id},{message.UserId},{message.Type},{body},{message.CreatedAt})
            ON CONFLICT ("Id") DO NOTHING
            """, ct);

}

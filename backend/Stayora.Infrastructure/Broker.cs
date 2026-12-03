using RabbitMQ.Client;

namespace Stayora.Infrastructure;

public static class Broker
{
    public const string Queue = "stayora.events";
    public const string DeadQueue = "stayora.events.dead";

    public static ConnectionFactory Create(string url) => new()
    {
        Uri = new Uri(url),
        AutomaticRecoveryEnabled = false,
        RequestedConnectionTimeout = TimeSpan.FromSeconds(4)
    };

    public static async Task DeclareAsync(IChannel channel, CancellationToken ct)
    {
        await channel.QueueDeclareAsync(DeadQueue, true, false, false, cancellationToken: ct);
        await channel.QueueDeclareAsync(Queue, true, false, false, new Dictionary<string, object?>
        {
            ["x-queue-type"] = "quorum",
            ["x-delivery-limit"] = 4,
            ["x-dead-letter-exchange"] = "",
            ["x-dead-letter-routing-key"] = DeadQueue,
            ["x-dead-letter-strategy"] = "at-least-once",
            ["x-overflow"] = "reject-publish"
        }, cancellationToken: ct);
    }
}

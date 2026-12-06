using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.DataProtection;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Serilog;
using StackExchange.Redis;
using Stayora.API;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var secret = config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt__Key is required.");
if (Encoding.UTF8.GetByteCount(secret) < 32) throw new InvalidOperationException("Jwt__Key must have at least 32 bytes.");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

builder.Host.UseSerilog((_, log) => log.MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext().WriteTo.Console(new RenderedCompactJsonFormatter()));
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.AddDbContext<StayoraDb>(options => options.UseNpgsql(
    config.GetConnectionString("Database"), postgres => postgres.MigrationsHistoryTable("__Migrations", "stayora")));
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(config["Redis:Connection"] ?? "localhost:6379");
    options.AbortOnConnectFail = false;
    options.ConnectTimeout = 2000;
    options.AsyncTimeout = 1000;
    options.BacklogPolicy = BacklogPolicy.FailFast;
    return ConnectionMultiplexer.Connect(options);
});
builder.Services.AddSingleton<Cache>();
builder.Services.AddSingleton(signingKey);
builder.Services.AddScoped<IdentityService>();
builder.Services.AddScoped<Access>();
builder.Services.AddScoped<RegisterValidator>();
builder.Services.AddScoped<BookingValidator>();
builder.Services.AddHttpClient();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "Stayora API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.OpenApiSecurityScheme()
    {
        Type = Microsoft.OpenApi.SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(document => new Microsoft.OpenApi.OpenApiSecurityRequirement
    {
        [new Microsoft.OpenApi.OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new()
    {
        ValidateIssuer = true, ValidIssuer = "stayora",
        ValidateAudience = true, ValidAudience = "stayora-api",
        ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(10), RoleClaimType = "role", NameClaimType = "sub"
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var subject = context.Principal?.FindFirstValue("sub");
            var session = context.Principal?.FindFirstValue("sid");
            var role = context.Principal?.FindFirstValue("role");
            if (!Guid.TryParse(subject, out var id) || !Guid.TryParse(session, out var family))
            {
                context.Fail("Invalid session");
                return;
            }
            var db = context.HttpContext.RequestServices.GetRequiredService<StayoraDb>();
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, context.HttpContext.RequestAborted);
            var now = DateTimeOffset.UtcNow;
            if (user is null || !user.Active || user.Role.ToString() != role ||
                !await db.RefreshTokens.AnyAsync(x => x.FamilyId == family && x.UserId == id && x.RevokedAt == null && x.ExpiresAt > now,
                    context.HttpContext.RequestAborted))
                context.Fail("Inactive session");
        }
    };
});
builder.Services.AddAuthorization();
var origins = (config["Web:Origins"] ?? "http://localhost:3000,http://localhost:3001").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
if (origins.Length == 0) throw new InvalidOperationException("At least one trusted web origin is required.");
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new() { AutoReplenishment = true, PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new() { AutoReplenishment = true, PermitLimit = 25, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
var demo = app.Environment.IsDevelopment() && config.GetValue<bool>("Demo:Enabled");
if (!app.Environment.IsDevelopment() && (secret.StartsWith("stayora-local-only-", StringComparison.Ordinal) ||
    !config.GetValue("Web:SecureCookies", true)))
    throw new InvalidOperationException("Production requires a unique JWT key and secure cookies.");
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    using var property = Serilog.Context.LogContext.PushProperty("CorrelationId", context.TraceIdentifier);
    await next();
});
app.UseSerilogRequestLogging();
app.UseExceptionHandler(error => error.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var pg = exception?.GetBaseException() as PostgresException;
    var (status, message) = exception switch
    {
        ApiError e => (e.Status, e.Message),
        ValidationException => (400, "Girdi doğrulanamadı."),
        BadHttpRequestException => (400, "İstek biçimi geçersiz."),
        _ when pg?.SqlState is "23505" or "23P01" or "40001" or "40P01" => (409, "Kayıt çakışması oluştu. Lütfen tekrar deneyin."),
        _ => (500, "İşlem sırasında bir hata oluştu.")
    };
    if (exception is ValidationException validation)
    {
        await Results.ValidationProblem(validation.Errors.GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()),
            title: "Form bilgilerini kontrol edin.").ExecuteAsync(context);
        return;
    }
    if (status == 500 && exception is not null)
    {
        try
        {
            await using var scope = context.RequestServices.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<StayoraDb>();
            var actor = Guid.TryParse(context.User.FindFirstValue("sub"), out var userId) ? userId : (Guid?)null;
            db.AuditLogs.Add(new AuditLog(Guid.NewGuid(), actor, "SystemError", "Request", context.TraceIdentifier,
                context.Connection.RemoteIpAddress?.ToString(), $"{context.Request.Method} · {exception.GetType().Name}", DateTimeOffset.UtcNow));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await db.SaveChangesAsync(timeout.Token);
        }
        catch (Exception auditError)
        {
            Log.Warning("Unable to persist system error audit ({ErrorType})", auditError.GetType().Name);
        }
    }
    await Results.Problem(title: message, statusCode: status,
        extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier }).ExecuteAsync(context);
}));
app.UseStatusCodePages();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment() || config.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }));
app.MapGet("/health/ready", async (StayoraDb db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { postgres = "ok" }) : Results.StatusCode(503));
app.MapGet("/health/redis", async (Cache cache) =>
{
    try { await cache.PingAsync(); return Results.Ok(); }
    catch (Exception ex) when (ex is RedisException or TimeoutException) { return Results.StatusCode(503); }
});
app.MapGet("/health/rabbitmq", async (CancellationToken ct) =>
{
    try
    {
        await using var connection = await Broker.Create(config["RabbitMq:Url"]!).CreateConnectionAsync(ct);
        return Results.Ok();
    }
    catch (Exception) when (!ct.IsCancellationRequested) { return Results.StatusCode(503); }
});

var api = app.MapGroup("/api/v1");
api.MapIdentity(origins);
api.MapCatalog();
api.MapReservations();
api.MapAdmin();
api.MapBlog();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<StayoraDb>();
    if (config.GetValue("Database:Migrate", true)) await db.Database.MigrateAsync();
    if (demo)
    {
        await DemoData.SeedAsync(db);
        await DemoData.ExtendCatalogAsync(db);
        await BlogSeed.AddAsync(db);
    }
    else if (config["Bootstrap:Email"] is { Length: > 0 } email)
        await DemoData.BootstrapAsync(db, scope.ServiceProvider.GetRequiredService<IdentityService>(), email, config["Bootstrap:Password"]);
}
await app.RunAsync();

public partial class Program;

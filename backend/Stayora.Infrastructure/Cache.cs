using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Stayora.Infrastructure;

public sealed class Cache(IConnectionMultiplexer redis, ILogger<Cache> logger)
{
    private const string VersionKey = "stayora:catalog:version";

    public async Task<T> GetAsync<T>(string key, Func<Task<T>> load, int seconds = 90)
    {
        var db = redis.GetDatabase();
        RedisKey? cacheKey = null;
        try
        {
            var version = await db.StringGetAsync(VersionKey);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            cacheKey = $"stayora:{version}:{hash}";
            var value = await db.StringGetAsync(cacheKey.Value);
            if (value.HasValue) return JsonSerializer.Deserialize<T>(value.ToString())!;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or JsonException)
        {
            logger.LogWarning("Redis cache lookup failed ({ErrorType})", ex.GetType().Name);
            cacheKey = null;
        }

        var result = await load();
        if (cacheKey is { } target)
        {
            try { await db.StringSetAsync(target, JsonSerializer.Serialize(result), TimeSpan.FromSeconds(seconds)); }
            catch (Exception ex) when (ex is RedisException or TimeoutException) { logger.LogWarning("Redis cache write failed ({ErrorType})", ex.GetType().Name); }
        }
        return result;
    }

    public async Task InvalidateAsync()
    {
        try { await redis.GetDatabase().StringSetAsync(VersionKey, Guid.NewGuid().ToString("N")); }
        catch (Exception ex) when (ex is RedisException or TimeoutException) { logger.LogWarning("Redis invalidation failed ({ErrorType}); entries will expire", ex.GetType().Name); }
    }

    public Task<TimeSpan> PingAsync() => redis.GetDatabase().PingAsync();
}

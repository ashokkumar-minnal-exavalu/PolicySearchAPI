using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PolicySearchApi.Infrastructure.Configuration;
using StackExchange.Redis;

namespace PolicySearchApi.Infrastructure.Cache;

/// <summary>
/// Real <see cref="IPolicyCache"/> backed by Azure Cache for Redis via the
/// StackExchange.Redis library. Values are stored as JSON strings.
/// </summary>
/// <remarks>
/// The wiring here is production-ready: connection, JSON (de)serialisation, TTL,
/// and "cache errors must never break a request" are all done. The only thing the
/// team may want to revisit is the serialisation options and key TTLs — marked
/// with TODO(team) below.
///
/// This class is registered ONLY when <c>UseMockData = false</c> (see Program.cs).
/// </remarks>
public sealed class RedisPolicyCache : IPolicyCache
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly IConnectionMultiplexer _redis;
  private readonly RedisOptions _options;
  private readonly ILogger<RedisPolicyCache> _logger;

  // These three parameters are all supplied by dependency injection:
  //  • IConnectionMultiplexer — the shared Redis connection (registered in Program.cs),
  //  • IOptions<RedisOptions>  — our bound "Redis" settings,
  //  • ILogger<...>            — a logger tagged with this class's name.
  public RedisPolicyCache(
    IConnectionMultiplexer redis,
    IOptions<RedisOptions> options,
    ILogger<RedisPolicyCache> logger)
  {
    _redis = redis;
    _options = options.Value;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class
  {
    try
    {
      IDatabase db = _redis.GetDatabase();
      RedisValue value = await db.StringGetAsync(key);
      if (value.IsNullOrEmpty)
      {
        return null; // cache miss
      }

      // TODO(team): if your cached payloads need custom converters (e.g. for
      // enums or dates), configure them on 'JsonOptions' above.
      // value.ToString() gives us the stored JSON string (non-null after the check above).
      return JsonSerializer.Deserialize<T>(value.ToString(), JsonOptions);
    }
    catch (Exception ex)
    {
      // The cache is an optimisation, not a source of truth. If Redis is down we
      // log and behave as a miss so the request still succeeds via ODS/SoR.
      _logger.LogWarning(ex, "Redis GET failed for key {Key}; treating as cache miss.", key);
      return null;
    }
  }

  /// <inheritdoc />
  public async Task SetAsync<T>(string key, T value, TimeSpan? ttl, CancellationToken cancellationToken) where T : class
  {
    try
    {
      IDatabase db = _redis.GetDatabase();
      string json = JsonSerializer.Serialize(value, JsonOptions);

      // TODO(team): tune per-type TTLs if needed (e.g. reference data can live
      // longer than policy data). The default comes from Redis:DefaultTtlSeconds.
      TimeSpan expiry = ttl ?? TimeSpan.FromSeconds(_options.DefaultTtlSeconds);
      await db.StringSetAsync(key, json, expiry);
    }
    catch (Exception ex)
    {
      // Writing to the cache must also never break the request.
      _logger.LogWarning(ex, "Redis SET failed for key {Key}; continuing without caching.", key);
    }
  }
}

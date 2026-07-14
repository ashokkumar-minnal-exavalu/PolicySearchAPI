using System.ComponentModel.DataAnnotations;

namespace PolicySearchApi.Infrastructure.Configuration;

/// <summary>
/// Strongly-typed settings for the Azure Cache (Redis) connection.
/// Bound from the <c>Redis</c> configuration section.
/// </summary>
public sealed class RedisOptions
{
  /// <summary>Configuration section name: <c>Redis</c>.</summary>
  public const string SectionName = "Redis";

  /// <summary>
  /// StackExchange.Redis connection string, e.g.
  /// <c>my-cache.redis.cache.windows.net:6380,ssl=True,abortConnect=False</c>.
  /// Prefer a Key Vault reference / Managed Identity over an inline access key.
  /// Left optional so mock mode can start with a blank value; ValidateOnStart
  /// in Program.cs checks it when <c>UseMockData=false</c>.
  /// </summary>
  public string ConnectionString { get; set; } = string.Empty;

  /// <summary>
  /// Default TTL (seconds) for cached values. Applies when callers pass <c>ttl: null</c>.
  /// Range: 1 – 86400 (1 second to 24 hours). Reference data uses its own 1-hour TTL.
  /// </summary>
  [Range(1, 86_400)]
  public int DefaultTtlSeconds { get; set; } = 300;

  /// <summary>
  /// Prefix added to every cache key: <c>{CacheKeyPrefix}:policy:{id}</c>.
  /// Use the environment name (e.g. <c>dev</c>, <c>prod</c>) to avoid key collisions
  /// when multiple environments share a Redis cluster.
  /// </summary>
  [MaxLength(64)]
  public string CacheKeyPrefix { get; set; } = "policy-api";
}

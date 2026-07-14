using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using PolicySearchApi.Infrastructure.Cache;
using PolicySearchApi.Infrastructure.Configuration;

namespace PolicySearchApi.Infrastructure.Mock;

/// <summary>
/// A mock <see cref="IPolicyCache"/> backed by a thread-safe in-process dictionary.
/// Used when <c>UseMockData = true</c> so the API runs without Azure Redis.
/// This implementation honours the ttl argument — entries expire
/// after the configured (or default) TTL. This lets local tests exercise the
/// cache-miss → ODS fallback path realistically by setting a short TTL in
/// <c>appsettings.Development.json</c> (<c>Redis:DefaultTtlSeconds: 5</c>).
/// The real implementation is <c>RedisPolicyCache</c>.
/// </summary>
public sealed class InMemoryPolicyCache : IPolicyCache
{
  private readonly int _defaultTtlSeconds;

  // Values are boxed as CacheEntry<object> to allow a single dictionary.
  private readonly ConcurrentDictionary<string, CacheEntry> _store = new();

  public InMemoryPolicyCache(IOptions<RedisOptions> options)
  {
    _defaultTtlSeconds = options.Value.DefaultTtlSeconds;
  }

  /// <inheritdoc />
  public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class
  {
    if (_store.TryGetValue(key, out CacheEntry? entry))
    {
      if (!entry.IsExpired)
      {
        return Task.FromResult(entry.Value as T);
      }
      // Lazy eviction: remove stale entry on access.
      _store.TryRemove(key, out _);
    }
    return Task.FromResult<T?>(null);
  }

  /// <inheritdoc />
  public Task SetAsync<T>(string key, T value, TimeSpan? ttl, CancellationToken cancellationToken) where T : class
  {
    TimeSpan expiry = ttl ?? TimeSpan.FromSeconds(_defaultTtlSeconds);
    _store[key] = new CacheEntry(value, DateTimeOffset.UtcNow.Add(expiry));
    return Task.CompletedTask;
  }

  // ── Private record ────────────────────────────────────────────────────────

  private sealed record CacheEntry(object Value, DateTimeOffset ExpiresAt)
  {
    public bool IsExpired => DateTimeOffset.UtcNow > ExpiresAt;
  }
}

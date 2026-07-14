namespace PolicySearchApi.Infrastructure.Cache;

/// <summary>
/// The "hot read" cache tier (diagram: Azure Cache / Redis, step ①). A generic,
/// typed key/value cache used by the read services to avoid hitting the database
/// on every request.
/// </summary>
/// <remarks>
/// This is an <c>interface</c> — a contract that says WHAT operations exist,
/// without saying HOW. Two classes implement it:
///   • <c>RedisPolicyCache</c>      — the real Redis client (production),
///   • <c>InMemoryPolicyCache</c>   — an in-process dictionary (mock / local dev).
/// Code depends on this interface, so we can swap implementations without changing
/// the callers. That is the heart of dependency injection.
///
/// The methods are generic (<c>&lt;T&gt;</c>): the same method caches any type,
/// serialising it to/from JSON. The <c>where T : class</c> constraint means T must
/// be a reference type (so <c>null</c> can represent "cache miss").
/// </remarks>
public interface IPolicyCache
{
  /// <summary>
  /// Returns the cached value for <paramref name="key"/>, or <c>null</c> on a miss.
  /// </summary>
  Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class;

  /// <summary>
  /// Stores <paramref name="value"/> under <paramref name="key"/>. If
  /// <paramref name="ttl"/> is null the cache's default TTL is used.
  /// </summary>
  Task SetAsync<T>(string key, T value, TimeSpan? ttl, CancellationToken cancellationToken) where T : class;
}

using Microsoft.Extensions.Options;
using PolicySearchApi.Infrastructure.Configuration;

namespace PolicySearchApi.Infrastructure.Cache;

/// <summary>
/// Builds cache key strings with a configurable environment prefix, preventing
/// key collisions when multiple environments share the same Redis cluster
/// (e.g. dev / staging co-tenant on one Azure Cache instance).
/// </summary>
/// <remarks>
/// Registered as a singleton in DI. Inject <see cref="CacheKeys"/> wherever
/// you need a key instead of building raw strings.
/// Key format: <c>{prefix}:{entity}:{id}</c>, e.g. <c>prod:policy:POL-1001</c>.
/// </remarks>
public sealed class CacheKeys
{
  private readonly string _prefix;

  /// <summary>
  /// Prefix is read from <c>Redis:CacheKeyPrefix</c> in config.
  /// Trailing colons are stripped; the class adds its own separator.
  /// </summary>
  public CacheKeys(IOptions<RedisOptions> options)
  {
    _prefix = options.Value.CacheKeyPrefix.TrimEnd(':');
  }

  /// <summary>Key for a single policy, e.g. <c>prod:policy:POL-1001</c>.</summary>
  public string Policy(string policyId) => $"{_prefix}:policy:{policyId}";

  /// <summary>Key for a policy's coverages list.</summary>
  public string Coverages(string policyId) => $"{_prefix}:coverages:{policyId}";

  /// <summary>Key for a policy's optional coverages list.</summary>
  public string OptionalCoverages(string policyId) => $"{_prefix}:opt-cov:{policyId}";

  /// <summary>Key for reference data by domain, e.g. <c>prod:ref:states</c>.</summary>
  public string Reference(string domain) => $"{_prefix}:ref:{domain}";
}

using Microsoft.Extensions.Logging;
using PolicySearchApi.Common;
using PolicySearchApi.Infrastructure.Cache;
using PolicySearchApi.Infrastructure.Ods;
using PolicySearchApi.Models;

namespace PolicySearchApi.Services;

/// <summary>
/// Serves reference data through a two-tier cascade: cache → ODS.
/// Reference data changes rarely, so it is an excellent caching candidate.
/// </summary>
public sealed class ReferenceDataService : IReferenceDataService
{
  // Reference data rarely changes — cache it much longer than transactional data.
  private static readonly TimeSpan ReferenceTtl = TimeSpan.FromHours(1);

  private readonly IPolicyCache _cache;
  private readonly IOdsReadStore _ods;
  private readonly OdsResiliencePipeline _odsResilience;
  private readonly CacheKeys _keys;
  private readonly ILogger<ReferenceDataService> _logger;

  public ReferenceDataService(
    IPolicyCache cache,
    IOdsReadStore ods,
    OdsResiliencePipeline odsResilience,
    CacheKeys keys,
    ILogger<ReferenceDataService> logger)
  {
    _cache         = cache;
    _ods           = ods;
    _odsResilience = odsResilience;
    _keys          = keys;
    _logger        = logger;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<ReferenceItem>?> GetAsync(string domain, CancellationToken cancellationToken)
  {
    string cacheKey = _keys.Reference(domain);

    var cached = await _cache.GetAsync<ReferenceItem[]>(cacheKey, cancellationToken);
    if (cached is not null)
    {
      _logger.LogDebug("Reference data for domain '{Domain}' served from cache.", domain);
      return cached;
    }

    var fromOds = await _odsResilience.Pipeline.ExecuteAsync(
      async ct => await _ods.GetReferenceAsync(domain, ct),
      cancellationToken);

    if (fromOds is not null)
    {
      _logger.LogDebug("Reference data for domain '{Domain}' served from ODS; caching for {Ttl}.", domain, ReferenceTtl);
      await _cache.SetAsync(cacheKey, fromOds.ToArray(), ReferenceTtl, cancellationToken);
    }
    return fromOds;
  }
}

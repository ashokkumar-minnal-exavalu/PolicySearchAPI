using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PolicySearchApi.Common;
using PolicySearchApi.Infrastructure.Cache;
using PolicySearchApi.Infrastructure.DuckCreek;
using PolicySearchApi.Infrastructure.Ods;
using PolicySearchApi.Models;

namespace PolicySearchApi.Services;

/// <summary>
/// Implements the synchronous read path from the architecture diagram:
/// <list type="number">
///   <item>① try the Redis cache (hot read),</item>
///   <item>② on a miss, read the Azure SQL ODS (wrapped in the resilience pipeline),</item>
///   <item>③ on a miss, read the Duck Creek system-of-record, then warm the cache.</item>
/// </list>
/// </summary>
/// <remarks>
/// The dependencies arrive via constructor injection — this class never news-up its
/// collaborators, which is what lets it run against mocks or real clients unchanged.
/// Telemetry counters (<see cref="Telemetry.CacheHits"/> etc.) are incremented per
/// data tier so Datadog dashboards can show hit rates without code changes.
/// </remarks>
public sealed class PolicySearchService : IPolicySearchService
{
  private readonly IPolicyCache _cache;
  private readonly IOdsReadStore _ods;
  private readonly IDuckCreekClient _duckCreek;
  private readonly OdsResiliencePipeline _odsResilience;
  private readonly CacheKeys _keys;
  private readonly ILogger<PolicySearchService> _logger;

  public PolicySearchService(
    IPolicyCache cache,
    IOdsReadStore ods,
    IDuckCreekClient duckCreek,
    OdsResiliencePipeline odsResilience,
    CacheKeys keys,
    ILogger<PolicySearchService> logger)
  {
    _cache        = cache;
    _ods          = ods;
    _duckCreek    = duckCreek;
    _odsResilience = odsResilience;
    _keys         = keys;
    _logger       = logger;
  }

  /// <inheritdoc />
  /// <remarks>
  /// *** WORKED EXAMPLE of the full cascade *** The other read methods follow this
  /// exact shape; study this one first.
  /// </remarks>
  public async Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken)
  {
    using Activity? span = Telemetry.Source.StartActivity("PolicySearchService.GetPolicy");
    span?.SetTag(Telemetry.Tags.PolicyId, policyId);

    string cacheKey = _keys.Policy(policyId);

    // ── ① Cache (hot read) ────────────────────────────────────────────────
    Policy? cached = await _cache.GetAsync<Policy>(cacheKey, cancellationToken);
    if (cached is not null)
    {
      _logger.LogInformation("Policy {PolicyId} served from cache.", policyId);
      Telemetry.CacheHits.Add(1, new KeyValuePair<string, object?>(Telemetry.Tags.PolicyId, policyId));
      span?.SetTag(Telemetry.Tags.DataTier, "cache");
      return cached;
    }

    // ── ② ODS read store (through timeout/retry/breaker) ──────────────────
    Policy? fromOds = await _odsResilience.Pipeline.ExecuteAsync(
      async ct => await _ods.GetPolicyAsync(policyId, ct),
      cancellationToken);

    if (fromOds is not null)
    {
      _logger.LogInformation("Policy {PolicyId} served from ODS; warming cache.", policyId);
      Telemetry.OdsHits.Add(1, new KeyValuePair<string, object?>(Telemetry.Tags.PolicyId, policyId));
      span?.SetTag(Telemetry.Tags.DataTier, "ods");
      await _cache.SetAsync(cacheKey, fromOds, ttl: null, cancellationToken);
      return fromOds;
    }

    // ── ③ Duck Creek system-of-record (last resort) ───────────────────────
    Policy? fromSor = await _duckCreek.GetPolicyAsync(policyId, cancellationToken);
    if (fromSor is not null)
    {
      _logger.LogInformation("Policy {PolicyId} served from SoR; warming cache.", policyId);
      Telemetry.SorHits.Add(1, new KeyValuePair<string, object?>(Telemetry.Tags.PolicyId, policyId));
      span?.SetTag(Telemetry.Tags.DataTier, "sor");
      await _cache.SetAsync(cacheKey, fromSor, ttl: null, cancellationToken);
      return fromSor;
    }

    _logger.LogInformation("Policy {PolicyId} not found in any tier.", policyId);
    return null;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    string cacheKey = _keys.Coverages(policyId);

    var cached = await _cache.GetAsync<Coverage[]>(cacheKey, cancellationToken);
    if (cached is not null) return cached;

    var fromOds = await _odsResilience.Pipeline.ExecuteAsync(
      async ct => await _ods.GetCoveragesAsync(policyId, ct),
      cancellationToken);
    if (fromOds is not null)
    {
      await _cache.SetAsync(cacheKey, fromOds.ToArray(), ttl: null, cancellationToken);
      return fromOds;
    }

    var fromSor = await _duckCreek.GetCoveragesAsync(policyId, cancellationToken);
    if (fromSor is not null)
    {
      await _cache.SetAsync(cacheKey, fromSor.ToArray(), ttl: null, cancellationToken);
    }
    return fromSor;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    string cacheKey = _keys.OptionalCoverages(policyId);

    var cached = await _cache.GetAsync<OptionalCoverage[]>(cacheKey, cancellationToken);
    if (cached is not null) return cached;

    var fromOds = await _odsResilience.Pipeline.ExecuteAsync(
      async ct => await _ods.GetOptionalCoveragesAsync(policyId, ct),
      cancellationToken);
    if (fromOds is not null)
    {
      await _cache.SetAsync(cacheKey, fromOds.ToArray(), ttl: null, cancellationToken);
      return fromOds;
    }

    var fromSor = await _duckCreek.GetOptionalCoveragesAsync(policyId, cancellationToken);
    if (fromSor is not null)
    {
      await _cache.SetAsync(cacheKey, fromSor.ToArray(), ttl: null, cancellationToken);
    }
    return fromSor;
  }

  /// <inheritdoc />
  public async Task<PolicySummary?> GetPolicySummaryAsync(string policyId, CancellationToken cancellationToken)
  {
    using Activity? span = Telemetry.Source.StartActivity("PolicySearchService.GetPolicySummary");
    span?.SetTag(Telemetry.Tags.PolicyId, policyId);

    // ── Parallel fan-out + merge (diagram) ────────────────────────────────
    // Kick off all three reads WITHOUT awaiting yet — they run concurrently.
    // Total wall-clock ≈ slowest single tier, not the sum.
    Task<Policy?> policyTask        = GetPolicyAsync(policyId, cancellationToken);
    Task<IReadOnlyList<Coverage>?> coveragesTask = GetCoveragesAsync(policyId, cancellationToken);
    Task<IReadOnlyList<OptionalCoverage>?> optionalTask = GetOptionalCoveragesAsync(policyId, cancellationToken);

    await Task.WhenAll(policyTask, coveragesTask, optionalTask);

    Policy? policy = await policyTask;
    if (policy is null) return null;

    IReadOnlyList<Coverage> coverages = await coveragesTask ?? Array.Empty<Coverage>();
    IReadOnlyList<OptionalCoverage> optional = await optionalTask ?? Array.Empty<OptionalCoverage>();

    return new PolicySummary(
      PolicyId:              policy.PolicyId,
      PolicyNumber:          policy.PolicyNumber,
      Status:                policy.Status,
      InsuredName:           policy.InsuredName,
      Premium:               policy.Premium,
      CoverageCount:         coverages.Count,
      OptionalCoverageCount: optional.Count,
      Coverages:             coverages,
      OptionalCoverages:     optional);
  }

  /// <inheritdoc />
  public async Task<PolicySearchResult> SearchAsync(PolicySearchRequest request, CancellationToken cancellationToken)
  {
    Telemetry.SearchRequests.Add(1, new KeyValuePair<string, object?>(Telemetry.Tags.MatchType, request.MatchType.ToString()));

    // Search results are not cached (huge key-space + near-real-time accuracy needed).
    // ODS owns match-type routing and index selection.
    return await _odsResilience.Pipeline.ExecuteAsync(
      async ct => await _ods.SearchAsync(request, ct),
      cancellationToken);
  }
}

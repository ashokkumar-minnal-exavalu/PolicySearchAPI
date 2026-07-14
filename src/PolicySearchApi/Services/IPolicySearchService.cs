using PolicySearchApi.Models;

namespace PolicySearchApi.Services;

/// <summary>
/// The business-logic layer for policy reads. It owns the cache → ODS →
/// system-of-record cascade and the parallel fan-out/merge for summaries, so the
/// Functions (the HTTP layer) stay thin. A <c>null</c> return means "not found".
/// </summary>
public interface IPolicySearchService
{
  /// <summary>Look up a single policy across the read cascade.</summary>
  Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken);

  /// <summary>Build the aggregated summary (policy + coverages + optional).</summary>
  Task<PolicySummary?> GetPolicySummaryAsync(string policyId, CancellationToken cancellationToken);

  /// <summary>List a policy's coverages.</summary>
  Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken);

  /// <summary>List a policy's optional (add-on) coverages.</summary>
  Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken);

  /// <summary>Search for policies by criteria (routed to ODS by match type).</summary>
  Task<PolicySearchResult> SearchAsync(PolicySearchRequest request, CancellationToken cancellationToken);
}

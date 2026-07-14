using PolicySearchApi.Models;

namespace PolicySearchApi.Infrastructure.Ods;

/// <summary>
/// The Azure SQL "ODS" (Operational Data Store) read tier — a search-optimised
/// copy of policy data kept in near-real-time sync with Duck Creek (diagram:
/// step ②, "ODS read store"). This is the second stop in the read cascade, after
/// the cache and before the system-of-record.
/// </summary>
/// <remarks>
/// All methods return <c>Task&lt;...&gt;</c> because database calls are I/O and
/// must be awaited (never block a thread waiting on the network). A <c>null</c>
/// result means "not found in ODS" — the caller then falls through to Duck Creek.
/// </remarks>
public interface IOdsReadStore
{
  Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken);

  Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken);

  Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken);

  Task<PolicySearchResult> SearchAsync(PolicySearchRequest request, CancellationToken cancellationToken);

  Task<IReadOnlyList<ReferenceItem>?> GetReferenceAsync(string domain, CancellationToken cancellationToken);
}

namespace PolicySearchApi.Models;

/// <summary>
/// An aggregated view of a policy: the core policy plus its coverages and
/// optional coverages, merged into one object. Returned by
/// <c>GET /api/v1/policies/{policyId}/summary</c>.
/// </summary>
/// <remarks>
/// Building this object requires reading from three sources at once. The service
/// fetches them in parallel and merges the results — this is the "parallel
/// fan-out + merge" step shown on the Compute box in the architecture diagram.
///
/// <c>IReadOnlyList&lt;T&gt;</c> is used instead of <c>List&lt;T&gt;</c> to signal
/// "this collection is for reading, not modifying" to callers.
/// </remarks>
public record PolicySummary(
  string PolicyId,
  string PolicyNumber,
  string Status,
  string InsuredName,
  decimal Premium,
  int CoverageCount,
  int OptionalCoverageCount,
  IReadOnlyList<Coverage> Coverages,
  IReadOnlyList<OptionalCoverage> OptionalCoverages);

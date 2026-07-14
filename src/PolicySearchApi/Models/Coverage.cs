namespace PolicySearchApi.Models;

/// <summary>
/// A coverage line attached to a policy (e.g. Property, Liability).
/// Returned by <c>GET /api/v1/policies/{policyId}/coverages</c>.
/// </summary>
public record Coverage(
  string CoverageCode,
  string Description,
  decimal Limit,
  decimal Deductible,
  bool IsOptional);

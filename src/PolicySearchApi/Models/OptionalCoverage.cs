namespace PolicySearchApi.Models;

/// <summary>
/// An optional (add-on) coverage available for a policy. In the architecture
/// diagram this data originates from the "Policy Attach" optional-coverage source.
/// Returned by <c>GET /api/v1/policies/{policyId}/optional-coverage</c>.
/// </summary>
public record OptionalCoverage(
  string CoverageCode,
  string Description,
  decimal AdditionalPremium,
  bool IsSelected);

namespace PolicySearchApi.Models;

/// <summary>
/// A single reference/lookup value (e.g. a state code, a product code).
/// Returned as a list by <c>GET /api/v1/reference/{domain}</c>, where
/// <c>domain</c> names the lookup set (e.g. "states", "product-lines").
/// </summary>
public record ReferenceItem(
  string Code,
  string Value,
  string? Description);

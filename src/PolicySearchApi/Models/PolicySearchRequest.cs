namespace PolicySearchApi.Models;

/// <summary>
/// The kind of search the caller is performing. The Compute layer uses this to
/// choose the most efficient ODS index/query — the "match-type query routing"
/// step in the architecture diagram.
/// </summary>
public enum PolicyMatchType
{
  /// <summary>No usable criteria supplied.</summary>
  None,
  /// <summary>Exact lookup by policy number.</summary>
  PolicyNumber,
  /// <summary>Fuzzy/contains search by insured name.</summary>
  InsuredName,
  /// <summary>All policies for a broker.</summary>
  Broker
}

/// <summary>
/// The criteria for <c>GET /api/v1/policies/search</c>. Built from the request's
/// query-string parameters.
/// </summary>
/// <remarks>
/// The <c>= 1</c> / <c>= 25</c> after <c>Page</c> and <c>PageSize</c> are default
/// values: if the caller omits them, these are used automatically.
/// </remarks>
public record PolicySearchRequest(
  string? PolicyNumber,
  string? InsuredName,
  string? BrokerId,
  int Page = 1,
  int PageSize = 25)
{
  /// <summary>
  /// Works out which single, most-specific match type applies to this request.
  /// Policy number is the most selective, so it wins if present.
  /// </summary>
  public PolicyMatchType MatchType =>
    // Pattern-matching 'switch expression': returns the first arm whose condition is true.
    !string.IsNullOrWhiteSpace(PolicyNumber) ? PolicyMatchType.PolicyNumber
    : !string.IsNullOrWhiteSpace(InsuredName) ? PolicyMatchType.InsuredName
    : !string.IsNullOrWhiteSpace(BrokerId) ? PolicyMatchType.Broker
    : PolicyMatchType.None;
}

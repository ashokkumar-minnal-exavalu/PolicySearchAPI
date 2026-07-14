namespace PolicySearchApi.Models;

/// <summary>
/// A lightweight row in a search result list. We return a trimmed shape (not the
/// full <see cref="Policy"/>) because search results can be large.
/// </summary>
public record PolicySearchItem(
  string PolicyId,
  string PolicyNumber,
  string InsuredName,
  string Status);

/// <summary>
/// A page of search results plus paging metadata, returned by
/// <c>GET /api/v1/policies/search</c>.
/// </summary>
public record PolicySearchResult(
  IReadOnlyList<PolicySearchItem> Items,
  int Page,
  int PageSize,
  int TotalCount)
{
  /// <summary>An empty result page — handy default when nothing matches.</summary>
  public static PolicySearchResult Empty(int page, int pageSize) =>
    new(Array.Empty<PolicySearchItem>(), page, pageSize, 0);
}

using PolicySearchApi.Infrastructure.Ods;
using PolicySearchApi.Models;

namespace PolicySearchApi.Infrastructure.Mock;

/// <summary>
/// A mock <see cref="IOdsReadStore"/> that serves <see cref="SampleData"/> from
/// memory. Used when <c>UseMockData = true</c> so the API runs without Azure SQL.
/// The real implementation is <c>SqlOdsReadStore</c>.
/// </summary>
public sealed class InMemoryOdsReadStore : IOdsReadStore
{
  /// <inheritdoc />
  public Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken)
  {
    SampleData.Policies.TryGetValue(policyId, out Policy? policy);
    return Task.FromResult(policy);
  }

  /// <inheritdoc />
  public Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    SampleData.Coverages.TryGetValue(policyId, out IReadOnlyList<Coverage>? coverages);
    return Task.FromResult(coverages);
  }

  /// <inheritdoc />
  public Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    SampleData.OptionalCoverages.TryGetValue(policyId, out IReadOnlyList<OptionalCoverage>? optional);
    return Task.FromResult(optional);
  }

  /// <inheritdoc />
  public Task<PolicySearchResult> SearchAsync(PolicySearchRequest request, CancellationToken cancellationToken)
  {
    // LINQ: a readable, SQL-like way to filter/shape in-memory collections.
    IEnumerable<Policy> matches = SampleData.Policies.Values;

    matches = request.MatchType switch
    {
      PolicyMatchType.PolicyNumber =>
        matches.Where(p => p.PolicyNumber.Equals(request.PolicyNumber, StringComparison.OrdinalIgnoreCase)),
      PolicyMatchType.InsuredName =>
        matches.Where(p => p.InsuredName.Contains(request.InsuredName!, StringComparison.OrdinalIgnoreCase)),
      // Brokers aren't modelled in the sample data, so this arm returns nothing.
      PolicyMatchType.Broker => Enumerable.Empty<Policy>(),
      _ => Enumerable.Empty<Policy>()
    };

    var all = matches
      .Select(p => new PolicySearchItem(p.PolicyId, p.PolicyNumber, p.InsuredName, p.Status))
      .ToList();

    // Apply paging over the filtered set.
    var page = all
      .Skip((request.Page - 1) * request.PageSize)
      .Take(request.PageSize)
      .ToList();

    return Task.FromResult(new PolicySearchResult(page, request.Page, request.PageSize, all.Count));
  }

  /// <inheritdoc />
  public Task<IReadOnlyList<ReferenceItem>?> GetReferenceAsync(string domain, CancellationToken cancellationToken)
  {
    SampleData.Reference.TryGetValue(domain, out IReadOnlyList<ReferenceItem>? items);
    return Task.FromResult(items);
  }
}

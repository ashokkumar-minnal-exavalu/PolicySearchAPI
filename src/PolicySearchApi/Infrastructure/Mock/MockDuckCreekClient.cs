using Microsoft.Extensions.Logging;
using PolicySearchApi.Infrastructure.DuckCreek;
using PolicySearchApi.Models;

namespace PolicySearchApi.Infrastructure.Mock;

/// <summary>
/// A mock <see cref="IDuckCreekClient"/> used when <c>UseMockData = true</c>. To
/// demonstrate the third cascade tier, it "knows" one extra policy (POL-9001) that
/// the mock ODS deliberately does NOT have — so a request for POL-9001 misses the
/// cache, misses ODS, and is finally served here by the system-of-record.
/// </summary>
public sealed class MockDuckCreekClient : IDuckCreekClient
{
  private readonly ILogger<MockDuckCreekClient> _logger;

  private static readonly Policy SorOnlyPolicy = new(
    PolicyId: "POL-9001",
    PolicyNumber: "POL-9001",
    Status: "Active",
    ProductLine: "Inland Marine",
    InsuredName: "Coastal Logistics Inc",
    EffectiveDate: new DateOnly(2025, 6, 1),
    ExpirationDate: new DateOnly(2026, 6, 1),
    Premium: 8800.00m);

  public MockDuckCreekClient(ILogger<MockDuckCreekClient> logger)
  {
    _logger = logger;
  }

  /// <inheritdoc />
  public Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken)
  {
    _logger.LogInformation("MockDuckCreek: system-of-record lookup for {PolicyId}.", policyId);
    Policy? result = policyId == SorOnlyPolicy.PolicyId ? SorOnlyPolicy : null;
    return Task.FromResult(result);
  }

  /// <inheritdoc />
  public Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    IReadOnlyList<Coverage>? result = policyId == SorOnlyPolicy.PolicyId
      ? new[] { new Coverage("IM", "Cargo / Inland Marine", 750_000m, 1_000m, IsOptional: false) }
      : null;
    return Task.FromResult(result);
  }

  /// <inheritdoc />
  public Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    IReadOnlyList<OptionalCoverage>? result = policyId == SorOnlyPolicy.PolicyId
      ? Array.Empty<OptionalCoverage>()
      : null;
    return Task.FromResult(result);
  }
}

using PolicySearchApi.Models;

namespace PolicySearchApi.Infrastructure.Mock;

/// <summary>
/// Hard-coded sample data used by the mock implementations so the API runs
/// end-to-end with no external dependencies (<c>UseMockData = true</c>). This lets
/// the team explore the endpoints on day one; it is never used when the real
/// Redis/SQL/Duck Creek clients are registered.
/// </summary>
internal static class SampleData
{
  public static readonly IReadOnlyDictionary<string, Policy> Policies = new Dictionary<string, Policy>
  {
    ["POL-1001"] = new Policy(
      PolicyId: "POL-1001",
      PolicyNumber: "POL-1001",
      Status: "Active",
      ProductLine: "Commercial Property",
      InsuredName: "Acme Manufacturing Ltd",
      EffectiveDate: new DateOnly(2025, 1, 1),
      ExpirationDate: new DateOnly(2026, 1, 1),
      Premium: 12500.00m),
    ["POL-1002"] = new Policy(
      PolicyId: "POL-1002",
      PolicyNumber: "POL-1002",
      Status: "Active",
      ProductLine: "General Liability",
      InsuredName: "Riverside Cafe LLC",
      EffectiveDate: new DateOnly(2025, 3, 15),
      ExpirationDate: new DateOnly(2026, 3, 15),
      Premium: 3400.00m)
  };

  public static readonly IReadOnlyDictionary<string, IReadOnlyList<Coverage>> Coverages =
    new Dictionary<string, IReadOnlyList<Coverage>>
    {
      ["POL-1001"] = new[]
      {
        new Coverage("PROP", "Building & Contents", 5_000_000m, 10_000m, IsOptional: false),
        new Coverage("BI", "Business Interruption", 1_000_000m, 5_000m, IsOptional: false)
      },
      ["POL-1002"] = new[]
      {
        new Coverage("GL", "General Liability", 2_000_000m, 2_500m, IsOptional: false)
      }
    };

  public static readonly IReadOnlyDictionary<string, IReadOnlyList<OptionalCoverage>> OptionalCoverages =
    new Dictionary<string, IReadOnlyList<OptionalCoverage>>
    {
      ["POL-1001"] = new[]
      {
        new OptionalCoverage("EQ", "Earthquake", 2_100.00m, IsSelected: false),
        new OptionalCoverage("FLOOD", "Flood", 1_750.00m, IsSelected: true)
      },
      ["POL-1002"] = Array.Empty<OptionalCoverage>()
    };

  public static readonly IReadOnlyDictionary<string, IReadOnlyList<ReferenceItem>> Reference =
    new Dictionary<string, IReadOnlyList<ReferenceItem>>(StringComparer.OrdinalIgnoreCase)
    {
      ["states"] = new[]
      {
        new ReferenceItem("CA", "California", null),
        new ReferenceItem("NY", "New York", null),
        new ReferenceItem("TX", "Texas", null)
      },
      ["product-lines"] = new[]
      {
        new ReferenceItem("CP", "Commercial Property", "Buildings, contents, BI"),
        new ReferenceItem("GL", "General Liability", "Third-party bodily injury / property damage")
      }
    };
}

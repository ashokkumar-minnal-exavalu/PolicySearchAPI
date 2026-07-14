using PolicySearchApi.Models;

namespace PolicySearchApi.Infrastructure.DuckCreek;

/// <summary>
/// The Duck Creek system-of-record (SoR) — the authoritative source of policy
/// data (diagram: step ③, "Miss → SoR", Duck Creek policy system of record).
/// This is the final fallback in the read cascade, reached only when both the
/// cache and ODS miss.
/// </summary>
/// <remarks>
/// Reference data is intentionally NOT here: it is served from ODS. The SoR is
/// only consulted for policy/coverage data that is missing downstream.
/// </remarks>
public interface IDuckCreekClient
{
  Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken);

  Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken);

  Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken);
}

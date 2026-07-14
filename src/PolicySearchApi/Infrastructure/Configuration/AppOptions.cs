using System.ComponentModel.DataAnnotations;

namespace PolicySearchApi.Infrastructure.Configuration;

/// <summary>
/// Top-level application settings bound from the <c>App</c> config section.
/// These are cross-cutting knobs that do not belong to a single infrastructure tier.
/// </summary>
public sealed class AppOptions
{
  /// <summary>Configuration section name: <c>App</c>.</summary>
  public const string SectionName = "App";

  /// <summary>
  /// Maximum wall-clock time (ms) a single HTTP request is allowed to run.
  /// When exceeded the API returns <c>504 Gateway Timeout</c> so APIM's own
  /// timeout sees a clean failure rather than a connection-reset.
  /// Target: keep this at or below 2500 ms to leave headroom for APIM / Front Door
  /// overhead and still hit the 3-second end-to-end SLA shown in the diagram.
  /// </summary>
  [Range(500, 10_000)]
  public int OverallRequestTimeoutMs { get; set; } = 2500;

  /// <summary>
  /// Short label added to structured log entries, e.g. <c>dev</c>, <c>staging</c>,
  /// <c>prod</c>. Sourced from <c>ASPNETCORE_ENVIRONMENT</c> by convention but
  /// can be overridden per-slot without a redeploy.
  /// </summary>
  [MaxLength(32)]
  public string EnvironmentTag { get; set; } = "local";
}

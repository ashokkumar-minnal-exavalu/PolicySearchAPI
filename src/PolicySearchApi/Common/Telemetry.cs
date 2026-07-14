using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace PolicySearchApi.Common;

/// <summary>
/// Central home for distributed tracing (ActivitySource) and custom metrics
/// (Meter / Counter). Both integrate with the OpenTelemetry / Application Insights
/// / Datadog pipeline without changing business-logic code.
/// </summary>
/// <remarks>
/// <b>Tracing</b>: <see cref="Source"/> emits W3C-compatible spans. In Azure, the
/// Application Insights SDK auto-collects these. Datadog picks them up via its agent
/// (W3C trace-context, as shown in the diagram's APM layer).
///
/// <b>Metrics</b>: <see cref="PolicyMeter"/> exposes counters that Azure Monitor
/// can collect and Datadog can ingest via App Registration → Azure Monitor API.
///
/// Singletons: register <see cref="Source"/> and <see cref="PolicyMeter"/> in DI so
/// OpenTelemetry builder can subscribe to them.
/// </remarks>
public static class Telemetry
{
  /// <summary>Service name used in all spans and metrics.</summary>
  public const string ServiceName = "PolicySearchApi";

  /// <summary>Service version — update on each release for span filtering.</summary>
  public const string ServiceVersion = "1.0.0";

  /// <summary>
  /// ActivitySource emitting custom spans. Register with
  /// <c>AddSource(Telemetry.ServiceName)</c> in your OpenTelemetry builder.
  /// </summary>
  public static readonly ActivitySource Source = new(ServiceName, ServiceVersion);

  /// <summary>Meter for custom policy-search metrics.</summary>
  public static readonly Meter PolicyMeter = new(ServiceName, ServiceVersion);

  // ── Counters ──────────────────────────────────────────────────────────────

  /// <summary>Incremented each time a policy read is served from Redis cache.</summary>
  public static readonly Counter<long> CacheHits =
    PolicyMeter.CreateCounter<long>("policy_cache_hits", "count", "Requests served from Redis cache.");

  /// <summary>Incremented each time a policy read is served from the ODS (SQL).</summary>
  public static readonly Counter<long> OdsHits =
    PolicyMeter.CreateCounter<long>("policy_ods_hits", "count", "Requests served from ODS read store.");

  /// <summary>Incremented each time a policy read falls through to Duck Creek SoR.</summary>
  public static readonly Counter<long> SorHits =
    PolicyMeter.CreateCounter<long>("policy_sor_hits", "count", "Requests served from Duck Creek system-of-record.");

  /// <summary>Tracks search query execution counts by match type.</summary>
  public static readonly Counter<long> SearchRequests =
    PolicyMeter.CreateCounter<long>("policy_search_requests", "count", "Policy search requests by match type.");

  // ── Histograms ────────────────────────────────────────────────────────────

  /// <summary>End-to-end request duration in milliseconds (per endpoint).</summary>
  public static readonly Histogram<double> RequestDuration =
    PolicyMeter.CreateHistogram<double>("policy_request_duration_ms", "ms", "End-to-end HTTP request duration.");

  // ── Tag names (consistent across all spans and metric dimensions) ─────────

  /// <summary>Span / metric tag constants — use these instead of magic strings.</summary>
  public static class Tags
  {
    public const string PolicyId   = "policy.id";
    public const string DataTier   = "data.tier";    // "cache" | "ods" | "sor"
    public const string MatchType  = "search.match_type";
    public const string Endpoint   = "http.route";
    public const string CacheHit   = "cache.hit";    // "true" | "false"
    public const string Environment = "env";
  }
}

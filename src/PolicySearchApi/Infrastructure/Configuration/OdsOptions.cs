using System.ComponentModel.DataAnnotations;

namespace PolicySearchApi.Infrastructure.Configuration;

/// <summary>
/// Settings for the Azure SQL ODS read store. Bound from the <c>Ods</c> section.
/// </summary>
public sealed class OdsOptions
{
  /// <summary>Configuration section name: <c>Ods</c>.</summary>
  public const string SectionName = "Ods";

  /// <summary>
  /// ADO.NET connection string to Azure SQL. Do NOT include credentials —
  /// authentication uses the app's Managed Identity (ActiveDirectoryDefault).
  /// Example: <c>Server=tcp:my-sql.database.windows.net,1433;Database=ods;Encrypt=True;</c>
  /// </summary>
  public string ConnectionString { get; set; } = string.Empty;

  /// <summary>
  /// Per-attempt timeout for a single SQL call (seconds).
  /// The resilience pipeline retries up to <see cref="RetryCount"/> times,
  /// so worst-case ODS latency = <c>TimeoutSeconds × (RetryCount + 1)</c>
  /// before the circuit breaker opens.
  /// Keep this below <c>App:OverallRequestTimeoutMs / 2</c>.
  /// </summary>
  [Range(1, 30)]
  public int TimeoutSeconds { get; set; } = 2;

  /// <summary>
  /// Number of retry attempts after a transient ODS failure (exponential back-off).
  /// Set to 0 to disable retries (useful when hitting a read-replica under heavy load).
  /// </summary>
  [Range(0, 5)]
  public int RetryCount { get; set; } = 2;

  /// <summary>Initial retry delay in milliseconds (doubles each attempt + jitter).</summary>
  [Range(50, 5_000)]
  public int RetryBaseDelayMs { get; set; } = 200;

  /// <summary>
  /// SQL command timeout (seconds) set on each <c>SqlCommand</c>.
  /// Should be slightly larger than <see cref="TimeoutSeconds"/> so Polly's
  /// timeout fires first and we get a clean <c>TimeoutRejectedException</c>
  /// rather than a raw <c>SqlException</c>.
  /// </summary>
  [Range(1, 60)]
  public int CommandTimeoutSeconds { get; set; } = 5;
}

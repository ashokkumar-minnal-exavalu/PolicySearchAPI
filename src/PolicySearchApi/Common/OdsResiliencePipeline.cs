using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;
using PolicySearchApi.Infrastructure.Configuration;

namespace PolicySearchApi.Common;

/// <summary>
/// A singleton wrapper around a Polly <see cref="ResiliencePipeline"/> tuned for
/// calls to the Azure SQL ODS read store. Applies the diagram's
/// "timeout · retry · breaker" policy so a slow or flaky ODS cannot hang the API.
/// </summary>
/// <remarks>
/// All timing knobs are bound from <see cref="OdsOptions"/> — no redeployment needed
/// to change retry behaviour in production (just update App Service app settings).
///
/// Pipeline order is outer→inner: circuit breaker wraps retries, retries wrap timeout.
///   circuit-breaker → (optional) retry loop → per-attempt timeout → SQL call
/// </remarks>
public sealed class OdsResiliencePipeline
{
  /// <summary>The configured Polly pipeline. Call <c>Pipeline.ExecuteAsync(...)</c>.</summary>
  public ResiliencePipeline Pipeline { get; }

  /// <summary>
  /// Constructs the pipeline from bound <see cref="OdsOptions"/>.
  /// Injected by DI after <c>ValidateOnStart</c> has confirmed the options are valid.
  /// </summary>
  public OdsResiliencePipeline(IOptions<OdsOptions> options)
  {
    OdsOptions o = options.Value;

    var builder = new ResiliencePipelineBuilder();

    // ── Circuit breaker ────────────────────────────────────────────────────
    // When >50% of calls fail over 10+ attempts in a 30s window, stop
    // calling ODS for 15s so it can recover instead of being hammered.
    builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
    {
      FailureRatio      = 0.5,
      MinimumThroughput = 10,
      SamplingDuration  = TimeSpan.FromSeconds(30),
      BreakDuration     = TimeSpan.FromSeconds(15)
    });

    // ── Retry (optional) ──────────────────────────────────────────────────
    // Polly requires MaxRetryAttempts >= 1. When RetryCount = 0 (e.g. in
    // tests or when pointing at a warm read-replica) we skip this layer.
    if (o.RetryCount > 0)
    {
      builder.AddRetry(new RetryStrategyOptions
      {
        MaxRetryAttempts = o.RetryCount,
        Delay            = TimeSpan.FromMilliseconds(o.RetryBaseDelayMs),
        BackoffType      = DelayBackoffType.Exponential,
        UseJitter        = true   // spread retries to avoid stampedes
      });
    }

    // ── Per-attempt timeout ────────────────────────────────────────────────
    // Fires before the SQL command timeout so we get a clean
    // TimeoutRejectedException → caught by controllers → 502.
    builder.AddTimeout(TimeSpan.FromSeconds(o.TimeoutSeconds));

    Pipeline = builder.Build();
  }
}

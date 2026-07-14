using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PolicySearchApi.Common;
using PolicySearchApi.Infrastructure.Configuration;
using PolicySearchApi.Models;
using PolicySearchApi.Services;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace PolicySearchApi.Controllers;

/// <summary>
/// HTTP endpoints for the Optional Coverage business area.
///   • GET /api/v1/policies/{policyId}/optional-coverage
///   • GET /api/v1/policies/{policyId}/coverages
/// </summary>
[ApiController]
[Route("api/v1/policies")]
[Produces("application/json")]
public sealed class OptionalCoverageController : ControllerBase
{
  private readonly IPolicySearchService _policies;
  private readonly AppOptions _app;
  private readonly ILogger<OptionalCoverageController> _logger;

  public OptionalCoverageController(
    IPolicySearchService policies,
    IOptions<AppOptions> appOptions,
    ILogger<OptionalCoverageController> logger)
  {
    _policies = policies;
    _app      = appOptions.Value;
    _logger   = logger;
  }

  // ── GET /api/v1/policies/{policyId}/optional-coverage ────────────────────

  /// <summary>Returns the optional (add-on) coverages available for a policy.</summary>
  [HttpGet("{policyId}/optional-coverage")]
  [ProducesResponseType<IReadOnlyList<OptionalCoverage>>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  [ProducesResponseType(StatusCodes.Status502BadGateway)]
  [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
  public async Task<IActionResult> GetOptionalCoverage(
    string policyId,
    CancellationToken cancellationToken)
  {
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    cts.CancelAfter(_app.OverallRequestTimeoutMs);
    try
    {
      var result = await _policies.GetOptionalCoveragesAsync(policyId, cts.Token);
      return result is null
        ? Problem(title: "Resource not found", detail: $"Policy '{policyId}' was not found.", statusCode: StatusCodes.Status404NotFound)
        : Ok(result);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      _logger.LogWarning("GetOptionalCoverage timed out for policy {PolicyId}.", policyId);
      return Problem(title: "Request timeout", detail: "Processing exceeded the maximum allowed time.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (Exception ex) when (ex is UpstreamException or BrokenCircuitException or TimeoutRejectedException)
    {
      _logger.LogError(ex, "GetOptionalCoverage failed for policy {PolicyId}.", policyId);
      return Problem(title: "Upstream dependency error", detail: "A downstream dependency is unavailable. Please retry.", statusCode: StatusCodes.Status502BadGateway);
    }
  }

  // ── GET /api/v1/policies/{policyId}/coverages ────────────────────────────

  /// <summary>Returns all standard (non-optional) coverages for a policy.</summary>
  [HttpGet("{policyId}/coverages")]
  [ProducesResponseType<IReadOnlyList<Coverage>>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  [ProducesResponseType(StatusCodes.Status502BadGateway)]
  [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
  public async Task<IActionResult> GetCoverages(
    string policyId,
    CancellationToken cancellationToken)
  {
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    cts.CancelAfter(_app.OverallRequestTimeoutMs);
    try
    {
      var result = await _policies.GetCoveragesAsync(policyId, cts.Token);
      return result is null
        ? Problem(title: "Resource not found", detail: $"Policy '{policyId}' was not found.", statusCode: StatusCodes.Status404NotFound)
        : Ok(result);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      _logger.LogWarning("GetCoverages timed out for policy {PolicyId}.", policyId);
      return Problem(title: "Request timeout", detail: "Processing exceeded the maximum allowed time.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (Exception ex) when (ex is UpstreamException or BrokenCircuitException or TimeoutRejectedException)
    {
      _logger.LogError(ex, "GetCoverages failed for policy {PolicyId}.", policyId);
      return Problem(title: "Upstream dependency error", detail: "A downstream dependency is unavailable. Please retry.", statusCode: StatusCodes.Status502BadGateway);
    }
  }
}

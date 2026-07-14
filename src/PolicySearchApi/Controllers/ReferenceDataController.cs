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
/// HTTP endpoint for the Reference Data business area.
///   • GET /api/v1/reference/{domain}
/// </summary>
[ApiController]
[Route("api/v1/reference")]
[Produces("application/json")]
public sealed class ReferenceDataController : ControllerBase
{
  private readonly IReferenceDataService _reference;
  private readonly AppOptions _app;
  private readonly ILogger<ReferenceDataController> _logger;

  public ReferenceDataController(
    IReferenceDataService reference,
    IOptions<AppOptions> appOptions,
    ILogger<ReferenceDataController> logger)
  {
    _reference = reference;
    _app       = appOptions.Value;
    _logger    = logger;
  }

  // ── GET /api/v1/reference/{domain} ──────────────────────────────────────

  /// <summary>
  /// Returns the reference items for the given domain (e.g. <c>states</c>,
  /// <c>product-lines</c>). Reference data is cached for 1 hour.
  /// </summary>
  [HttpGet("{domain}")]
  [ProducesResponseType<IReadOnlyList<ReferenceItem>>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  [ProducesResponseType(StatusCodes.Status502BadGateway)]
  [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
  public async Task<IActionResult> GetReferenceData(
    string domain,
    CancellationToken cancellationToken)
  {
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    cts.CancelAfter(_app.OverallRequestTimeoutMs);
    try
    {
      var result = await _reference.GetAsync(domain, cts.Token);
      return result is null
        ? Problem(title: "Resource not found", detail: $"Reference domain '{domain}' was not found.", statusCode: StatusCodes.Status404NotFound)
        : Ok(result);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      _logger.LogWarning("GetReferenceData timed out for domain '{Domain}'.", domain);
      return Problem(title: "Request timeout", detail: "Processing exceeded the maximum allowed time.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (Exception ex) when (ex is UpstreamException or BrokenCircuitException or TimeoutRejectedException)
    {
      _logger.LogError(ex, "GetReferenceData failed for domain '{Domain}'.", domain);
      return Problem(title: "Upstream dependency error", detail: "A downstream dependency is unavailable. Please retry.", statusCode: StatusCodes.Status502BadGateway);
    }
  }
}

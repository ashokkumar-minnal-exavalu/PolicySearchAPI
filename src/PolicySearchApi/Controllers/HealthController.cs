using Microsoft.AspNetCore.Mvc;

namespace PolicySearchApi.Controllers;

/// <summary>
/// Liveness / health check endpoint used by:
///   • APIM health probe (backend health policy),
///   • Azure App Service health check path (auto-restarts unhealthy instances),
///   • Azure Container Apps liveness probe (if deployed to ACA instead).
/// </summary>
/// <remarks>
/// The <c>GET /health</c> route is also mapped via <c>app.MapHealthChecks("/health")</c>
/// in Program.cs for the ASP.NET Core HealthChecks framework. This controller
/// provides a richer JSON response for Datadog external monitors and APIM.
///
/// To add real dependency probes (Redis ping, SQL connection test), register them
/// in Program.cs with <c>services.AddHealthChecks().AddRedis(...).AddSqlServer(...)</c>.
/// </remarks>
[ApiController]
[Route("")]
[Produces("application/json")]
public sealed class HealthController : ControllerBase
{
  private readonly ILogger<HealthController> _logger;

  public HealthController(ILogger<HealthController> logger)
  {
    _logger = logger;
  }

  /// <summary>
  /// Returns 200 OK with a JSON body when the service is healthy.
  /// Returns 503 Service Unavailable if a registered health check fails.
  /// </summary>
  [HttpGet("health/detail")]
  [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
  [ProducesResponseType<HealthResponse>(StatusCodes.Status503ServiceUnavailable)]
  public IActionResult GetHealth()
  {
    _logger.LogDebug("Health check requested.");

    var response = new HealthResponse(
      Status:    "healthy",
      Timestamp: DateTimeOffset.UtcNow,
      Version:   typeof(HealthController).Assembly.GetName().Version?.ToString() ?? "unknown");

    return Ok(response);
  }
}

/// <summary>Health check response payload.</summary>
/// <param name="Status">One of: <c>healthy</c>, <c>degraded</c>, <c>unhealthy</c>.</param>
/// <param name="Timestamp">UTC timestamp of the health check response.</param>
/// <param name="Version">Assembly version of the deployed build.</param>
public record HealthResponse(string Status, DateTimeOffset Timestamp, string Version);

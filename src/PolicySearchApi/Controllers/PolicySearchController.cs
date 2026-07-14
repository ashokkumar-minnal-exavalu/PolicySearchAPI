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
/// HTTP endpoints for the Policy Search business area.
///   • GET /api/v1/policies/search
///   • GET /api/v1/policies/{policyId}
///   • GET /api/v1/policies/{policyId}/summary
/// </summary>
/// <remarks>
/// Deliberately THIN: validates input, enforces the overall request timeout,
/// calls the service, and maps the outcome to an HTTP status. All real logic
/// lives in <see cref="IPolicySearchService"/>.
///
/// <c>AuthorizationLevel</c> is handled by APIM in front of this service;
/// no function-key or JWT enforcement is needed at this layer.
/// </remarks>
[ApiController]
[Route("api/v1/policies")]
[Produces("application/json")]
public sealed class PolicySearchController : ControllerBase
{
  private readonly IPolicySearchService _policies;
  private readonly AppOptions _app;
  private readonly ILogger<PolicySearchController> _logger;

  public PolicySearchController(
    IPolicySearchService policies,
    IOptions<AppOptions> appOptions,
    ILogger<PolicySearchController> logger)
  {
    _policies = policies;
    _app      = appOptions.Value;
    _logger   = logger;
  }

  // ── GET /api/v1/policies/search ──────────────────────────────────────────

  /// <summary>
  /// Search for policies by policy number, insured name, or broker id.
  /// At least one query parameter is required.
  /// </summary>
  /// <param name="policyNumber">Exact policy number lookup.</param>
  /// <param name="insuredName">Contains search on the insured's name.</param>
  /// <param name="brokerId">All policies linked to the given broker.</param>
  /// <param name="page">1-based page number (default 1).</param>
  /// <param name="pageSize">Page size 1–100 (default 25).</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  [HttpGet("search")]
  [ProducesResponseType<PolicySearchResult>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status400BadRequest)]
  [ProducesResponseType(StatusCodes.Status502BadGateway)]
  [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
  public async Task<IActionResult> Search(
    [FromQuery] string? policyNumber,
    [FromQuery] string? insuredName,
    [FromQuery] string? brokerId,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 25,
    CancellationToken cancellationToken = default)
  {
    var request = new PolicySearchRequest(
      PolicyNumber: policyNumber,
      InsuredName:  insuredName,
      BrokerId:     brokerId,
      Page:         page,
      PageSize:     Math.Clamp(pageSize, 1, 100));

    if (request.MatchType == PolicyMatchType.None)
    {
      return Problem(
        title:      "Invalid request",
        detail:     "Provide at least one of: policyNumber, insuredName, brokerId.",
        statusCode: StatusCodes.Status400BadRequest);
    }

    using var cts = BuildTimeoutSource(cancellationToken);
    try
    {
      PolicySearchResult result = await _policies.SearchAsync(request, cts.Token);
      return Ok(result);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      _logger.LogWarning("Search timed out for match type {MatchType}.", request.MatchType);
      return Problem(title: "Request timeout", detail: "Processing exceeded the maximum allowed time.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (Exception ex) when (ex is UpstreamException or BrokenCircuitException or TimeoutRejectedException)
    {
      _logger.LogError(ex, "Search failed for match type {MatchType}.", request.MatchType);
      return Problem(title: "Upstream dependency error", detail: "A downstream dependency is unavailable. Please retry.", statusCode: StatusCodes.Status502BadGateway);
    }
  }

  // ── GET /api/v1/policies/{policyId} ─────────────────────────────────────

  /// <summary>Retrieve a single policy by its unique id.</summary>
  [HttpGet("{policyId}")]
  [ProducesResponseType<Policy>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  [ProducesResponseType(StatusCodes.Status502BadGateway)]
  [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
  public async Task<IActionResult> GetById(
    string policyId,
    CancellationToken cancellationToken)
  {
    using var cts = BuildTimeoutSource(cancellationToken);
    try
    {
      Policy? policy = await _policies.GetPolicyAsync(policyId, cts.Token);
      return policy is null
        ? Problem(title: "Resource not found", detail: $"Policy '{policyId}' was not found.", statusCode: StatusCodes.Status404NotFound)
        : Ok(policy);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      _logger.LogWarning("GetById timed out for policy {PolicyId}.", policyId);
      return Problem(title: "Request timeout", detail: "Processing exceeded the maximum allowed time.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (Exception ex) when (ex is UpstreamException or BrokenCircuitException or TimeoutRejectedException)
    {
      _logger.LogError(ex, "GetById failed for policy {PolicyId}.", policyId);
      return Problem(title: "Upstream dependency error", detail: "A downstream dependency is unavailable. Please retry.", statusCode: StatusCodes.Status502BadGateway);
    }
  }

  // ── GET /api/v1/policies/{policyId}/summary ──────────────────────────────

  /// <summary>
  /// Returns a policy's aggregated summary (policy + coverages + optional coverages)
  /// built via parallel fan-out across the read cascade.
  /// </summary>
  [HttpGet("{policyId}/summary")]
  [ProducesResponseType<PolicySummary>(StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  [ProducesResponseType(StatusCodes.Status502BadGateway)]
  [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
  public async Task<IActionResult> GetSummary(
    string policyId,
    CancellationToken cancellationToken)
  {
    using var cts = BuildTimeoutSource(cancellationToken);
    try
    {
      PolicySummary? summary = await _policies.GetPolicySummaryAsync(policyId, cts.Token);
      return summary is null
        ? Problem(title: "Resource not found", detail: $"Policy '{policyId}' was not found.", statusCode: StatusCodes.Status404NotFound)
        : Ok(summary);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      _logger.LogWarning("GetSummary timed out for policy {PolicyId}.", policyId);
      return Problem(title: "Request timeout", detail: "Processing exceeded the maximum allowed time.", statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (Exception ex) when (ex is UpstreamException or BrokenCircuitException or TimeoutRejectedException)
    {
      _logger.LogError(ex, "GetSummary failed for policy {PolicyId}.", policyId);
      return Problem(title: "Upstream dependency error", detail: "A downstream dependency is unavailable. Please retry.", statusCode: StatusCodes.Status502BadGateway);
    }
  }

  // ── Helpers ───────────────────────────────────────────────────────────────

  /// <summary>
  /// Creates a <see cref="CancellationTokenSource"/> linked to the request token
  /// </summary>
  /// <param name="requestToken">The upstream cancellation token.</param>
  private CancellationTokenSource BuildTimeoutSource(CancellationToken requestToken) =>
    CancellationTokenSource.CreateLinkedTokenSource(requestToken)
      .Apply(s => s.CancelAfter(_app.OverallRequestTimeoutMs));
}

// ── Extension: fluent Apply helper used above ─────────────────────────────

file static class CtsExtensions
{
  public static T Apply<T>(this T target, Action<T> action)
  {
    action(target);
    return target;
  }
}

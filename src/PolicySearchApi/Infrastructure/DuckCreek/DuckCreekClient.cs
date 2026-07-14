using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using PolicySearchApi.Common;
using PolicySearchApi.Models;

namespace PolicySearchApi.Infrastructure.DuckCreek;

/// <summary>
/// Production <see cref="IDuckCreekClient"/> that calls the Duck Creek system-of-record
/// over HTTPS. The <see cref="HttpClient"/> is injected already configured with:
///   • BaseAddress from <c>DuckCreek:BaseUrl</c>,
///   • Bearer token via <see cref="DuckCreekTokenHandler"/> (Managed Identity),
///   • Standard resilience (timeout / retry / circuit-breaker) via
///     <c>AddStandardResilienceHandler</c> in Program.cs.
/// </summary>
/// <remarks>
/// <b>Template guide</b>: each method follows the same three steps:
///   1. GET the resource path (update the path to match Duck Creek's API).
///   2. Handle 404 → return null; ensure other non-success codes throw.
///   3. If Duck Creek's JSON shape differs from our model, deserialise into a
///      DTO first, then map to the model record.
///
/// Registered ONLY when <c>UseMockData = false</c> (see Program.cs).
/// </remarks>
public sealed class DuckCreekClient : IDuckCreekClient
{
  private readonly HttpClient _http;
  private readonly ILogger<DuckCreekClient> _logger;

  public DuckCreekClient(HttpClient http, ILogger<DuckCreekClient> logger)
  {
    _http   = http;
    _logger = logger;
  }

  /// <inheritdoc />
  /// <remarks>*** WORKED EXAMPLE *** — copy this pattern into the methods below.</remarks>
  public async Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken)
  {
    try
    {
      // TODO(client): replace with Duck Creek's real resource path.
      using HttpResponseMessage response =
        await _http.GetAsync($"policies/{Uri.EscapeDataString(policyId)}", cancellationToken);

      if (response.StatusCode == HttpStatusCode.NotFound) return null;
      response.EnsureSuccessStatusCode();

      // TODO(client): if Duck Creek's JSON shape differs, deserialise into a DTO
      // then map to Policy. Example: var dto = await response.Content.ReadFromJsonAsync<DcPolicyDto>();
      //                                        return DcPolicyMapper.ToModel(dto);
      return await response.Content.ReadFromJsonAsync<Policy>(cancellationToken: cancellationToken);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      _logger.LogError(ex, "Duck Creek call failed for policy {PolicyId}.", policyId);
      throw new UpstreamException("Failed to read policy from Duck Creek.", ex);
    }
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    try
    {
      // TODO(client): replace with Duck Creek's real coverages resource path.
      using HttpResponseMessage response =
        await _http.GetAsync($"policies/{Uri.EscapeDataString(policyId)}/coverages", cancellationToken);

      if (response.StatusCode == HttpStatusCode.NotFound) return null;
      response.EnsureSuccessStatusCode();

      // TODO(client): map from Duck Creek DTO if schema differs.
      return await response.Content.ReadFromJsonAsync<Coverage[]>(cancellationToken: cancellationToken);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      _logger.LogError(ex, "Duck Creek call failed for coverages of policy {PolicyId}.", policyId);
      throw new UpstreamException("Failed to read coverages from Duck Creek.", ex);
    }
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    try
    {
      // TODO(client): replace with Duck Creek's real optional-coverage resource path.
      using HttpResponseMessage response =
        await _http.GetAsync($"policies/{Uri.EscapeDataString(policyId)}/optional-coverages", cancellationToken);

      if (response.StatusCode == HttpStatusCode.NotFound) return null;
      response.EnsureSuccessStatusCode();

      // TODO(client): map from Duck Creek DTO if schema differs.
      return await response.Content.ReadFromJsonAsync<OptionalCoverage[]>(cancellationToken: cancellationToken);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      _logger.LogError(ex, "Duck Creek call failed for optional coverages of policy {PolicyId}.", policyId);
      throw new UpstreamException("Failed to read optional coverages from Duck Creek.", ex);
    }
  }
}

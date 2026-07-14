using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using Microsoft.Extensions.DependencyInjection;

namespace PolicySearchApi.Tests;

/// <summary>
/// Integration / smoke tests using <see cref="WebApplicationFactory{TEntryPoint}"/>.
/// The full ASP.NET Core pipeline (middleware, DI, routing) runs in-process with
/// mock data — no external Azure services required.
/// </summary>
public sealed class SmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
  private readonly HttpClient _client;

  public SmokeTests(WebApplicationFactory<Program> factory)
  {
    // Boot the app with Development settings so UseMockData=true.
    _client = factory.WithWebHostBuilder(builder =>
      builder.UseSetting("ASPNETCORE_ENVIRONMENT", "Development"))
      .CreateClient();
  }

  // ── Health ─────────────────────────────────────────────────────────────────

  [Fact]
  public async Task Health_Returns200()
  {
    var response = await _client.GetAsync("/health");
    response.StatusCode.Should().Be(HttpStatusCode.OK);
  }

  [Fact]
  public async Task HealthDetail_Returns200WithStatus()
  {
    var response = await _client.GetAsync("/health/detail");
    response.StatusCode.Should().Be(HttpStatusCode.OK);
    var body = await response.Content.ReadFromJsonAsync<HealthDetailResponse>();
    body!.Status.Should().Be("healthy");
  }

  // ── Policy by id ──────────────────────────────────────────────────────────

  [Fact]
  public async Task GetPolicy_KnownId_Returns200()
  {
    var response = await _client.GetAsync("/api/v1/policies/POL-1001");
    response.StatusCode.Should().Be(HttpStatusCode.OK);
  }

  [Fact]
  public async Task GetPolicy_UnknownId_Returns404()
  {
    var response = await _client.GetAsync("/api/v1/policies/POL-XXXX");
    response.StatusCode.Should().Be(HttpStatusCode.NotFound);
  }

  // ── Summary ───────────────────────────────────────────────────────────────

  [Fact]
  public async Task GetSummary_KnownId_Returns200()
  {
    var response = await _client.GetAsync("/api/v1/policies/POL-1001/summary");
    response.StatusCode.Should().Be(HttpStatusCode.OK);
  }

  // ── Search ────────────────────────────────────────────────────────────────

  [Fact]
  public async Task Search_ByPolicyNumber_Returns200WithResults()
  {
    var response = await _client.GetAsync("/api/v1/policies/search?policyNumber=POL-1001");
    response.StatusCode.Should().Be(HttpStatusCode.OK);
  }

  [Fact]
  public async Task Search_NoParams_Returns400()
  {
    var response = await _client.GetAsync("/api/v1/policies/search");
    response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
  }

  [Fact]
  public async Task Search_ByInsuredName_Returns200()
  {
    var response = await _client.GetAsync("/api/v1/policies/search?insuredName=Acme");
    response.StatusCode.Should().Be(HttpStatusCode.OK);
  }

  // ── Reference data ────────────────────────────────────────────────────────

  [Fact]
  public async Task ReferenceData_KnownDomain_Returns200()
  {
    var response = await _client.GetAsync("/api/v1/reference/states");
    response.StatusCode.Should().Be(HttpStatusCode.OK);
  }

  [Fact]
  public async Task ReferenceData_UnknownDomain_Returns404()
  {
    var response = await _client.GetAsync("/api/v1/reference/unknown-domain");
    response.StatusCode.Should().Be(HttpStatusCode.NotFound);
  }

  // ── Correlation id ────────────────────────────────────────────────────────

  [Fact]
  public async Task GetPolicy_EchosCorrelationId()
  {
    var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/policies/POL-1001");
    request.Headers.Add("x-correlation-id", "test-abc-123");

    var response = await _client.SendAsync(request);

    response.Headers.TryGetValues("x-correlation-id", out var values).Should().BeTrue();
    values!.First().Should().Be("test-abc-123");
  }

  [Fact]
  public async Task GetPolicy_GeneratesCorrelationId_WhenNoneProvided()
  {
    var response = await _client.GetAsync("/api/v1/policies/POL-1001");
    response.Headers.TryGetValues("x-correlation-id", out var values).Should().BeTrue();
    values!.First().Should().NotBeNullOrWhiteSpace();
  }

  // ── SLA: all mock endpoints must respond within 2.5 seconds ──────────────

  [Theory]
  [InlineData("/health")]
  [InlineData("/api/v1/policies/POL-1001")]
  [InlineData("/api/v1/policies/POL-1001/summary")]
  [InlineData("/api/v1/policies/search?policyNumber=POL-1001")]
  [InlineData("/api/v1/reference/states")]
  public async Task AllEndpoints_RespondWithin2500ms(string path)
  {
    var sw = Stopwatch.StartNew();
    await _client.GetAsync(path);
    sw.Stop();

    sw.ElapsedMilliseconds.Should().BeLessThan(2500,
      $"endpoint {path} must respond within the 2.5s SLA");
  }

  // Helper DTO for health/detail response
  private record HealthDetailResponse(string Status, DateTimeOffset Timestamp, string Version);
}

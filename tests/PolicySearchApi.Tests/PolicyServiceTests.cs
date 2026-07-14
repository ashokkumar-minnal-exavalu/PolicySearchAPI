using System.Diagnostics;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using PolicySearchApi.Common;
using PolicySearchApi.Infrastructure.Cache;
using PolicySearchApi.Infrastructure.Configuration;
using PolicySearchApi.Infrastructure.DuckCreek;
using PolicySearchApi.Infrastructure.Mock;
using PolicySearchApi.Infrastructure.Ods;
using PolicySearchApi.Models;
using PolicySearchApi.Services;
using Xunit;

namespace PolicySearchApi.Tests;

/// <summary>
/// Unit tests for <see cref="PolicySearchService"/> covering the three-tier read cascade.
/// All external dependencies are mocked — no Azure services needed.
/// </summary>
public sealed class PolicyServiceTests
{
  // ── Shared helpers ────────────────────────────────────────────────────────

  private static PolicySearchService BuildService(
    IPolicyCache? cache = null,
    IOdsReadStore? ods = null,
    IDuckCreekClient? sor = null)
  {
    var odsOptions = Options.Create(new OdsOptions
    {
      TimeoutSeconds = 2,
      RetryCount = 1,          // Polly requires >= 1; pipeline skips retry layer if 0
      RetryBaseDelayMs = 50,
      CommandTimeoutSeconds = 5
    });
    var redisOptions = Options.Create(new RedisOptions
    {
      DefaultTtlSeconds = 300,
      CacheKeyPrefix = "test"
    });

    return new PolicySearchService(
      cache         ?? Mock.Of<IPolicyCache>(),
      ods           ?? Mock.Of<IOdsReadStore>(),
      sor           ?? Mock.Of<IDuckCreekClient>(),
      new OdsResiliencePipeline(odsOptions),
      new CacheKeys(redisOptions),
      NullLogger<PolicySearchService>.Instance);
  }

  private static readonly Policy SamplePolicy = new(
    PolicyId: "POL-1001", PolicyNumber: "POL-1001", Status: "Active",
    ProductLine: "Commercial Property", InsuredName: "Acme Ltd",
    EffectiveDate: new DateOnly(2025, 1, 1), ExpirationDate: new DateOnly(2026, 1, 1),
    Premium: 12_500m);

  // ── Tier 1: Cache hit ─────────────────────────────────────────────────────

  [Fact]
  public async Task GetPolicyAsync_CacheHit_ReturnsCachedValue_WithoutCallingOds()
  {
    // Arrange
    var cacheMock = new Mock<IPolicyCache>(MockBehavior.Strict);
    cacheMock
      .Setup(c => c.GetAsync<Policy>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(SamplePolicy);

    var odsMock = new Mock<IOdsReadStore>(MockBehavior.Strict); // strict → will throw if called

    var service = BuildService(cache: cacheMock.Object, ods: odsMock.Object);

    // Act
    var result = await service.GetPolicyAsync("POL-1001", CancellationToken.None);

    // Assert
    result.Should().BeEquivalentTo(SamplePolicy);
    odsMock.VerifyNoOtherCalls(); // ODS must NOT be called on a cache hit
  }

  // ── Tier 2: ODS hit ──────────────────────────────────────────────────────

  [Fact]
  public async Task GetPolicyAsync_CacheMiss_OdsHit_WarmsCache()
  {
    // Arrange
    var cacheMock = new Mock<IPolicyCache>();
    cacheMock
      .Setup(c => c.GetAsync<Policy>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync((Policy?)null);    // cache miss

    var odsMock = new Mock<IOdsReadStore>();
    odsMock
      .Setup(o => o.GetPolicyAsync("POL-1001", It.IsAny<CancellationToken>()))
      .ReturnsAsync(SamplePolicy);

    var service = BuildService(cache: cacheMock.Object, ods: odsMock.Object);

    // Act
    var result = await service.GetPolicyAsync("POL-1001", CancellationToken.None);

    // Assert
    result.Should().BeEquivalentTo(SamplePolicy);
    // Cache must be warmed after an ODS hit.
    cacheMock.Verify(
      c => c.SetAsync(It.IsAny<string>(), SamplePolicy, null, It.IsAny<CancellationToken>()),
      Times.Once);
  }

  // ── Tier 3: SoR hit ──────────────────────────────────────────────────────

  [Fact]
  public async Task GetPolicyAsync_CacheMiss_OdsMiss_SorHit_WarmsCache()
  {
    // Arrange
    var cacheMock = new Mock<IPolicyCache>();
    cacheMock.Setup(c => c.GetAsync<Policy>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync((Policy?)null);

    var odsMock = new Mock<IOdsReadStore>();
    odsMock.Setup(o => o.GetPolicyAsync("POL-9001", It.IsAny<CancellationToken>()))
           .ReturnsAsync((Policy?)null);

    var sorMock = new Mock<IDuckCreekClient>();
    sorMock.Setup(s => s.GetPolicyAsync("POL-9001", It.IsAny<CancellationToken>()))
           .ReturnsAsync(SamplePolicy with { PolicyId = "POL-9001", PolicyNumber = "POL-9001" });

    var service = BuildService(cache: cacheMock.Object, ods: odsMock.Object, sor: sorMock.Object);

    // Act
    var result = await service.GetPolicyAsync("POL-9001", CancellationToken.None);

    // Assert
    result.Should().NotBeNull();
    result!.PolicyId.Should().Be("POL-9001");
    cacheMock.Verify(
      c => c.SetAsync(It.IsAny<string>(), It.IsAny<Policy>(), null, It.IsAny<CancellationToken>()),
      Times.Once);
  }

  // ── Not found ─────────────────────────────────────────────────────────────

  [Fact]
  public async Task GetPolicyAsync_NotFoundInAnyTier_ReturnsNull()
  {
    var cacheMock = new Mock<IPolicyCache>();
    cacheMock.Setup(c => c.GetAsync<Policy>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync((Policy?)null);

    var odsMock = new Mock<IOdsReadStore>();
    odsMock.Setup(o => o.GetPolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
           .ReturnsAsync((Policy?)null);

    var sorMock = new Mock<IDuckCreekClient>();
    sorMock.Setup(s => s.GetPolicyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
           .ReturnsAsync((Policy?)null);

    var service = BuildService(cache: cacheMock.Object, ods: odsMock.Object, sor: sorMock.Object);

    var result = await service.GetPolicyAsync("POL-XXXX", CancellationToken.None);

    result.Should().BeNull();
  }

  // ── SLA: cache-hit response time ─────────────────────────────────────────

  [Fact]
  public async Task GetPolicyAsync_CacheHit_RespondsWithin100ms()
  {
    // A cache hit must be near-instant — well inside the 2.5s SLA.
    var cacheMock = new Mock<IPolicyCache>();
    cacheMock.Setup(c => c.GetAsync<Policy>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync(SamplePolicy);

    var service = BuildService(cache: cacheMock.Object);

    var sw = Stopwatch.StartNew();
    await service.GetPolicyAsync("POL-1001", CancellationToken.None);
    sw.Stop();

    sw.ElapsedMilliseconds.Should().BeLessThan(100,
      "cache hit should be near-instant — in-memory lookup with no I/O");
  }

  // ── Search ────────────────────────────────────────────────────────────────

  [Fact]
  public async Task SearchAsync_DelegatesToOds()
  {
    var expected = new PolicySearchResult(
      Items: new[] { new PolicySearchItem("POL-1001", "POL-1001", "Acme Ltd", "Active") },
      Page: 1, PageSize: 25, TotalCount: 1);

    var odsMock = new Mock<IOdsReadStore>();
    odsMock.Setup(o => o.SearchAsync(It.IsAny<PolicySearchRequest>(), It.IsAny<CancellationToken>()))
           .ReturnsAsync(expected);

    var cacheMock = new Mock<IPolicyCache>();
    var service = BuildService(cache: cacheMock.Object, ods: odsMock.Object);

    var request = new PolicySearchRequest(PolicyNumber: "POL-1001", InsuredName: null, BrokerId: null);
    var result = await service.SearchAsync(request, CancellationToken.None);

    result.TotalCount.Should().Be(1);
    result.Items.Should().HaveCount(1);
  }
}

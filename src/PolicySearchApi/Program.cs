// =============================================================================
//  Program.cs — ASP.NET Core Web API composition root (.NET 10)
//  ================================================================
//  Replaces the former Azure Functions host. Responsibilities:
//    1. Load configuration (appsettings.json → env vars → Key Vault).
//    2. Register all services in the DI container.
//    3. Build the HTTP pipeline (middleware order matters).
//    4. Map routes and start the web server.
//
//  Diagram box: "Compute (Func/ACA)" → now deployed to Azure App Service.
//  Target: end-to-end ≤ 3 s (App:OverallRequestTimeoutMs controls the guard).
// =============================================================================

using Azure.Identity;
using Microsoft.Extensions.Options;
using PolicySearchApi.Common;
using PolicySearchApi.Infrastructure.Cache;
using PolicySearchApi.Infrastructure.Configuration;
using PolicySearchApi.Infrastructure.DuckCreek;
using PolicySearchApi.Infrastructure.Mock;
using PolicySearchApi.Infrastructure.Ods;
using PolicySearchApi.Services;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// ── 1. Configuration: Key Vault ───────────────────────────────────────────
// When KeyVaultUri is set, secrets are layered over appsettings at startup.
// DefaultAzureCredential picks up the App Service Managed Identity in Azure
// and the developer's az login / VS session locally — no secret ever stored.
string? keyVaultUri = builder.Configuration["KeyVaultUri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri))
{
  builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());
}

// ── 2. Observability ─────────────────────────────────────────────────────
// Application Insights auto-collects requests, dependencies, exceptions, and
// custom telemetry. Datadog picks up traces via the dd-trace agent (W3C context).
builder.Services.AddApplicationInsightsTelemetry();

// ── 3. Options (strongly-typed config) — fail fast at startup ────────────
// ValidateOnStart() means a bad setting throws before the first request,
// not halfway through a live call.
bool useMockData = builder.Configuration.GetValue<bool>("UseMockData");

builder.Services.AddOptions<AppOptions>()
  .Bind(builder.Configuration.GetSection(AppOptions.SectionName))
  .ValidateDataAnnotations()
  .ValidateOnStart();

builder.Services.AddOptions<RedisOptions>()
  .Bind(builder.Configuration.GetSection(RedisOptions.SectionName))
  .ValidateDataAnnotations()
  .ValidateOnStart();

builder.Services.AddOptions<OdsOptions>()
  .Bind(builder.Configuration.GetSection(OdsOptions.SectionName))
  .ValidateDataAnnotations()
  .ValidateOnStart();

builder.Services.AddOptions<DuckCreekOptions>()
  .Bind(builder.Configuration.GetSection(DuckCreekOptions.SectionName))
  .ValidateDataAnnotations()
  .ValidateOnStart();

// ── 4. Shared singletons ─────────────────────────────────────────────────
// One resilience pipeline instance is shared — it holds the circuit-breaker state.
builder.Services.AddSingleton<OdsResiliencePipeline>();

// CacheKeys is a singleton that prefixes all keys with the environment name,
// preventing collisions when multiple environments share a Redis cluster.
builder.Services.AddSingleton<CacheKeys>();

// ── 5. Business-logic services ──────────────────────────────────────────
builder.Services.AddScoped<IPolicySearchService, PolicySearchService>();
builder.Services.AddScoped<IReferenceDataService, ReferenceDataService>();

// ── 6. Data layer: MOCK or REAL ──────────────────────────────────────────
// This is the ONE switch that flips the whole app between "runs anywhere with
// sample data" and "talks to real Azure dependencies". Set via appsettings or
// App Service application settings — no code change needed.
if (useMockData)
{
  builder.Services.AddSingleton<IPolicyCache, InMemoryPolicyCache>();
  builder.Services.AddSingleton<IOdsReadStore, InMemoryOdsReadStore>();
  builder.Services.AddSingleton<IDuckCreekClient, MockDuckCreekClient>();
}
else
{
  RegisterRealDataClients(builder.Services);
}

// ── 7. ASP.NET Core pipeline ─────────────────────────────────────────────
builder.Services.AddControllers()
  .AddJsonOptions(options =>
  {
    // Use camelCase JSON (matches industry default for REST APIs).
    options.JsonSerializerOptions.PropertyNamingPolicy =
      System.Text.Json.JsonNamingPolicy.CamelCase;
    // Serialize DateOnly as "yyyy-MM-dd" (ISO 8601).
    options.JsonSerializerOptions.Converters.Add(
      new System.Text.Json.Serialization.JsonStringEnumConverter());
  });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi(); // .NET 10 built-in OpenAPI (replaces Swashbuckle)

// Health checks: used by APIM health probe, App Service health path, and ACA liveness.
builder.Services.AddHealthChecks();

// Correlation middleware: IMiddleware → resolved from DI, logger injected.
builder.Services.AddTransient<CorrelationMiddleware>();

// ─────────────────────────────────────────────────────────────────────────
var app = builder.Build();
// ─────────────────────────────────────────────────────────────────────────

// ── 8. Middleware pipeline (order is significant) ────────────────────────
// Correlation id must run FIRST so every log line below it carries the id.
app.UseMiddleware<CorrelationMiddleware>();

if (app.Environment.IsDevelopment())
{
  // Swagger UI only in development — not exposed in production (APIM owns the portal).
  app.MapOpenApi();
}

app.UseHttpsRedirection();

// ── 9. Routes ────────────────────────────────────────────────────────────
app.MapControllers();

// /health — APIM policy, App Service health check path, ACA liveness probe.
app.MapHealthChecks("/health");

app.Run();

// =============================================================================
//  Local function: registers the REAL Redis / SQL / Duck Creek clients.
//  Kept here so the wiring above stays readable.
// =============================================================================
static void RegisterRealDataClients(IServiceCollection services)
{
  // Redis: one shared multiplexer (connection) for the entire app lifetime.
  // TODO(client): for Managed-Identity auth to Azure Cache for Redis, integrate
  // the 'Microsoft.Azure.StackExchangeRedis' extension to inject an AAD token.
  services.AddSingleton<IConnectionMultiplexer>(sp =>
  {
    RedisOptions options = sp.GetRequiredService<IOptions<RedisOptions>>().Value;
    return ConnectionMultiplexer.Connect(options.ConnectionString);
  });
  services.AddSingleton<IPolicyCache, RedisPolicyCache>();

  // Azure SQL ODS read store — Managed Identity auth, no password in config.
  services.AddSingleton<IOdsReadStore, SqlOdsReadStore>();

  // Duck Creek — "typed HttpClient". The framework creates the HttpClient,
  // applies our token handler (Managed Identity bearer) and the standard
  // resilience handler (timeout · retry · circuit-breaker), then injects into the client.
  services.AddTransient<DuckCreekTokenHandler>();
  services.AddHttpClient<IDuckCreekClient, DuckCreekClient>((sp, client) =>
  {
    DuckCreekOptions options = sp.GetRequiredService<IOptions<DuckCreekOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(options.HttpTimeoutSeconds);
  })
  .AddHttpMessageHandler<DuckCreekTokenHandler>()
  .AddStandardResilienceHandler();
}

// Expose the Program class for WebApplicationFactory in integration tests.
public partial class Program { }

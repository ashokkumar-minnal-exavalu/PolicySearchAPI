using Microsoft.Extensions.Logging;

namespace PolicySearchApi.Common;

/// <summary>
/// ASP.NET Core middleware that propagates a correlation id on every HTTP request.
/// A correlation id lets us follow one request across APIM → App Service → cache →
/// ODS → Duck Creek when reading traces (diagram: observability / Datadog APM).
/// </summary>
/// <remarks>
/// Registered in <c>Program.cs</c> via <c>app.UseMiddleware&lt;CorrelationMiddleware&gt;()</c>.
/// It implements <see cref="IMiddleware"/> (the strongly-typed variant) so ASP.NET Core
/// resolves it from DI — the logger is injected automatically.
/// </remarks>
public sealed class CorrelationMiddleware : IMiddleware
{
  /// <summary>The HTTP header we read the incoming id from / write the id back on.</summary>
  public const string HeaderName = "x-correlation-id";

  private readonly ILogger<CorrelationMiddleware> _logger;

  public CorrelationMiddleware(ILogger<CorrelationMiddleware> logger)
  {
    _logger = logger;
  }

  /// <summary>
  /// Runs for every HTTP request. Anything before <c>await next(context)</c>
  /// runs on the way IN; anything after runs on the way OUT.
  /// </summary>
  public async Task InvokeAsync(HttpContext context, RequestDelegate next)
  {
    string correlationId;
    if (context.Request.Headers.TryGetValue(HeaderName, out var incoming) &&
        !string.IsNullOrWhiteSpace(incoming))
    {
      // Reuse the id APIM/the caller already assigned so the distributed trace joins up.
      correlationId = incoming.ToString();
    }
    else
    {
      // No id supplied — mint a fresh one (compact, no hyphens for log readability).
      correlationId = Guid.NewGuid().ToString("N");
    }

    // Echo the id back on the response so the caller (or APIM) can correlate.
    context.Response.Headers[HeaderName] = correlationId;

    // Store it in HttpContext.Items for downstream code that needs it
    // (e.g. structured logging enrichment or outbound request headers).
    context.Items[HeaderName] = correlationId;

    // BeginScope attaches the id to every log line written during this request.
    using (_logger.BeginScope(new Dictionary<string, object>
           {
             [HeaderName]              = correlationId,
             [Telemetry.Tags.Endpoint] = context.Request.Path
           }))
    {
      await next(context);
    }
  }
}

using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Options;
using PolicySearchApi.Infrastructure.Configuration;

namespace PolicySearchApi.Infrastructure.DuckCreek;

/// <summary>
/// A <see cref="DelegatingHandler"/> that attaches an Entra ID (Azure AD) bearer
/// token to every outgoing Duck Creek request, acquired via the app's Managed
/// Identity. This keeps auth out of <see cref="DuckCreekClient"/> and means no
/// secret is ever stored (diagram: "Managed Identities · no stored creds").
/// </summary>
/// <remarks>
/// A DelegatingHandler sits in the HttpClient pipeline: it can modify a request
/// on the way out (here, add the Authorization header) and then call the next
/// handler. It is plugged in via <c>AddHttpMessageHandler</c> in Program.cs.
///
/// <see cref="DefaultAzureCredential"/> resolves to the Managed Identity in Azure
/// and to your developer sign-in (Azure CLI / VS) locally, so the same code works
/// in both places.
/// </remarks>
public sealed class DuckCreekTokenHandler : DelegatingHandler
{
  private readonly TokenCredential _credential = new DefaultAzureCredential();
  private readonly DuckCreekOptions _options;

  public DuckCreekTokenHandler(IOptions<DuckCreekOptions> options)
  {
    _options = options.Value;
  }

  protected override async Task<HttpResponseMessage> SendAsync(
    HttpRequestMessage request,
    CancellationToken cancellationToken)
  {
    // The Azure Identity library caches tokens internally, so this is cheap to
    // call per request — it only fetches a new token when the old one expires.
    AccessToken token = await _credential.GetTokenAsync(
      new TokenRequestContext(new[] { _options.Scope }),
      cancellationToken);

    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
    return await base.SendAsync(request, cancellationToken);
  }
}

using System.ComponentModel.DataAnnotations;

namespace PolicySearchApi.Infrastructure.Configuration;

/// <summary>
/// Settings for calling the Duck Creek system-of-record over HTTPS.
/// Bound from the <c>DuckCreek</c> configuration section.
/// </summary>
public sealed class DuckCreekOptions
{
  /// <summary>Configuration section name: <c>DuckCreek</c>.</summary>
  public const string SectionName = "DuckCreek";

  /// <summary>
  /// Base URL of the Duck Creek API, e.g. <c>https://duckcreek.internal/api/v2/</c>.
  /// Must end with a trailing slash so relative paths resolve correctly.
  /// </summary>
  [Required]
  [Url]
  public string BaseUrl { get; set; } = string.Empty;

  /// <summary>
  /// The Entra ID (Azure AD) scope requested when acquiring an access token for
  /// Duck Creek via Managed Identity, e.g. <c>api://duckcreek/.default</c>.
  /// </summary>
  [Required]
  [MaxLength(256)]
  public string Scope { get; set; } = string.Empty;

  /// <summary>
  /// HTTP timeout for Duck Creek calls (seconds).
  /// The <c>AddStandardResilienceHandler</c> in Program.cs already applies
  /// per-attempt timeouts; this is a hard ceiling for the whole request.
  /// </summary>
  [Range(1, 60)]
  public int HttpTimeoutSeconds { get; set; } = 10;
}

using Microsoft.AspNetCore.Http;

namespace PolicySearchApi.Models;

/// <summary>
/// Central factory for HTTP error responses. Every error we return follows the
/// RFC 7807 "problem details" shape (a small standard JSON error body), so the
/// whole API is consistent. <see cref="Results"/> is the ASP.NET Core helper for
/// building HTTP responses; <c>Results.Problem(...)</c> produces the 7807 body.
/// </summary>
/// <remarks>
/// A <c>static class</c> can never be instantiated — it is just a home for
/// related helper methods. We centralise error creation here so the Functions
/// don't each hand-roll their own error JSON.
/// </remarks>
public static class ApiError
{
  /// <summary>404 — the requested resource does not exist.</summary>
  public static IResult NotFound(string detail) =>
    Results.Problem(
      title: "Resource not found",
      detail: detail,
      statusCode: StatusCodes.Status404NotFound);

  /// <summary>400 — the caller sent invalid input.</summary>
  public static IResult BadRequest(string detail) =>
    Results.Problem(
      title: "Invalid request",
      detail: detail,
      statusCode: StatusCodes.Status400BadRequest);

  /// <summary>
  /// 502 — an upstream dependency (ODS or Duck Creek) failed or the circuit
  /// breaker is open. We hide internal details from the caller on purpose.
  /// </summary>
  public static IResult Upstream(string detail = "A downstream dependency is unavailable. Please retry.") =>
    Results.Problem(
      title: "Upstream dependency error",
      detail: detail,
      statusCode: StatusCodes.Status502BadGateway);
}

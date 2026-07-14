namespace PolicySearchApi.Models;

/// <summary>
/// A single insurance policy as returned by the read API.
/// </summary>
/// <remarks>
/// This is a C# <c>record</c>. A record is a lightweight, immutable data holder:
/// once created its values never change, and two records are considered "equal"
/// when all their values match (value-based equality). Records are perfect for
/// DTOs (Data Transfer Objects) — the plain data we send back over HTTP.
///
/// The parameters below are "positional properties": writing them in the header
/// automatically creates a public read-only property for each one.
/// </remarks>
public record Policy(
  string PolicyId,
  string PolicyNumber,
  string Status,
  string ProductLine,
  string InsuredName,
  DateOnly EffectiveDate,
  DateOnly ExpirationDate,
  decimal Premium);

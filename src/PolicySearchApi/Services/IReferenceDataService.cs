using PolicySearchApi.Models;

namespace PolicySearchApi.Services;

/// <summary>
/// Business logic for reference/lookup data. Reference data is served from the
/// cache and ODS only (the system-of-record is not consulted for lookups).
/// </summary>
public interface IReferenceDataService
{
  /// <summary>
  /// Return all reference items for a lookup domain (e.g. "states"), or
  /// <c>null</c> if the domain is unknown.
  /// </summary>
  Task<IReadOnlyList<ReferenceItem>?> GetAsync(string domain, CancellationToken cancellationToken);
}

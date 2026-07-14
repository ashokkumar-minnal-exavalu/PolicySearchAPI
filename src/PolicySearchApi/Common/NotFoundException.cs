namespace PolicySearchApi.Common;

/// <summary>
/// Thrown when a specifically-requested resource does not exist anywhere in the
/// cache → ODS → system-of-record cascade.
/// </summary>
/// <remarks>
/// Note: for the read endpoints we usually model "not found" by returning
/// <c>null</c> from the service (cheaper than throwing). This exception exists
/// for the cases where an exception is the clearer choice — it is included so the
/// team has the pattern available.
/// </remarks>
public sealed class NotFoundException : Exception
{
  public NotFoundException(string message)
    : base(message)
  {
  }
}

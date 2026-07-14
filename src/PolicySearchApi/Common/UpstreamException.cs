namespace PolicySearchApi.Common;

/// <summary>
/// Thrown when a downstream dependency (Azure SQL ODS or Duck Creek) fails in a
/// way we cannot recover from. The Functions catch this and translate it into a
/// 502 response via <see cref="Models.ApiError.Upstream(string)"/>.
/// </summary>
/// <remarks>
/// Defining our own exception type (deriving from <see cref="Exception"/>) lets
/// us tell "the dependency broke" apart from ordinary bugs, and catch only what
/// we mean to.
/// </remarks>
public sealed class UpstreamException : Exception
{
  public UpstreamException(string message, Exception? innerException = null)
    : base(message, innerException)
  {
  }
}

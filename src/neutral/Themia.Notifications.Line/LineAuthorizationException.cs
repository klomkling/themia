namespace Themia.Notifications.Line;

/// <summary>
/// LINE answered 401 or 403: the channel access token is wrong or expired, or the account or plan may not use the
/// endpoint. This is a deployment error, not a failure of one message.
/// </summary>
public sealed class LineAuthorizationException : Exception
{
    /// <summary>Creates the exception for the given HTTP status code.</summary>
    /// <param name="statusCode">The status code LINE returned.</param>
    public LineAuthorizationException(int statusCode)
        : base($"LINE refused the channel access token (HTTP {statusCode}). Check the token and the account's permissions.")
        => StatusCode = statusCode;

    /// <summary>The status code LINE returned.</summary>
    public int StatusCode { get; }
}

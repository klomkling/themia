namespace Themia.Notifications.Line;

/// <summary>
/// Outcome of <see cref="ILineMessagingClient.GetReachabilityAsync"/>. The answer is advisory: it reports whether
/// LINE returns the user's profile, which is not the same as whether a push would be delivered.
/// </summary>
public enum LineReachability
{
    /// <summary>The client is disabled and no request was made.</summary>
    Disabled,

    /// <summary>
    /// LINE returned the profile. LINE also does this for a non-friend who has messaged the account, so this
    /// does not prove friendship.
    /// </summary>
    Reachable,

    /// <summary>
    /// LINE returned no profile. This covers not a friend, blocked, an unknown id and a user who has not consented
    /// to profile access; LINE does not say which.
    /// </summary>
    Unreachable,

    /// <summary>LINE answered 429.</summary>
    RateLimited,

    /// <summary>A server error other than 501 or 505, a network failure or a timeout, after all attempts.</summary>
    TransientFailure,

    /// <summary>LINE refused the request for another reason, or answered 501 or 505.</summary>
    Rejected,
}

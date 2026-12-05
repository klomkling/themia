namespace Themia.Notifications.Line;

/// <summary>Outcome of <see cref="ILineMessagingClient.PushAsync"/>.</summary>
public enum LinePushStatus
{
    /// <summary>The client is disabled and no request was made. Do not record the message as sent.</summary>
    Disabled,

    /// <summary>
    /// LINE accepted the request, now or earlier under the same retry key. This is not proof of delivery:
    /// LINE also accepts pushes to users who blocked the account, are not friends or deleted their account.
    /// </summary>
    Accepted,

    /// <summary>
    /// LINE answered 429: a request rate or concurrency limit, or the monthly message quota. The client does not
    /// retry it; a quota refusal keeps failing until the quota is raised or the month ends.
    /// </summary>
    RateLimited,

    /// <summary>A server error other than 501 or 505, a network failure or a timeout, after all attempts. The message may or may not have been accepted.</summary>
    TransientFailure,

    /// <summary>
    /// LINE refused the request, for example an unknown user id or an invalid message, or answered 501 or 505.
    /// Retrying does not help.
    /// </summary>
    Rejected,
}

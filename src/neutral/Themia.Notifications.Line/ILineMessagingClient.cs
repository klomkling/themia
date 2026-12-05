namespace Themia.Notifications.Line;

/// <summary>Sends messages through the LINE Messaging API with one channel access token.</summary>
public interface ILineMessagingClient
{
    /// <summary>Pushes one text message, with an optional link on its own line, to one user.</summary>
    /// <param name="userId">The LINE user id: <c>U</c> followed by 32 lowercase hexadecimal characters.</param>
    /// <param name="text">The message text. LINE limits the length; a message over the limit is <see cref="LinePushStatus.Rejected"/>.</param>
    /// <param name="link">An absolute http or https link appended after the text, or null.</param>
    /// <param name="retryKey">
    /// Identifies one message to one recipient. Never share it between recipients or messages, for example by using
    /// a business record id alone: LINE answers the second push with a conflict, which is reported as
    /// <see cref="LinePushStatus.Accepted"/> although nothing was sent. A caller that retries later must pass the same
    /// key with the same recipient and content, within 24 hours of the first request; after that LINE can send the
    /// message again.
    /// </param>
    /// <param name="cancellationToken">Cancels the call, including any wait between attempts.</param>
    /// <returns>What LINE did with the request.</returns>
    /// <remarks>
    /// With the default options a call can take three attempts of up to 10 seconds each, plus the waits between them:
    /// about 33 seconds. At the option limits (five retries, a five-minute timeout) it can take more than 30 minutes.
    /// Set a job timeout above your worst case. These figures cover this client only: a resilience handler the host
    /// adds to all HttpClients retries on top of these attempts and applies its own time limits.
    /// </remarks>
    /// <exception cref="ArgumentException">An argument is invalid.</exception>
    /// <exception cref="LineAuthorizationException">LINE refused the channel access token.</exception>
    Task<LinePushStatus> PushAsync(
        string userId, string text, Uri? link, Guid retryKey, CancellationToken cancellationToken = default);

    /// <summary>Asks LINE for the user's profile to judge whether the user is reachable. The answer is advisory.</summary>
    /// <param name="userId">The LINE user id: <c>U</c> followed by 32 lowercase hexadecimal characters.</param>
    /// <param name="cancellationToken">Cancels the call, including any wait between attempts.</param>
    /// <returns>What LINE reports about the user. No profile data is returned.</returns>
    /// <exception cref="ArgumentException">The user id is invalid.</exception>
    /// <exception cref="LineAuthorizationException">LINE refused the channel access token.</exception>
    Task<LineReachability> GetReachabilityAsync(string userId, CancellationToken cancellationToken = default);
}

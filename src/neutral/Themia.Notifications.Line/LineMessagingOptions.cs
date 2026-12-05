namespace Themia.Notifications.Line;

/// <summary>Options for the LINE Messaging API client.</summary>
public sealed class LineMessagingOptions
{
    internal const int MaxRetriesLimit = 5;
    internal static readonly TimeSpan TimeoutLimit = TimeSpan.FromMinutes(5);

    /// <summary>Whether the client calls LINE. Off by default.</summary>
    public bool Enabled { get; set; }

    /// <summary>The Messaging API channel access token. Required when <see cref="Enabled"/> is true.</summary>
    public string ChannelAccessToken { get; set; } = string.Empty;

    /// <summary>
    /// Retries after a server error other than 501 or 505, a network failure or a timeout, from 0 to 5. Set 0 when the caller has its own
    /// outbox and retry schedule.
    /// </summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>The time limit of one attempt.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    // A character outside printable ASCII cannot go in a header and would surface later as a send failure.
    internal bool HasUsableToken() =>
        !string.IsNullOrEmpty(ChannelAccessToken) && ChannelAccessToken.All(c => c is > ' ' and <= '~');
}

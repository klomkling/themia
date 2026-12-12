namespace Themia.Telegram;

/// <summary>The answer of <see cref="ITelegramBotClient.SendMessageAsync"/>. The client never retries and never sleeps: the caller decides.</summary>
public sealed class TelegramSendResult
{
    /// <summary>What happened.</summary>
    public TelegramSendOutcome Outcome { get; init; }

    /// <summary><see langword="true"/> only for <see cref="TelegramSendOutcome.Sent"/>.</summary>
    public bool Succeeded => Outcome == TelegramSendOutcome.Sent;

    /// <summary>
    /// The id Telegram gave the message, when <see cref="Succeeded"/> and Telegram's reply could be read. It is
    /// <see langword="null"/> when Telegram accepted the message but the reply body was missing or unreadable: do not resend then.
    /// </summary>
    public long? MessageId { get; init; }

    /// <summary>
    /// How long Telegram asked callers to wait, on a rate limit. The value is Telegram's own, uncapped: cap your own wait.
    /// <see langword="null"/> when Telegram gave none.
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>The HTTP status Telegram answered with, or <see langword="null"/> when no answer arrived.</summary>
    public int? ErrorCode { get; init; }

    /// <summary>
    /// Telegram's error text (cut to 256 characters) for a refused request, for diagnosis. It can quote part of the message
    /// text, so treat it as content: do not put it in a log that must stay free of message text.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// When a group became a supergroup, its new chat id. The outcome is <see cref="TelegramSendOutcome.Terminal"/> and nothing is
    /// resent: store the new id and send again.
    /// </summary>
    public long? MigratedToChatId { get; init; }

    /// <summary>Prints the outcome only: the description can quote message text.</summary>
    public override string ToString() => $"{nameof(TelegramSendResult)}({Outcome})";
}

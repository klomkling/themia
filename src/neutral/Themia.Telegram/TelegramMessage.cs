namespace Themia.Telegram;

/// <summary>A text message for <see cref="ITelegramBotClient.SendMessageAsync"/>.</summary>
public sealed class TelegramMessage
{
    /// <summary>The target chat id: a user, a group (negative) or a channel. Not a username.</summary>
    public long ChatId { get; init; }

    /// <summary>
    /// The text. Telegram allows 1 to 4096 characters <em>after</em> it parses markup, so the length is not checked here: a text
    /// Telegram finds too long comes back as <see cref="TelegramSendOutcome.Terminal"/>.
    /// </summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>How the text is read. Defaults to <see cref="TelegramParseMode.None"/>.</summary>
    public TelegramParseMode ParseMode { get; init; }

    /// <summary>Turns off the link preview. Defaults to <see langword="true"/>.</summary>
    public bool DisableLinkPreview { get; init; } = true;

    /// <summary>One row of inline buttons under the message, or <see langword="null"/>.</summary>
    public IReadOnlyList<TelegramButton>? Buttons { get; init; }

    /// <summary>Prints no chat id or text.</summary>
    public override string ToString() => nameof(TelegramMessage);
}

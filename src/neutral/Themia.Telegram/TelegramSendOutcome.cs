namespace Themia.Telegram;

/// <summary>What happened to one <see cref="ITelegramBotClient.SendMessageAsync"/> call.</summary>
public enum TelegramSendOutcome
{
    /// <summary>Telegram accepted the message. Not proof that the person read it.</summary>
    Sent = 1,

    /// <summary>Telegram is not enabled or no bot token is set. Nothing was sent: do not record the message as sent.</summary>
    Disabled,

    /// <summary>A network fault, a timeout, a 5xx or a rate limit. Retrying later may work; see <see cref="TelegramSendResult.RetryAfter"/>.</summary>
    Transient,

    /// <summary>The bot cannot message this chat: the person blocked the bot, never started it, or the chat is gone. Stop trying this recipient.</summary>
    RecipientUnreachable,

    /// <summary>Telegram refused the request and a retry will not help: a bad token, a malformed message, a migrated chat. See <see cref="TelegramSendResult.Description"/>.</summary>
    Terminal,
}

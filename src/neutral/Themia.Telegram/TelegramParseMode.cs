namespace Themia.Telegram;

/// <summary>How Telegram reads <see cref="TelegramMessage.Text"/>.</summary>
public enum TelegramParseMode
{
    /// <summary>Plain text. Nothing is interpreted.</summary>
    None,

    /// <summary>
    /// Telegram HTML. The caller must escape <c>&lt;</c>, <c>&gt;</c> and <c>&amp;</c> in any user data, or Telegram refuses the whole
    /// message (<see cref="TelegramSendOutcome.Terminal"/>).
    /// </summary>
    Html,
}

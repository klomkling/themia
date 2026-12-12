namespace Themia.Telegram;

/// <summary>
/// Settings for one Telegram bot. Disabled by default: while <see cref="Enabled"/> is <see langword="false"/> nothing is
/// validated, the initData validator answers <see cref="TelegramInitDataOutcome.Disabled"/> and the webhook check refuses every
/// request.
/// </summary>
public sealed class TelegramOptions
{
    internal static readonly TimeSpan InitDataMaxAgeLimit = TimeSpan.FromHours(1);
    internal static readonly TimeSpan TimeoutLimit = TimeSpan.FromMinutes(5);

    /// <summary>Master switch. Defaults to <see langword="false"/>.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The bot token from BotFather, <c>123456:ABC-def</c>. Keep it in the environment or a secret store, never in a file under
    /// source control. It is a credential for the whole bot and is used as the key that signs <c>initData</c>.
    /// </summary>
    public string BotToken { get; set; } = string.Empty;

    /// <summary>
    /// The value Telegram echoes in <c>X-Telegram-Bot-Api-Secret-Token</c> on every webhook call: 16 to 256 characters of
    /// <c>A-Z a-z 0-9 _ -</c>. Needed only by a host that receives webhooks (see <c>AddThemiaTelegramWebhook</c>); a send-only
    /// host leaves it empty and every webhook check then fails closed.
    /// </summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>
    /// How old an <c>initData</c> <c>auth_date</c> may be. Defaults to five minutes, at most one hour. <c>initData</c> is a bearer
    /// credential until it expires; the package keeps no record of which ones were used, so one-time use is the caller's job.
    /// </summary>
    public TimeSpan InitDataMaxAge { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How long one Bot API call may take. Defaults to ten seconds, at most five minutes.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);
}

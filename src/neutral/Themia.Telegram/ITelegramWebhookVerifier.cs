namespace Themia.Telegram;

/// <summary>Checks the secret Telegram echoes on every webhook call.</summary>
public interface ITelegramWebhookVerifier
{
    /// <summary>
    /// Whether <paramref name="presentedSecret"/>, the value of the <c>X-Telegram-Bot-Api-Secret-Token</c> header, equals the
    /// configured <see cref="TelegramOptions.WebhookSecret"/>. Constant-time. <see langword="false"/> when Telegram is not enabled,
    /// no secret is configured, or the header is missing or empty: it fails closed.
    /// </summary>
    /// <param name="presentedSecret">The header value, or <see langword="null"/> when the header is absent.</param>
    /// <returns><see langword="true"/> only for a match.</returns>
    bool IsValid(string? presentedSecret);
}

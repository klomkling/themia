namespace Themia.Telegram;

/// <summary>Checks the <c>initData</c> a Telegram Mini App hands to its page. No network call, no logging.</summary>
public interface ITelegramInitDataValidator
{
    /// <summary>
    /// Verifies <paramref name="initData"/> (the raw <c>Telegram.WebApp.initData</c> query string, not <c>initDataUnsafe</c>) with the
    /// bot token. Never throws on bad input. Never trust a user id from anywhere else.
    /// </summary>
    /// <param name="initData">The raw string as the page received it.</param>
    /// <returns>The outcome, and the verified user when it is <see cref="TelegramInitDataOutcome.Valid"/>.</returns>
    TelegramInitDataResult Validate(string? initData);
}

using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Themia.Telegram;

internal sealed class TelegramWebhookVerifier(IOptions<TelegramOptions> options) : ITelegramWebhookVerifier
{
    public bool IsValid(string? presentedSecret)
    {
        var settings = options.Value;
        if (!settings.Enabled || string.IsNullOrEmpty(settings.WebhookSecret) || string.IsNullOrEmpty(presentedSecret))
        {
            return false;
        }

        // Hash both sides first so the comparison takes the same time whatever the length of the presented value.
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(settings.WebhookSecret));
        var presented = SHA256.HashData(Encoding.UTF8.GetBytes(presentedSecret));
        return CryptographicOperations.FixedTimeEquals(expected, presented);
    }
}

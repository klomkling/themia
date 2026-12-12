using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Themia.Telegram;

/// <summary>
/// The check Telegram documents for Mini App <c>initData</c>: HMAC-SHA256 over the sorted <c>key=value</c> lines with the key
/// <c>HMAC_SHA256("WebAppData", botToken)</c>. Writes no logs: the input is a bearer credential.
/// </summary>
internal sealed class TelegramInitDataValidator(IOptions<TelegramOptions> options, TimeProvider clock) : ITelegramInitDataValidator
{
    internal const int MaxInputLength = 16 * 1024;
    internal const int MaxStartParamLength = 512;
    internal const int AllowedFutureSkewSeconds = 60;
    private const int HashHexLength = 64;

    private static readonly byte[] WebAppDataKey = Encoding.UTF8.GetBytes("WebAppData");
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly long MaxUnixSeconds = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    public TelegramInitDataResult Validate(string? initData)
    {
        var settings = options.Value;
        if (!settings.Enabled || string.IsNullOrEmpty(settings.BotToken))
        {
            return Refused(TelegramInitDataOutcome.Disabled);
        }

        if (string.IsNullOrEmpty(initData) || initData.Length > MaxInputLength)
        {
            return Refused(TelegramInitDataOutcome.Malformed);
        }

        var parsed = TryParse(initData, out var fields);
        if (parsed != TelegramInitDataOutcome.Valid)
        {
            return Refused(parsed);
        }

        if (!fields.TryGetValue("hash", out var presentedHash)
            || !fields.TryGetValue("auth_date", out var authDateRaw)
            || !fields.TryGetValue("user", out var userJson))
        {
            return Refused(TelegramInitDataOutcome.MissingField);
        }

        if (presentedHash.Length != HashHexLength || !presentedHash.All(char.IsAsciiHexDigitLower))
        {
            return Refused(TelegramInitDataOutcome.Malformed);
        }

        if (!SignatureMatches(settings.BotToken, fields, presentedHash))
        {
            return Refused(TelegramInitDataOutcome.SignatureMismatch);
        }

        if (!long.TryParse(authDateRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var authDateUnix)
            || authDateUnix > MaxUnixSeconds)
        {
            return Refused(TelegramInitDataOutcome.Malformed);
        }

        var authDate = DateTimeOffset.FromUnixTimeSeconds(authDateUnix);
        var age = clock.GetUtcNow() - authDate;
        if (age > settings.InitDataMaxAge)
        {
            return Refused(TelegramInitDataOutcome.Expired);
        }

        if (age < TimeSpan.FromSeconds(-AllowedFutureSkewSeconds))
        {
            return Refused(TelegramInitDataOutcome.FutureDated);
        }

        var user = TryReadUser(userJson);
        if (user is null)
        {
            return Refused(TelegramInitDataOutcome.InvalidUser);
        }

        fields.TryGetValue("start_param", out var startParam);
        return new TelegramInitDataResult
        {
            Outcome = TelegramInitDataOutcome.Valid,
            User = user,
            StartParam = startParam,
            AuthDate = authDate,
            Hash = presentedHash,
        };
    }

    private static TelegramInitDataResult Refused(TelegramInitDataOutcome outcome) => new() { Outcome = outcome };

    private static bool SignatureMatches(string botToken, Dictionary<string, string> fields, string presentedHash)
    {
        // Only `hash` is left out: every other received field, `signature` included, is part of the signed string.
        var dataCheckString = string.Join('\n', fields
            .Where(kv => kv.Key != "hash")
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{kv.Key}={kv.Value}"));

        var secretKey = HMACSHA256.HashData(WebAppDataKey, Encoding.UTF8.GetBytes(botToken));
        var expected = HMACSHA256.HashData(secretKey, Encoding.UTF8.GetBytes(dataCheckString));
        return CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(presentedHash));
    }

    /// <summary>
    /// Splits the query string into decoded fields. A repeated name, an empty segment, a bad escape or a raw line break in a name or
    /// value is refused: the signed string is joined with line breaks, so a value that carries one could swallow the field after it.
    /// </summary>
    private static TelegramInitDataOutcome TryParse(string initData, out Dictionary<string, string> fields)
    {
        fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var segment in initData.Split('&'))
        {
            var separator = segment.IndexOf('=');
            if (separator <= 0)
            {
                return TelegramInitDataOutcome.Malformed;
            }

            var name = Decode(segment.AsSpan(0, separator));
            var value = Decode(segment.AsSpan(separator + 1));
            // '=' in a name would sign the same line as a shorter name with '=' in its value.
            if (name is null || value is null || name.Contains('=') || HasLineBreak(name) || HasLineBreak(value))
            {
                return TelegramInitDataOutcome.Malformed;
            }

            if (!fields.TryAdd(name, value))
            {
                return TelegramInitDataOutcome.DuplicateKey;
            }
        }

        return fields.TryGetValue("start_param", out var startParam) && startParam.Length > MaxStartParamLength
            ? TelegramInitDataOutcome.Malformed
            : TelegramInitDataOutcome.Valid;
    }

    private static bool HasLineBreak(string text) => text.AsSpan().IndexOfAny('\n', '\r') >= 0;

    /// <summary>Form decoding: <c>+</c> is a space, <c>%XX</c> is a byte, the bytes are UTF-8. <see langword="null"/> on a bad escape or bad UTF-8.</summary>
    private static string? Decode(ReadOnlySpan<char> encoded)
    {
        var bytes = new List<byte>(encoded.Length);
        Span<byte> one = stackalloc byte[4];
        for (var i = 0; i < encoded.Length; i++)
        {
            var c = encoded[i];
            if (c == '%')
            {
                if (i + 2 >= encoded.Length
                    || !char.IsAsciiHexDigit(encoded[i + 1])
                    || !char.IsAsciiHexDigit(encoded[i + 2]))
                {
                    return null;
                }

                bytes.Add(Convert.ToByte(encoded.Slice(i + 1, 2).ToString(), 16));
                i += 2;
            }
            else if (c == '+')
            {
                bytes.Add((byte)' ');
            }
            else
            {
                // A surrogate pair is encoded together; a lone surrogate cannot be UTF-8 and is refused.
                var width = char.IsHighSurrogate(c) && i + 1 < encoded.Length && char.IsLowSurrogate(encoded[i + 1]) ? 2 : 1;
                if (char.IsSurrogate(c) && width == 1)
                {
                    return null;
                }

                var written = Encoding.UTF8.GetBytes(encoded.Slice(i, width), one);
                for (var b = 0; b < written; b++)
                {
                    bytes.Add(one[b]);
                }

                i += width - 1;
            }
        }

        try
        {
            return StrictUtf8.GetString(bytes.ToArray());
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static TelegramUser? TryReadUser(string userJson)
    {
        try
        {
            using var document = JsonDocument.Parse(userJson);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                // Read every name once so a lone surrogate escape anywhere refuses the user, wherever it sits.
                foreach (var property in root.EnumerateObject())
                {
                    _ = property.Name;
                }
            }

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("id", out var id)
                || id.ValueKind != JsonValueKind.Number
                || !id.TryGetInt64(out var userId)
                || userId <= 0)
            {
                return null;
            }

            return new TelegramUser
            {
                Id = userId,
                Username = ReadString(root, "username"),
                FirstName = ReadString(root, "first_name"),
                LastName = ReadString(root, "last_name"),
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // JsonDocument.Parse accepts a lone surrogate escape; reading the string or matching the name then throws.
            return null;
        }
    }

    private static string? ReadString(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

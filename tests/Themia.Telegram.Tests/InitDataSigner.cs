using System.Security.Cryptography;
using System.Text;

namespace Themia.Telegram.Tests;

/// <summary>Builds <c>initData</c> the way Telegram does, so tests can sign hostile-but-correctly-signed input.</summary>
internal static class InitDataSigner
{
    public const string Token = "123456:ABC-def_GHI";
    public static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
    public const string UserJson = "{\"id\":42,\"first_name\":\"Ann\",\"username\":\"ann\"}";

    /// <summary>Signs the given decoded fields (the data-check-string is built from them as they are) and returns the query string.</summary>
    public static string Sign(IEnumerable<KeyValuePair<string, string>> fields, string token = Token)
    {
        var list = fields.ToList();
        var check = string.Join('\n', list.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key}={f.Value}"));
        var secret = HMACSHA256.HashData(Encoding.UTF8.GetBytes("WebAppData"), Encoding.UTF8.GetBytes(token));
        var hash = Convert.ToHexString(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(check))).ToLowerInvariant();
        return string.Join('&', list.Append(new("hash", hash)).Select(f => $"{Uri.EscapeDataString(f.Key)}={Uri.EscapeDataString(f.Value)}"));
    }

    public static string Valid(string? authDate = null, string? user = null, params (string Key, string Value)[] extra)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("auth_date", authDate ?? Now.ToUnixTimeSeconds().ToString()),
            new("query_id", "AAH-test"),
        };
        if (user != "<omit>")
        {
            fields.Add(new("user", user ?? UserJson));
        }

        fields.AddRange(extra.Select(e => new KeyValuePair<string, string>(e.Key, e.Value)));
        return Sign(fields);
    }
}

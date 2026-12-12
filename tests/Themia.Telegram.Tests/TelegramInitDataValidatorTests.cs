using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Themia.Telegram.Tests;

public sealed class TelegramInitDataValidatorTests
{
    private const string Alphabet = "ab=&%+0123456789ABCDEFhash_\n\ud800 ";

    private static TelegramInitDataValidator Create(Action<TelegramOptions>? tweak = null, DateTimeOffset? now = null)
    {
        var o = new TelegramOptions { Enabled = true, BotToken = InitDataSigner.Token };
        tweak?.Invoke(o);
        return new TelegramInitDataValidator(Options.Create(o), new FakeTimeProvider(now ?? InitDataSigner.Now));
    }

    [Fact]
    public void Validate_ShouldSucceed_WhenSignedFreshAndUserIsValid()
    {
        var result = Create().Validate(InitDataSigner.Valid(extra: ("start_param", "link-abc")));

        Assert.Equal(TelegramInitDataOutcome.Valid, result.Outcome);
        Assert.True(result.Succeeded);
        Assert.Equal(42, result.User!.Id);
        Assert.Equal("ann", result.User.Username);
        Assert.Equal("link-abc", result.StartParam);
        Assert.Equal(InitDataSigner.Now, result.AuthDate);
    }

    [Fact]
    public void Validate_ShouldReturnTheDecodedLowercaseHash_WhenTheRawHashIsPercentEncoded()
    {
        var data = InitDataSigner.Valid();
        var hash = data[(data.IndexOf("hash=", StringComparison.Ordinal) + 5)..];
        var firstDigit = hash.IndexOfAny("0123456789".ToCharArray());
        var encoded = data.Replace(hash, hash[..firstDigit] + "%" + ((int)hash[firstDigit]).ToString("X2") + hash[(firstDigit + 1)..], StringComparison.Ordinal);

        var plain = Create().Validate(data);
        var viaEscape = Create().Validate(encoded);

        Assert.Equal(TelegramInitDataOutcome.Valid, viaEscape.Outcome);
        Assert.Equal(hash, plain.Hash);
        Assert.Equal(plain.Hash, viaEscape.Hash);
    }

    [Fact]
    public void Validate_ShouldReturnNoHash_WhenRefused() =>
        Assert.Null(Create().Validate("auth_date=1&hash=" + new string('0', 64)).Hash);

    [Fact]
    public void Validate_ShouldAccept_WhenSelfSignedStringCarriesASignatureField()
    {
        // Self-signed by InitDataSigner: shows `signature` is signed, not Telegram's wire format (see the reference vector below).
        var data = InitDataSigner.Valid(extra: ("signature", "abc_DEF-123"));
        Assert.Equal(TelegramInitDataOutcome.Valid, Create().Validate(data).Outcome);
    }

    [Theory]
    [InlineData(false, InitDataSigner.Token)]
    [InlineData(true, "")]
    public void Validate_ShouldReturnDisabled_WhenNotEnabledOrNoToken(bool enabled, string token)
    {
        var validator = Create(o => { o.Enabled = enabled; o.BotToken = token; });
        Assert.Equal(TelegramInitDataOutcome.Disabled, validator.Validate(InitDataSigner.Valid()).Outcome);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("a=1&&b=2")]
    [InlineData("=1")]
    [InlineData("auth_date=%ZZ")]
    [InlineData("auth_date=%4")]
    [InlineData("a=%FF")]
    public void Validate_ShouldReturnMalformed_WhenInputIsNotAQueryString(string? input) =>
        Assert.Equal(TelegramInitDataOutcome.Malformed, Create().Validate(input).Outcome);

    [Fact]
    public void Validate_ShouldReturnMalformed_WhenInputIsLongerThanTheCap() =>
        Assert.Equal(TelegramInitDataOutcome.Malformed,
            Create().Validate("a=" + new string('x', TelegramInitDataValidator.MaxInputLength)).Outcome);

    [Fact]
    public void Validate_ShouldReturnDuplicateKey_WhenAFieldRepeats() =>
        Assert.Equal(TelegramInitDataOutcome.DuplicateKey, Create().Validate(InitDataSigner.Valid() + "&query_id=other").Outcome);

    [Fact]
    public void Validate_ShouldReturnMissingField_WhenUserIsAbsent() =>
        Assert.Equal(TelegramInitDataOutcome.MissingField, Create().Validate(InitDataSigner.Valid(user: "<omit>")).Outcome);

    [Fact]
    public void Validate_ShouldReturnMissingField_WhenHashIsAbsent() =>
        Assert.Equal(TelegramInitDataOutcome.MissingField, Create().Validate("auth_date=1&user=%7B%7D").Outcome);

    [Theory]
    [InlineData("abc")]
    [InlineData("zz" + "00000000000000000000000000000000000000000000000000000000000000")]
    public void Validate_ShouldReturnMalformed_WhenHashIsNotSixtyFourHexDigits(string hash) =>
        Assert.Equal(TelegramInitDataOutcome.Malformed,
            Create().Validate($"auth_date=1&user=%7B%7D&hash={hash}").Outcome);

    [Fact]
    public void Validate_ShouldReturnSignatureMismatch_WhenSignedWithAnotherToken()
    {
        var data = InitDataSigner.Sign([new("auth_date", InitDataSigner.Now.ToUnixTimeSeconds().ToString()), new("user", InitDataSigner.UserJson)], "999:other");
        Assert.Equal(TelegramInitDataOutcome.SignatureMismatch, Create().Validate(data).Outcome);
    }

    [Fact]
    public void Validate_ShouldReturnSignatureMismatch_WhenAFieldIsChangedAfterSigning()
    {
        var data = InitDataSigner.Valid().Replace("query_id=AAH-test", "query_id=AAH-evil");
        Assert.Equal(TelegramInitDataOutcome.SignatureMismatch, Create().Validate(data).Outcome);
    }

    [Fact]
    public void Validate_ShouldReturnMalformed_WhenAValueCarriesARawLineBreak()
    {
        // Folding a signed field into the previous value keeps the data-check-string identical.
        var folded = "auth_date=" + InitDataSigner.Now.ToUnixTimeSeconds() + "&user=" + Uri.EscapeDataString(InitDataSigner.UserJson);
        var signed = InitDataSigner.Valid(extra: ("start_param", "y"));
        var hash = signed[(signed.IndexOf("hash=", StringComparison.Ordinal))..];
        var attack = $"query_id=AAH-test%0Astart_param=y&{folded}&{hash}";

        Assert.Equal(TelegramInitDataOutcome.Malformed, Create().Validate(attack).Outcome);
    }

    [Fact]
    public void Validate_ShouldReturnExpired_AndHandBackNothing_WhenOlderThanMaxAge()
    {
        var stale = InitDataSigner.Now.AddMinutes(-6).ToUnixTimeSeconds().ToString();
        var result = Create().Validate(InitDataSigner.Valid(authDate: stale));

        Assert.Equal(TelegramInitDataOutcome.Expired, result.Outcome);
        Assert.Null(result.User);
        Assert.Null(result.StartParam);
        Assert.Null(result.AuthDate);
    }

    [Fact]
    public void Validate_ShouldAcceptExactlyMaxAge_AndRespectAConfiguredAge()
    {
        var old = InitDataSigner.Now.AddMinutes(-30).ToUnixTimeSeconds().ToString();
        var data = InitDataSigner.Valid(authDate: old);
        Assert.Equal(TelegramInitDataOutcome.Expired, Create().Validate(data).Outcome);
        Assert.Equal(TelegramInitDataOutcome.Valid, Create(o => o.InitDataMaxAge = TimeSpan.FromMinutes(30)).Validate(data).Outcome);
    }

    [Fact]
    public void Validate_ShouldReturnFutureDated_WhenMoreThanAMinuteAhead() =>
        Assert.Equal(TelegramInitDataOutcome.FutureDated,
            Create().Validate(InitDataSigner.Valid(authDate: InitDataSigner.Now.AddSeconds(61).ToUnixTimeSeconds().ToString())).Outcome);

    [Fact]
    public void Validate_ShouldAccept_WhenClockSkewIsUnderAMinute() =>
        Assert.Equal(TelegramInitDataOutcome.Valid,
            Create().Validate(InitDataSigner.Valid(authDate: InitDataSigner.Now.AddSeconds(30).ToUnixTimeSeconds().ToString())).Outcome);

    [Theory]
    [InlineData("99999999999999999999")]   // overflows long
    [InlineData("9223372036854775807")]    // long.MaxValue: beyond DateTimeOffset
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("")]
    public void Validate_ShouldReturnMalformed_WhenSignedAuthDateIsNotAUsableNumber(string authDate) =>
        Assert.Equal(TelegramInitDataOutcome.Malformed, Create().Validate(InitDataSigner.Valid(authDate: authDate)).Outcome);

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"id\":\"42\"}")]
    [InlineData("{\"id\":0}")]
    [InlineData("{\"id\":-3}")]
    [InlineData("{\"id\":1.5}")]
    [InlineData("{\"id\":99999999999999999999}")]
    public void Validate_ShouldReturnInvalidUser_WhenSignedUserIsNotAnObjectWithAPositiveId(string user) =>
        Assert.Equal(TelegramInitDataOutcome.InvalidUser, Create().Validate(InitDataSigner.Valid(user: user)).Outcome);

    [Fact]
    public void Validate_ShouldReturnMalformed_WhenStartParamIsOversize() =>
        Assert.Equal(TelegramInitDataOutcome.Malformed,
            Create().Validate(InitDataSigner.Valid(extra: ("start_param", new string('a', TelegramInitDataValidator.MaxStartParamLength + 1)))).Outcome);

    [Fact]
    public void Validate_ShouldDecodePlusAndMultiByteText()
    {
        // Build the wire form by hand: a real '+' is a space, %XX is UTF-8, EscapeDataString would write %20.
        var fields = new List<KeyValuePair<string, string>>
        {
            new("auth_date", InitDataSigner.Now.ToUnixTimeSeconds().ToString()),
            new("user", "{\"id\":7,\"first_name\":\"สมชาย ใจดี\"}"),
        };
        var signed = InitDataSigner.Sign(fields);
        var wire = signed.Replace("%20", "+");
        Assert.Contains("+", wire);

        var result = Create().Validate(wire);

        Assert.Equal(TelegramInitDataOutcome.Valid, result.Outcome);
        Assert.Equal("สมชาย ใจดี", result.User!.FirstName);
    }

    /// <summary>A vector computed outside this code base (synthetic token): unsorted wire order, Thai names, <c>signature</c> in the signed string.</summary>
    [Fact]
    public void Validate_ShouldAcceptTheReferenceVector()
    {
        const string initData =
            "query_id=AAHdF6IQAAAAAN0XohDhrOrc&user=%7B%22id%22%3A424242%2C%22first_name%22%3A%22%E0%B8%AA%E0%B8%A1%E0%B8%8A%E0%B8%B2%E0%B8%A2%22%2C%22last_name%22%3A%22%E0%B9%83%E0%B8%88%E0%B8%94%E0%B8%B5%22%2C%22language_code%22%3A%22th%22%7D&auth_date=1790000000&signature=sigvalue_abc-DEF&hash=9604fce143a68914f924bde790a4463f2a1a3daa55219f82d55b7c101a45d18e";
        var validator = Create(o => o.BotToken = "123456:REFERENCE-TOKEN", DateTimeOffset.FromUnixTimeSeconds(1790000010));

        var result = validator.Validate(initData);

        Assert.Equal(TelegramInitDataOutcome.Valid, result.Outcome);
        Assert.Equal(424242, result.User!.Id);
        Assert.Equal("\u0e2a\u0e21\u0e0a\u0e32\u0e22", result.User.FirstName);
        Assert.Equal("\u0e43\u0e08\u0e14\u0e35", result.User.LastName);
    }

    [Theory]
    [InlineData("{\"id\":42,\"first_name\":\"\\ud800\"}")]
    [InlineData("{\"id\":42,\"username\":\"\\udc00x\"}")]
    [InlineData("{\"id\":42,\"last_name\":\"a\\ud800\"}")]
    [InlineData("{\"id\":42,\"\\ud800\":\"x\"}")]
    [InlineData("{\"\\ud800\":1,\"id\":42}")]
    public void Validate_ShouldReturnInvalidUser_WhenSignedUserCarriesALoneSurrogateEscape(string user) =>
        Assert.Equal(TelegramInitDataOutcome.InvalidUser, Create().Validate(InitDataSigner.Valid(user: user)).Outcome);

    [Fact]
    public void Validate_ShouldReturnMalformed_WhenHashIsNotLowercase()
    {
        // An upper-case copy of a valid hash would otherwise pass and defeat a replay store keyed on the raw hash text.
        var data = InitDataSigner.Valid();
        var at = data.IndexOf("hash=", StringComparison.Ordinal) + 5;
        var upper = data[..at] + data[at..].ToUpperInvariant();

        Assert.Equal(TelegramInitDataOutcome.Malformed, Create().Validate(upper).Outcome);
        Assert.Equal(TelegramInitDataOutcome.Valid, Create().Validate(data).Outcome);
    }

    [Fact]
    public void Validate_ShouldReturnMalformed_WhenAFieldNameContainsAnEqualsSign()
    {
        // name "a=b" / value "c" signs the same line as name "a" / value "b=c".
        var data = InitDataSigner.Valid(extra: ("a=b", "c"));
        Assert.Equal(TelegramInitDataOutcome.Malformed, Create().Validate(data).Outcome);
    }

    [Fact]
    public void ToString_ShouldPrintTheOutcomeOnly()
    {
        var result = Create().Validate(InitDataSigner.Valid(extra: ("start_param", "secret-link-token")));
        Assert.Equal("TelegramInitDataResult(Valid)", result.ToString());
        Assert.DoesNotContain("secret-link-token", result.ToString());
        Assert.DoesNotContain("ann", result.User!.ToString());
    }

    [Fact]
    public void Validate_ShouldNeverThrow_WhenInputIsRandom()
    {
        var validator = Create();
        var random = new Random(12345);
        for (var i = 0; i < 2000; i++)
        {
            var chars = new char[random.Next(0, 200)];
            for (var c = 0; c < chars.Length; c++)
            {
                chars[c] = Alphabet[random.Next(0, Alphabet.Length)];
            }

            var result = validator.Validate(new string(chars));
            Assert.False(result.Succeeded);
        }
    }
}

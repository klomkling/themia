using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Themia.Telegram.DependencyInjection;
using Xunit;

namespace Themia.Telegram.Tests;

public sealed class TelegramRegistrationTests
{
    private const string Secret = "abcdEFGH0123_-xyz";

    private static ServiceProvider Build(Action<TelegramOptions> configure, bool webhook = false)
    {
        var services = new ServiceCollection().AddThemiaTelegram(configure);
        if (webhook)
        {
            services.AddThemiaTelegramWebhook();
        }

        return services.BuildServiceProvider();
    }

    private static void Validates(Action<TelegramOptions> configure, bool webhook = false)
    {
        using var sp = Build(configure, webhook);
        _ = sp.GetRequiredService<IOptions<TelegramOptions>>().Value;
    }

    [Fact]
    public void Defaults_ShouldBeDisabledAndValid() => Validates(_ => { });

    [Fact]
    public void Options_ShouldResolveTheValidator() =>
        Assert.NotNull(Build(o => { o.Enabled = true; o.BotToken = InitDataSigner.Token; }).GetRequiredService<ITelegramInitDataValidator>());

    [Theory]
    [InlineData("")]
    [InlineData("nocolon")]
    [InlineData("123:abc\n")]
    [InlineData("123:abc ")]
    [InlineData("123:")]
    [InlineData("๑๒๓:abc")]
    public void Options_ShouldRefuseAnUnusableTokenWhenEnabled(string token) =>
        Assert.Throws<OptionsValidationException>(() => Validates(o => { o.Enabled = true; o.BotToken = token; }));

    [Fact]
    public void Options_ShouldIgnoreTheTokenWhenDisabled() => Validates(o => o.BotToken = "nonsense");

    [Theory]
    [InlineData("short")]
    [InlineData("abcdEFGH0123_-xyz\n")]
    [InlineData("abcdEFGH0123_-xy z")]
    [InlineData("๑๒๓๔๕๖๗๘๙๐๑๒๓๔๕๖๗๘")]
    public void Options_ShouldRefuseAMalformedWebhookSecretWhenSet(string secret) =>
        Assert.Throws<OptionsValidationException>(() => Validates(o => o.WebhookSecret = secret));

    [Fact]
    public void Options_ShouldRefuseWithTheOptionsMessage_WhenBotTokenIsNull() =>
        Assert.Throws<OptionsValidationException>(() => Validates(o => { o.Enabled = true; o.BotToken = null!; }));

    [Fact]
    public void Options_ShouldTreatANullWebhookSecretAsUnset() =>
        Validates(o => { o.Enabled = true; o.BotToken = InitDataSigner.Token; o.WebhookSecret = null!; });

    [Fact]
    public void Webhook_ShouldRefuseWithTheOptionsMessage_WhenSecretIsNullAndEnabled() =>
        Assert.Throws<OptionsValidationException>(() =>
            Validates(o => { o.Enabled = true; o.BotToken = InitDataSigner.Token; o.WebhookSecret = null!; }, webhook: true));

    [Fact]
    public void Options_ShouldAcceptASendOnlyHostWithNoSecret() =>
        Validates(o => { o.Enabled = true; o.BotToken = InitDataSigner.Token; });

    [Fact]
    public void Webhook_ShouldRefuseAnEnabledHostWithNoSecret() =>
        Assert.Throws<OptionsValidationException>(() =>
            Validates(o => { o.Enabled = true; o.BotToken = InitDataSigner.Token; }, webhook: true));

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    [InlineData(-1)]
    public void Options_ShouldRefuseAnInitDataMaxAgeOutsideTheCap(int minutes) =>
        Assert.Throws<OptionsValidationException>(() => Validates(o => o.InitDataMaxAge = TimeSpan.FromMinutes(minutes)));

    [Fact]
    public void Options_ShouldRefuseThreeHundredDays_TheSecondsKeyMisbinding() =>
        Assert.Throws<OptionsValidationException>(() => Validates(o => o.InitDataMaxAge = TimeSpan.FromDays(300)));

    [Fact]
    public void Verifier_ShouldAcceptOnlyTheConfiguredSecret()
    {
        using var sp = Build(o => { o.Enabled = true; o.BotToken = InitDataSigner.Token; o.WebhookSecret = Secret; }, webhook: true);
        var verifier = sp.GetRequiredService<ITelegramWebhookVerifier>();

        Assert.True(verifier.IsValid(Secret));
        Assert.False(verifier.IsValid(Secret + "x"));
        Assert.False(verifier.IsValid(Secret[..^1]));
        Assert.False(verifier.IsValid(string.Empty));
        Assert.False(verifier.IsValid(null));
    }

    [Fact]
    public void Verifier_ShouldFailClosed_WhenDisabledOrNoSecret()
    {
        using var disabled = Build(o => o.WebhookSecret = Secret, webhook: true);
        Assert.False(disabled.GetRequiredService<ITelegramWebhookVerifier>().IsValid(Secret));

        using var noSecret = Build(o => { o.Enabled = true; o.BotToken = InitDataSigner.Token; }, webhook: false);
        var verifier = new TelegramWebhookVerifier(noSecret.GetRequiredService<IOptions<TelegramOptions>>());
        Assert.False(verifier.IsValid(string.Empty));
        Assert.False(verifier.IsValid("anything"));
    }
}

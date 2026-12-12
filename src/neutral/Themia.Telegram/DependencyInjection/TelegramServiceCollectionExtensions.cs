using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Themia.Telegram.DependencyInjection;

/// <summary>Registers the Telegram building blocks.</summary>
public static partial class TelegramServiceCollectionExtensions
{
    // \A and \z, not ^ and $: $ also matches before a trailing newline, and \d matches non-ASCII digits.
    [GeneratedRegex(@"\A[0-9]+:[A-Za-z0-9_-]+\z")]
    private static partial Regex BotTokenPattern();

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{16,256}\z")]
    private static partial Regex WebhookSecretPattern();

    /// <summary>
    /// Registers <see cref="TelegramOptions"/> (validated at host start) and <see cref="ITelegramInitDataValidator"/>.
    /// A host that receives webhooks also calls <see cref="AddThemiaTelegramWebhook"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the options. Read the token from the environment or a secret store.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddThemiaTelegram(this IServiceCollection services, Action<TelegramOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<TelegramOptions>()
            .Configure(configure)
            .Validate(o => !o.Enabled || IsUsableBotToken(o.BotToken),
                "TelegramOptions.BotToken must look like 123456:ABC-def (digits, a colon, then letters, digits, _ or -, with no spaces or line breaks) when Enabled is true.")
            .Validate(o => string.IsNullOrEmpty(o.WebhookSecret) || WebhookSecretPattern().IsMatch(o.WebhookSecret),
                "TelegramOptions.WebhookSecret must be 16 to 256 characters of A-Z, a-z, 0-9, _ or -, with no spaces or line breaks, when it is set.")
            .Validate(o => o.InitDataMaxAge > TimeSpan.Zero && o.InitDataMaxAge <= TelegramOptions.InitDataMaxAgeLimit,
                "TelegramOptions.InitDataMaxAge must be positive and at most 1 hour.")
            .Validate(o => o.Timeout > TimeSpan.Zero && o.Timeout <= TelegramOptions.TimeoutLimit,
                "TelegramOptions.Timeout must be positive and at most 5 minutes.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ITelegramInitDataValidator>(sp => new TelegramInitDataValidator(
            sp.GetRequiredService<IOptions<TelegramOptions>>(),
            sp.GetRequiredService<TimeProvider>()));
        return services;
    }

    /// <summary>
    /// Registers <see cref="ITelegramWebhookVerifier"/> and requires <see cref="TelegramOptions.WebhookSecret"/> to be set when
    /// Telegram is enabled, so a host that receives webhooks cannot start without one. Call after <see cref="AddThemiaTelegram"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddThemiaTelegramWebhook(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<TelegramOptions>()
            .Validate(o => !o.Enabled || !string.IsNullOrEmpty(o.WebhookSecret),
                "TelegramOptions.WebhookSecret must be set when Enabled is true and the host receives Telegram webhooks.")
            .ValidateOnStart();

        services.TryAddSingleton<ITelegramWebhookVerifier>(sp => new TelegramWebhookVerifier(
            sp.GetRequiredService<IOptions<TelegramOptions>>()));
        return services;
    }

    /// <summary>
    /// Registers <see cref="ITelegramBotClient"/> and its <see cref="HttpClient"/>. Call after <see cref="AddThemiaTelegram"/>.
    /// The bot token is in the request URL, so the client removes the built-in HTTP loggers and keeps HTTP diagnostics (the
    /// <c>System.Net.Http</c> activity that OpenTelemetry's HttpClient instrumentation exports) off its handler.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddThemiaTelegramClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient(TelegramBotClient.HttpClientName)
            // TelegramOptions.Timeout (linked CancelAfter in the client) is the only limit; the 100 s HttpClient default would cut a longer one.
            .ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ActivityHeadersPropagator = null,
                UseCookies = false,
                AllowAutoRedirect = false,
            })
            .RemoveAllLoggers();

        services.TryAddSingleton<ITelegramBotClient>(sp => new TelegramBotClient(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<IOptions<TelegramOptions>>()));
        return services;
    }

    private static bool IsUsableBotToken(string? token) => token is not null && BotTokenPattern().IsMatch(token);
}

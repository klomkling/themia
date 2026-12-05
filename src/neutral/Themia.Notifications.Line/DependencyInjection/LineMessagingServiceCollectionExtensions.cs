using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Themia.Notifications.Line.DependencyInjection;

/// <summary>DI entry point for the LINE Messaging API client.</summary>
public static class LineMessagingServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ILineMessagingClient"/> and its options, validated when the host starts. The client's
    /// HttpClient has no built-in logging, no HTTP tracing, no cookies and no redirects, because the profile URL
    /// carries the user id and every request carries the token. Handlers the host adds to all clients, and
    /// <c>System.Net</c> event listeners, are outside this package.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the options.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="configure"/> is null.</exception>
    public static IServiceCollection AddThemiaLineMessaging(
        this IServiceCollection services, Action<LineMessagingOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<LineMessagingOptions>()
            .Configure(configure)
            .Validate(o => !o.Enabled || o.HasUsableToken(),
                "LineMessagingOptions.ChannelAccessToken must be set, with no spaces or line breaks, when Enabled is true.")
            .Validate(o => o.MaxRetries is >= 0 and <= LineMessagingOptions.MaxRetriesLimit,
                "LineMessagingOptions.MaxRetries must be between 0 and 5.")
            .Validate(o => o.Timeout > TimeSpan.Zero && o.Timeout <= LineMessagingOptions.TimeoutLimit,
                "LineMessagingOptions.Timeout must be positive and at most 5 minutes.")
            .ValidateOnStart();

        // One handler factory for all three settings: a second one would replace the first.
        services.AddHttpClient(LineMessagingClient.HttpClientName)
            .ConfigureHttpClient((sp, client) => client.Timeout = sp.GetRequiredService<IOptions<LineMessagingOptions>>().Value.Timeout)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ActivityHeadersPropagator = null,
                UseCookies = false,
                AllowAutoRedirect = false,
            })
            .RemoveAllLoggers();

        services.TryAddSingleton<ILineMessagingClient>(sp => new LineMessagingClient(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<IOptions<LineMessagingOptions>>(),
            Task.Delay));
        return services;
    }
}

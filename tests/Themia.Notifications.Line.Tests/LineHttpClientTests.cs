using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Themia.Notifications.Line.DependencyInjection;
using Xunit;

namespace Themia.Notifications.Line.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HttpTelemetryCollection
{
    public const string Name = "HttpTelemetryListeners";
}

// The listeners below are process-wide: nothing else may issue HTTP calls while they count.
[Collection(HttpTelemetryCollection.Name)]
public class LineHttpClientTests
{
    private const string HttpDiagnosticListenerName = "HttpHandlerDiagnosticListener";
    private const string HttpActivitySourceName = "System.Net.Http";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private static ServiceProvider Provider(Action<IServiceCollection>? more = null, Action<LineMessagingOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddThemiaLineMessaging(o =>
        {
            o.Enabled = true;
            o.ChannelAccessToken = Harness.Token;
            configure?.Invoke(o);
        });
        more?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private static HttpMessageHandler Handler(ServiceProvider provider) =>
        provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(LineMessagingClient.HttpClientName);

    [Fact]
    public void PrimaryHandler_HasNoTracingCookiesOrRedirects()
    {
        using var provider = Provider();
        var handler = Handler(provider);
        while (handler is DelegatingHandler { InnerHandler: { } inner })
            handler = inner;

        var primary = Assert.IsType<SocketsHttpHandler>(handler);
        Assert.Null(primary.ActivityHeadersPropagator);
        Assert.False(primary.UseCookies);
        Assert.False(primary.AllowAutoRedirect);
    }

    [Fact]
    public async Task Client_EmitsNoHttpTelemetryCarryingTheRequestUrl()
    {
        var port = FreeLoopbackPort();
        using var server = new HttpListener();
        server.Prefixes.Add($"http://127.0.0.1:{port}/");
        server.Start();
        var serving = Task.Run(async () =>
        {
            var context = await server.GetContextAsync().WaitAsync(RequestTimeout);
            context.Response.StatusCode = 200;
            context.Response.Close();
        });

        var recorded = 0;
        using var activities = new ActivityListener
        {
            ShouldListenTo = source => source.Name == HttpActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = _ => Interlocked.Increment(ref recorded),
        };
        ActivitySource.AddActivityListener(activities);
        using var diagnostics = DiagnosticListener.AllListeners.Subscribe(new CountingObserver(() => Interlocked.Increment(ref recorded)));

        using var provider = Provider();
        using var invoker = new HttpClient(Handler(provider));
        using var timeout = new CancellationTokenSource(RequestTimeout);
        using var response = await invoker.GetAsync($"http://127.0.0.1:{port}/v2/bot/profile/{Harness.UserId}", timeout.Token);
        await serving;

        Assert.Equal(0, recorded);
    }

    [Fact]
    public async Task RegisteredClient_LogsNothing()
    {
        var logs = new CapturingLoggerProvider();
        var handler = StubHandler.Returning(HttpStatusCode.OK, HttpStatusCode.NotFound);
        using var provider = Provider(services =>
        {
            services.AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
            services.AddHttpClient(LineMessagingClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        });
        var client = provider.GetRequiredService<ILineMessagingClient>();

        await client.PushAsync(Harness.UserId, "secret text", new Uri("https://example.test/private"), Guid.NewGuid());
        await client.GetReachabilityAsync(Harness.UserId);

        Assert.Equal(2, handler.Requests.Count);
        foreach (var secret in new[] { Harness.UserId, Harness.Token, "secret text", "example.test" })
            Assert.DoesNotContain(logs.Messages, m => m.Contains(secret, StringComparison.Ordinal));
    }

    [Fact]
    public void RegisteredClient_UsesTheConfiguredTimeout()
    {
        using var provider = Provider(configure: o => o.Timeout = TimeSpan.FromSeconds(7));

        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(LineMessagingClient.HttpClientName);

        Assert.Equal(TimeSpan.FromSeconds(7), client.Timeout);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("token\n")]
    [InlineData("tok en")]
    [InlineData("โทเคน")]
    public async Task StartupValidation_RefusesAnUnusableToken_WhenEnabled(string token)
    {
        using var provider = Provider(configure: o => o.ChannelAccessToken = token);

        await Assert.ThrowsAsync<OptionsValidationException>(() => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync());
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(6, 10)]
    [InlineData(2, 0)]
    [InlineData(2, 301)]
    public async Task StartupValidation_RefusesOutOfRangeRetriesOrTimeout(int retries, int timeoutSeconds)
    {
        using var provider = Provider(configure: o =>
        {
            o.MaxRetries = retries;
            o.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        });

        await Assert.ThrowsAsync<OptionsValidationException>(() => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync());
    }

    [Fact]
    public async Task StartupValidation_Passes_WhenDisabledWithoutAToken()
    {
        using var provider = Provider(configure: o =>
        {
            o.Enabled = false;
            o.ChannelAccessToken = "";
        });

        await provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync();
    }

    private static int FreeLoopbackPort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private sealed class CountingObserver(Action onEvent) : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
    {
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == HttpDiagnosticListenerName)
                listener.Subscribe(this);
        }

        public void OnNext(KeyValuePair<string, object?> value) => onEvent();

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }
    }
}

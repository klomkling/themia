using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Themia.Notifications.Line.Tests;

internal sealed record SentRequest(HttpMethod Method, string Url, string? Authorization, string? RetryKey, string? Body);

internal sealed class StubHandler(Func<int, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public List<SentRequest> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new SentRequest(
            request.Method,
            request.RequestUri!.AbsoluteUri,
            request.Headers.Authorization?.ToString(),
            request.Headers.TryGetValues("X-Line-Retry-Key", out var keys) ? keys.Single() : null,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
        return await respond(Requests.Count, cancellationToken);
    }

    public static StubHandler Returning(params HttpStatusCode[] statuses) => new((attempt, _) =>
        Task.FromResult(new HttpResponseMessage(statuses[Math.Min(attempt, statuses.Length) - 1])));
}

internal sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
{
    public List<string> Messages { get; } = [];

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        Messages.Add(state.ToString()!);
        return null;
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Messages.Add(formatter(state, exception) + exception);

    public void Dispose()
    {
    }
}

internal static class Harness
{
    public const string UserId = "U0123456789abcdef0123456789abcdef";
    public const string Token = "test-channel-token";

    public static LineMessagingClient Client(
        StubHandler handler, Action<LineMessagingOptions>? configure = null, List<TimeSpan>? delays = null)
    {
        var options = new LineMessagingOptions { Enabled = true, ChannelAccessToken = Token };
        configure?.Invoke(options);
        return new LineMessagingClient(new Factory(handler, options.Timeout), Options.Create(options), (wait, _) =>
        {
            delays?.Add(wait);
            return Task.CompletedTask;
        });
    }

    private sealed class Factory(HttpMessageHandler handler, TimeSpan timeout) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { Timeout = timeout };
    }
}

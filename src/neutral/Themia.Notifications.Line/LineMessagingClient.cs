using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Themia.Notifications.Line;

// Writes no logs: the user id, text, link and token must not reach any log.
internal sealed partial class LineMessagingClient(
    IHttpClientFactory httpClientFactory,
    IOptions<LineMessagingOptions> options,
    Func<TimeSpan, CancellationToken, Task> delay) : ILineMessagingClient
{
    internal const string HttpClientName = "Themia.Notifications.Line";
    private const string BaseAddress = "https://api.line.me/v2/bot/";
    private const string RetryKeyHeader = "X-Line-Retry-Key";
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromMilliseconds(500);

    public async Task<LinePushStatus> PushAsync(
        string userId, string text, Uri? link, Guid retryKey, CancellationToken cancellationToken = default)
    {
        ThrowIfInvalidUserId(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (link is not null && !(link.IsAbsoluteUri && (link.Scheme == Uri.UriSchemeHttps || link.Scheme == Uri.UriSchemeHttp)))
            throw new ArgumentException("The link must be an absolute http or https URI.", nameof(link));
        if (retryKey == Guid.Empty)
            throw new ArgumentException("The retry key must not be empty.", nameof(retryKey));
        if (!options.Value.Enabled)
            return LinePushStatus.Disabled;

        var body = new PushBody(userId, [new TextMessage("text", link is null ? text : $"{text}\n{link.AbsoluteUri}")]);
        var status = await SendAsync(
            () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, BaseAddress + "message/push")
                {
                    Content = JsonContent.Create(body),
                };
                request.Headers.Add(RetryKeyHeader, retryKey.ToString("D"));
                return request;
            },
            cancellationToken).ConfigureAwait(false);

        return status switch
        {
            _ when IsTransient(status) => LinePushStatus.TransientFailure,
            >= 200 and < 300 or (int)HttpStatusCode.Conflict => LinePushStatus.Accepted,
            (int)HttpStatusCode.TooManyRequests => LinePushStatus.RateLimited,
            _ => LinePushStatus.Rejected,
        };
    }

    public async Task<LineReachability> GetReachabilityAsync(string userId, CancellationToken cancellationToken = default)
    {
        ThrowIfInvalidUserId(userId);
        if (!options.Value.Enabled)
            return LineReachability.Disabled;

        var status = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, BaseAddress + "profile/" + userId),
            cancellationToken).ConfigureAwait(false);

        return status switch
        {
            _ when IsTransient(status) => LineReachability.TransientFailure,
            (int)HttpStatusCode.OK => LineReachability.Reachable,
            (int)HttpStatusCode.NotFound => LineReachability.Unreachable,
            (int)HttpStatusCode.TooManyRequests => LineReachability.RateLimited,
            _ => LineReachability.Rejected,
        };
    }

    // Returns the final HTTP status, or null when no response arrived. A request message can be sent only once,
    // so every attempt builds a new one.
    private async Task<int?> SendAsync(Func<HttpRequestMessage> createRequest, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var status = await SendOnceAsync(createRequest, cancellationToken).ConfigureAwait(false);
            if (status is (int)HttpStatusCode.Unauthorized or (int)HttpStatusCode.Forbidden)
                throw new LineAuthorizationException(status.Value);
            if (!IsTransient(status) || attempt >= options.Value.MaxRetries)
                return status;

            var backoff = FirstRetryDelay * Math.Pow(2, attempt);
            await delay(backoff * (1 + Random.Shared.NextDouble() / 2), cancellationToken).ConfigureAwait(false);
        }
    }

    // 501 and 505 are server errors that the same request will meet again.
    private static bool IsTransient(int? status) =>
        status is null
            or (>= 500 and not ((int)HttpStatusCode.NotImplemented or (int)HttpStatusCode.HttpVersionNotSupported));

    private async Task<int?> SendOnceAsync(Func<HttpRequestMessage> createRequest, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(HttpClientName);
        using var request = createRequest();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ChannelAccessToken);
        try
        {
            // The response body is never read: it can echo request data.
            using var response = await client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            return (int)response.StatusCode;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null; // the per-attempt timeout
        }
    }

    // \z, not $: $ also matches before a trailing line break.
    [GeneratedRegex(@"\AU[0-9a-f]{32}\z")]
    private static partial Regex UserIdPattern();

    private static void ThrowIfInvalidUserId(string userId)
    {
        ArgumentNullException.ThrowIfNull(userId);
        if (!UserIdPattern().IsMatch(userId))
            throw new ArgumentException("Not a LINE user id: expected U followed by 32 lowercase hex characters.", nameof(userId));
    }

    private sealed record PushBody(
        [property: System.Text.Json.Serialization.JsonPropertyName("to")] string To,
        [property: System.Text.Json.Serialization.JsonPropertyName("messages")] TextMessage[] Messages);

    private sealed record TextMessage(
        [property: System.Text.Json.Serialization.JsonPropertyName("type")] string Type,
        [property: System.Text.Json.Serialization.JsonPropertyName("text")] string Text);
}

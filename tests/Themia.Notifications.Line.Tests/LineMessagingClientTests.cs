using System.Net;
using System.Text.Json;
using Xunit;
using static Themia.Notifications.Line.Tests.Harness;

namespace Themia.Notifications.Line.Tests;

public class LineMessagingClientTests
{
    private static readonly Guid RetryKey = Guid.Parse("123e4567-e89b-12d3-a456-426614174000");

    private static Task<LinePushStatus> Push(LineMessagingClient client, CancellationToken ct = default) =>
        client.PushAsync(UserId, "hello", new Uri("https://example.test/leads/1"), RetryKey, ct);

    [Fact]
    public async Task PushAsync_SendsTextAndLinkWithBearerTokenAndRetryKey()
    {
        var handler = StubHandler.Returning(HttpStatusCode.OK);

        await Push(Client(handler));

        var sent = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.Equal("https://api.line.me/v2/bot/message/push", sent.Url);
        Assert.Equal("Bearer " + Token, sent.Authorization);
        Assert.Equal("123e4567-e89b-12d3-a456-426614174000", sent.RetryKey);
        using var body = JsonDocument.Parse(sent.Body!);
        Assert.Equal(UserId, body.RootElement.GetProperty("to").GetString());
        var message = body.RootElement.GetProperty("messages")[0];
        Assert.Equal("text", message.GetProperty("type").GetString());
        Assert.Equal("hello\nhttps://example.test/leads/1", message.GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, LinePushStatus.Accepted)]
    [InlineData(HttpStatusCode.Conflict, LinePushStatus.Accepted)]
    [InlineData(HttpStatusCode.TooManyRequests, LinePushStatus.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, LinePushStatus.TransientFailure)]
    [InlineData(HttpStatusCode.BadRequest, LinePushStatus.Rejected)]
    [InlineData(HttpStatusCode.NotFound, LinePushStatus.Rejected)]
    [InlineData(HttpStatusCode.Found, LinePushStatus.Rejected)]
    [InlineData(HttpStatusCode.NotImplemented, LinePushStatus.Rejected)]
    [InlineData(HttpStatusCode.HttpVersionNotSupported, LinePushStatus.Rejected)]
    public async Task PushAsync_MapsStatusCode(HttpStatusCode status, LinePushStatus expected)
    {
        Assert.Equal(expected, await Push(Client(StubHandler.Returning(status))));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, LineReachability.Reachable)]
    [InlineData(HttpStatusCode.NotFound, LineReachability.Unreachable)]
    [InlineData(HttpStatusCode.TooManyRequests, LineReachability.RateLimited)]
    [InlineData(HttpStatusCode.BadGateway, LineReachability.TransientFailure)]
    [InlineData(HttpStatusCode.BadRequest, LineReachability.Rejected)]
    [InlineData(HttpStatusCode.Conflict, LineReachability.Rejected)]
    [InlineData(HttpStatusCode.NotImplemented, LineReachability.Rejected)]
    [InlineData(HttpStatusCode.HttpVersionNotSupported, LineReachability.Rejected)]
    public async Task GetReachabilityAsync_MapsStatusCode(HttpStatusCode status, LineReachability expected)
    {
        var handler = StubHandler.Returning(status);

        Assert.Equal(expected, await Client(handler).GetReachabilityAsync(UserId));
        Assert.Equal("https://api.line.me/v2/bot/profile/" + UserId, handler.Requests[0].Url);
        Assert.Equal("Bearer " + Token, handler.Requests[0].Authorization);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task BothCalls_ThrowWithoutRetry_WhenLineRefusesTheToken(HttpStatusCode status)
    {
        var handler = StubHandler.Returning(status);

        var push = await Assert.ThrowsAsync<LineAuthorizationException>(() => Push(Client(handler)));
        await Assert.ThrowsAsync<LineAuthorizationException>(() => Client(handler).GetReachabilityAsync(UserId));

        Assert.Equal((int)status, push.StatusCode);
        Assert.Equal(2, handler.Requests.Count);
        Assert.DoesNotContain(Token, push.ToString());
        Assert.DoesNotContain(UserId, push.ToString());
    }

    [Fact]
    public async Task PushAsync_RepeatsTheSameRequest_UpToMaxRetries()
    {
        var handler = StubHandler.Returning(HttpStatusCode.InternalServerError);
        var delays = new List<TimeSpan>();

        var status = await Push(Client(handler, delays: delays));

        Assert.Equal(LinePushStatus.TransientFailure, status);
        Assert.Equal(3, handler.Requests.Count);
        Assert.All(handler.Requests, r => Assert.Equal(handler.Requests[0], r));
        Assert.Equal(2, delays.Count);
        Assert.InRange(delays[0], TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(750));
        Assert.InRange(delays[1], TimeSpan.FromMilliseconds(1000), TimeSpan.FromMilliseconds(1500));
    }

    [Fact]
    public async Task PushAsync_IsAccepted_WhenARetryFindsTheFirstRequestAccepted()
    {
        var handler = StubHandler.Returning(HttpStatusCode.InternalServerError, HttpStatusCode.Conflict);

        Assert.Equal(LinePushStatus.Accepted, await Push(Client(handler)));
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task PushAsync_SendsOnce_WhenMaxRetriesIsZero()
    {
        var handler = StubHandler.Returning(HttpStatusCode.InternalServerError);

        await Push(Client(handler, o => o.MaxRetries = 0));

        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.NotImplemented)]
    [InlineData(HttpStatusCode.HttpVersionNotSupported)]
    public async Task PushAsync_DoesNotRetry_NonTransientStatus(HttpStatusCode status)
    {
        var handler = StubHandler.Returning(status);

        await Push(Client(handler));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task PushAsync_IsTransientAfterRetries_WhenTheNetworkFails()
    {
        var handler = new StubHandler((_, _) => throw new HttpRequestException("connection refused"));

        Assert.Equal(LinePushStatus.TransientFailure, await Push(Client(handler)));
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task PushAsync_IsTransient_WhenAnAttemptTimesOut()
    {
        var handler = new StubHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });

        var status = await Push(Client(handler, o =>
        {
            o.Timeout = TimeSpan.FromMilliseconds(50);
            o.MaxRetries = 1;
        }));

        Assert.Equal(LinePushStatus.TransientFailure, status);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task PushAsync_Throws_WhenTheCallerCancels()
    {
        using var cancellation = new CancellationTokenSource();
        var handler = new StubHandler(async (_, ct) =>
        {
            await cancellation.CancelAsync();
            ct.ThrowIfCancellationRequested();
            throw new InvalidOperationException("unreachable");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Push(Client(handler), cancellation.Token));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task BothCalls_SendNothing_WhenDisabled()
    {
        var handler = StubHandler.Returning(HttpStatusCode.OK);
        var client = Client(handler, o => o.Enabled = false);

        Assert.Equal(LinePushStatus.Disabled, await Push(client));
        Assert.Equal(LineReachability.Disabled, await client.GetReachabilityAsync(UserId));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("U0123456789abcdef0123456789abcdef\n")]
    [InlineData("U0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("C0123456789abcdef0123456789abcdef")]
    [InlineData("U0123456789abcdef0123456789abcde")]
    public async Task BothCalls_RefuseAnInvalidUserId_WithoutEchoingIt(string userId)
    {
        var handler = StubHandler.Returning(HttpStatusCode.OK);
        var client = Client(handler);

        var push = await Assert.ThrowsAsync<ArgumentException>(() => client.PushAsync(userId, "hello", null, RetryKey));
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetReachabilityAsync(userId));

        if (userId.Length > 2)
            Assert.DoesNotContain(userId, push.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task PushAsync_RefusesBlankTextEmptyKeyAndNonWebLinks()
    {
        var handler = StubHandler.Returning(HttpStatusCode.OK);
        var client = Client(handler);

        await Assert.ThrowsAsync<ArgumentException>(() => client.PushAsync(UserId, " ", null, RetryKey));
        await Assert.ThrowsAsync<ArgumentException>(() => client.PushAsync(UserId, "hello", null, Guid.Empty));
        await Assert.ThrowsAsync<ArgumentException>(() => client.PushAsync(UserId, "hello", new Uri("/leads/1", UriKind.Relative), RetryKey));
        await Assert.ThrowsAsync<ArgumentException>(() => client.PushAsync(UserId, "hello", new Uri("javascript:alert(1)"), RetryKey));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task PushAsync_SendsOnlyTheText_WhenThereIsNoLink()
    {
        var handler = StubHandler.Returning(HttpStatusCode.OK);

        await Client(handler).PushAsync(UserId, "hello", null, RetryKey);

        using var body = JsonDocument.Parse(handler.Requests[0].Body!);
        Assert.Equal("hello", body.RootElement.GetProperty("messages")[0].GetProperty("text").GetString());
    }
}

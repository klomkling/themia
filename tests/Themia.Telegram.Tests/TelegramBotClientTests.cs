using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Themia.Telegram.DependencyInjection;
using Xunit;

namespace Themia.Telegram.Tests;

public sealed class TelegramBotClientTests
{
    private const string Token = "123456:secret-token-value";

    private static (ITelegramBotClient Client, StubHandler Handler, ServiceProvider Provider) Build(
        StubHandler handler, Action<TelegramOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddThemiaTelegram(o =>
        {
            o.Enabled = true;
            o.BotToken = Token;
            configure?.Invoke(o);
        });
        services.AddThemiaTelegramClient();
        services.AddHttpClient(TelegramBotClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        var provider = services.BuildServiceProvider();
        return (provider.GetRequiredService<ITelegramBotClient>(), handler, provider);
    }

    private static TelegramMessage Message(string text = "hello") => new() { ChatId = 42, Text = text };

    private static async Task<TelegramSendResult> Send(StubHandler handler, TelegramMessage? message = null, Action<TelegramOptions>? configure = null)
    {
        var (client, _, provider) = Build(handler, configure);
        using (provider)
        {
            return await client.SendMessageAsync(message ?? Message());
        }
    }

    [Fact]
    public async Task Send_ShouldReturnSentWithMessageId_WhenTelegramAccepts()
    {
        var result = await Send(StubHandler.Json(200, """{"ok":true,"result":{"message_id":777}}"""));

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        Assert.True(result.Succeeded);
        Assert.Equal(777, result.MessageId);
    }

    [Fact]
    public async Task Send_ShouldPostToTheBotTokenUrlWithTheDocumentedBody()
    {
        var handler = StubHandler.Json(200, """{"ok":true,"result":{"message_id":1}}""");
        var message = new TelegramMessage
        {
            ChatId = -1001,
            Text = "<b>hi</b>",
            ParseMode = TelegramParseMode.Html,
            Buttons = [TelegramButton.Url("Open", "https://admin.example.test/x"), TelegramButton.WebApp("App", "https://app.example.test/m")],
        };

        await Send(handler, message);

        Assert.Equal("https://api.telegram.org/bot123456:secret-token-value/sendMessage", handler.Requests[0].Uri);
        using var body = JsonDocument.Parse(handler.Requests[0].Body);
        var root = body.RootElement;
        Assert.Equal(-1001, root.GetProperty("chat_id").GetInt64());
        Assert.Equal("<b>hi</b>", root.GetProperty("text").GetString());
        Assert.Equal("HTML", root.GetProperty("parse_mode").GetString());
        Assert.True(root.GetProperty("link_preview_options").GetProperty("is_disabled").GetBoolean());
        var row = root.GetProperty("reply_markup").GetProperty("inline_keyboard")[0];
        Assert.Equal("https://admin.example.test/x", row[0].GetProperty("url").GetString());
        Assert.Equal("https://app.example.test/m", row[1].GetProperty("web_app").GetProperty("url").GetString());
    }

    [Fact]
    public async Task Send_ShouldOmitParseModeAndKeyboard_WhenPlainWithoutButtons()
    {
        var handler = StubHandler.Json(200, """{"ok":true,"result":{"message_id":1}}""");

        await Send(handler);

        using var body = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.False(body.RootElement.TryGetProperty("parse_mode", out _));
        Assert.False(body.RootElement.TryGetProperty("reply_markup", out _));
    }

    [Fact]
    public async Task Send_ShouldReturnDisabledWithoutACall_WhenNotEnabled()
    {
        var handler = StubHandler.Json(200, "{}");

        var result = await Send(handler, configure: o => o.Enabled = false);

        Assert.Equal(TelegramSendOutcome.Disabled, result.Outcome);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Send_ShouldReturnDisabledWithoutACall_WhenTokenIsEmpty()
    {
        var handler = StubHandler.Json(200, "{}");
        var services = new ServiceCollection();
        services.AddThemiaTelegram(o => { o.Enabled = false; o.BotToken = string.Empty; });
        services.AddThemiaTelegramClient();
        services.AddHttpClient(TelegramBotClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ITelegramBotClient>().SendMessageAsync(Message());

        Assert.Equal(TelegramSendOutcome.Disabled, result.Outcome);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Send_ShouldReturnTerminalWithoutACall_WhenTextIsEmpty(string text)
    {
        var handler = StubHandler.Json(200, "{}");

        var result = await Send(handler, Message(text));

        Assert.Equal(TelegramSendOutcome.Terminal, result.Outcome);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Send_ShouldNotCapTheTextLocally_WhenItIsLongHtml()
    {
        var handler = StubHandler.Json(200, """{"ok":true,"result":{"message_id":1}}""");
        var text = "<b>" + new string('x', 5000) + "</b>";

        var result = await Send(handler, new TelegramMessage { ChatId = 1, Text = text, ParseMode = TelegramParseMode.Html });

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        using var body = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.Equal(text, body.RootElement.GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(401, """{"ok":false,"error_code":401,"description":"Unauthorized"}""", TelegramSendOutcome.Terminal)]
    [InlineData(404, """{"ok":false,"error_code":404,"description":"Not Found"}""", TelegramSendOutcome.Terminal)]
    [InlineData(403, """{"ok":false,"error_code":403,"description":"Forbidden: bot was blocked by the user"}""", TelegramSendOutcome.RecipientUnreachable)]
    [InlineData(400, """{"ok":false,"error_code":400,"description":"Bad Request: chat not found"}""", TelegramSendOutcome.RecipientUnreachable)]
    [InlineData(400, """{"ok":false,"error_code":400,"description":"chat not found"}""", TelegramSendOutcome.RecipientUnreachable)]
    [InlineData(400, """{"ok":false,"error_code":400,"description":"Bad Request: message is too long"}""", TelegramSendOutcome.Terminal)]
    [InlineData(400, """{"ok":false,"error_code":400,"description":"Bad Request: can't parse entities: Unsupported start tag"}""", TelegramSendOutcome.Terminal)]
    [InlineData(500, """{"ok":false,"error_code":500,"description":"Internal Server Error"}""", TelegramSendOutcome.Transient)]
    [InlineData(502, "<html>bad gateway</html>", TelegramSendOutcome.Transient)]
    public async Task Send_ShouldClassifyByStatusThenBody(int status, string body, TelegramSendOutcome expected)
    {
        var result = await Send(StubHandler.Json(status, body));

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(status, result.ErrorCode);
    }

    [Theory]
    [InlineData(401, TelegramSendOutcome.Terminal)]
    [InlineData(404, TelegramSendOutcome.Terminal)]
    [InlineData(400, TelegramSendOutcome.Terminal)]
    [InlineData(403, TelegramSendOutcome.RecipientUnreachable)]
    [InlineData(503, TelegramSendOutcome.Transient)]
    public async Task Send_ShouldKeepTheStatusOutcome_WhenTheBodyIsNotJson(int status, TelegramSendOutcome expected)
    {
        var result = await Send(StubHandler.Json(status, "<html>not json</html>"));

        Assert.Equal(expected, result.Outcome);
        Assert.Null(result.Description);
    }

    [Fact]
    public async Task Send_ShouldReturnSentWithoutMessageId_WhenTheSuccessBodyIsBroken()
    {
        var result = await Send(StubHandler.Json(200, "{\"ok\":true,\"result\":{\"mess"));

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        Assert.Null(result.MessageId);
    }

    [Fact]
    public async Task Send_ShouldReturnSentWithoutMessageId_WhenTheSuccessBodyThrowsMidRead()
    {
        var result = await Send(StubHandler.Custom(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ThrowingContent() }));

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        Assert.Null(result.MessageId);
    }

    [Fact]
    public void Outcome_ShouldNotTreatTheEnumDefaultAsSent() =>
        Assert.False(Enum.IsDefined(default(TelegramSendOutcome)));

    [Fact]
    public void NamedClient_ShouldLeaveTheTimeoutToTheSendOptions()
    {
        var (_, _, provider) = Build(StubHandler.Custom(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        using (provider)
        {
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(TelegramBotClient.HttpClientName);

            Assert.Equal(Timeout.InfiniteTimeSpan, client.Timeout);
        }
    }

    [Fact]
    public async Task Send_ShouldReturnSentWithoutMessageId_WhenTheSuccessBodyNeverFinishes()
    {
        var result = await Send(
            StubHandler.Custom(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new NeverEndingContent() }),
            configure: o => o.Timeout = TimeSpan.FromMilliseconds(200));

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        Assert.Null(result.MessageId);
    }

    [Fact]
    public async Task Send_ShouldReturnSentWithoutMessageId_WhenTheCallerCancelsWhileTheSuccessBodyIsRead()
    {
        var (client, _, provider) = Build(StubHandler.Custom(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new NeverEndingContent() }));
        using (provider)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));

            var result = await client.SendMessageAsync(Message(), cts.Token);

            Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
            Assert.Null(result.MessageId);
        }
    }

    [Fact]
    public async Task Send_ShouldKeepTheStatusOutcome_WhenTheCallerCancelsWhileAnErrorBodyIsRead()
    {
        var (client, _, provider) = Build(StubHandler.Custom(_ => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new NeverEndingContent() }));
        using (provider)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));

            var result = await client.SendMessageAsync(Message(), cts.Token);

            Assert.Equal(TelegramSendOutcome.RecipientUnreachable, result.Outcome);
        }
    }

    // Utf8JsonWriter does not throw on invalid UTF-16: it writes U+FFFD. A text cut through an emoji is therefore sent with a
    // replacement character, never a thrown exception that an outbox would retry forever.
    [Fact]
    public async Task Send_ShouldSendAReplacementCharacter_WhenTheTextHoldsALoneSurrogate()
    {
        var handler = StubHandler.Json(200, """{"ok":true,"result":{"message_id":1}}""");

        var result = await Send(handler, Message("broken \ud800 text"));

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        using var body = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.Equal("broken \ufffd text", body.RootElement.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Send_ShouldSendAReplacementCharacter_WhenAButtonLabelHoldsALoneSurrogate()
    {
        var handler = StubHandler.Json(200, """{"ok":true,"result":{"message_id":1}}""");
        var message = new TelegramMessage { ChatId = 1, Text = "ok", Buttons = [TelegramButton.Url("bad \udc00", "https://a.example.test/")] };

        var result = await Send(handler, message);

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        using var body = JsonDocument.Parse(handler.Requests[0].Body);
        Assert.Equal("bad \ufffd", body.RootElement.GetProperty("reply_markup").GetProperty("inline_keyboard")[0][0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task Send_ShouldReturnRetryAfter_WhenRateLimited()
    {
        var result = await Send(StubHandler.Json(429, """{"ok":false,"error_code":429,"description":"Too Many Requests: retry after 7","parameters":{"retry_after":7}}"""));

        Assert.Equal(TelegramSendOutcome.Transient, result.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(7), result.RetryAfter);
    }

    [Theory]
    [InlineData("""{"ok":false,"parameters":{"retry_after":-5}}""")]
    [InlineData("""{"ok":false,"parameters":{"retry_after":0}}""")]
    [InlineData("""{"ok":false}""")]
    public async Task Send_ShouldReturnNullRetryAfter_WhenTelegramGivesNoUsableValue(string body)
    {
        var result = await Send(StubHandler.Json(429, body));

        Assert.Equal(TelegramSendOutcome.Transient, result.Outcome);
        Assert.Null(result.RetryAfter);
    }

    [Fact]
    public async Task Send_ShouldNotCapRetryAfter()
    {
        var result = await Send(StubHandler.Json(429, """{"ok":false,"parameters":{"retry_after":86400}}"""));

        Assert.Equal(TimeSpan.FromDays(1), result.RetryAfter);
    }

    [Fact]
    public async Task Send_ShouldReturnMigratedChatIdAsTerminal_WhenTheGroupBecameASupergroup()
    {
        var result = await Send(StubHandler.Json(400, """{"ok":false,"error_code":400,"description":"Bad Request: group chat was upgraded to a supergroup chat","parameters":{"migrate_to_chat_id":-1002233}}"""));

        Assert.Equal(TelegramSendOutcome.Terminal, result.Outcome);
        Assert.Equal(-1002233, result.MigratedToChatId);
    }

    [Fact]
    public async Task Send_ShouldCutTheDescriptionTo256Characters()
    {
        var result = await Send(StubHandler.Json(400, $$"""{"ok":false,"description":"{{new string('d', 1000)}}"}"""));

        Assert.Equal(256, result.Description!.Length);
    }

    [Fact]
    public async Task Send_ShouldReturnTransientWithoutTheToken_WhenTheConnectionFails()
    {
        var result = await Send(StubHandler.Custom(_ => throw new HttpRequestException($"failed https://api.telegram.org/bot{Token}/sendMessage")));

        Assert.Equal(TelegramSendOutcome.Transient, result.Outcome);
        Assert.DoesNotContain("secret-token-value", result.ToString() + result.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Send_ShouldReturnTransient_WhenTheCallTimesOut()
    {
        var result = await Send(
            StubHandler.Custom(_ => throw new InvalidOperationException("unused")).WithDelay(),
            configure: o => o.Timeout = TimeSpan.FromMilliseconds(100));

        Assert.Equal(TelegramSendOutcome.Transient, result.Outcome);
    }

    [Fact]
    public async Task Send_ShouldThrowOperationCanceled_WhenTheCallerCancels()
    {
        var (client, _, provider) = Build(StubHandler.Custom(_ => throw new InvalidOperationException("unused")).WithDelay());
        using (provider)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.SendMessageAsync(Message(), cts.Token));
        }
    }

    [Fact]
    public async Task Send_ShouldLogNothingCarryingTheToken_AtTraceLevel()
    {
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddThemiaTelegram(o => { o.Enabled = true; o.BotToken = Token; });
        services.AddThemiaTelegramClient();
        services.AddHttpClient(TelegramBotClient.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => StubHandler.Json(200, """{"ok":true,"result":{"message_id":1}}"""));
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<ITelegramBotClient>().SendMessageAsync(Message());

        Assert.Equal(TelegramSendOutcome.Sent, result.Outcome);
        Assert.DoesNotContain(logs.Lines, line => line.Contains("secret-token-value", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Lines, line => line.Contains("api.telegram.org", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Send_ShouldNotSplitASurrogatePair_WhenCuttingTheDescription()
    {
        var text = new string('d', 255) + "\U0001F600" + "tail";

        var result = await Send(StubHandler.Json(400, JsonSerializer.Serialize(new { ok = false, description = text })));

        Assert.False(char.IsHighSurrogate(result.Description![^1]));
        Assert.True(result.Description.Length <= 256);
    }

    [Fact]
    public void ToString_ShouldPrintOutcomeOnly()
    {
        var result = new TelegramSendResult { Outcome = TelegramSendOutcome.Terminal, Description = "quoted message text", ErrorCode = 400 };
        var message = new TelegramMessage { ChatId = 987654321, Text = "private words" };

        Assert.Equal("TelegramSendResult(Terminal)", result.ToString());
        Assert.DoesNotContain("private", message.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("987654321", message.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "https://a.example.test/")]
    [InlineData("ok", "")]
    [InlineData("ok", "not a url")]
    [InlineData("ok", "ftp://a.example.test/")]
    [InlineData("ok", "/relative")]
    public void UrlButton_ShouldThrow_WhenArgumentsAreBad(string text, string url) =>
        Assert.ThrowsAny<ArgumentException>(() => TelegramButton.Url(text, url));

    [Theory]
    [InlineData("ok", "http://a.example.test/")]
    [InlineData("ok", "ftp://a.example.test/")]
    [InlineData("", "https://a.example.test/")]
    public void WebAppButton_ShouldThrow_WhenNotHttpsOrLabelEmpty(string text, string url) =>
        Assert.ThrowsAny<ArgumentException>(() => TelegramButton.WebApp(text, url));

    private sealed class ThrowingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => Task.CompletedTask;

        protected override bool TryComputeLength(out long length)
        {
            length = -1;
            return false;
        }

        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new FaultStream());
    }

    private sealed class NeverEndingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => Task.CompletedTask;

        protected override bool TryComputeLength(out long length)
        {
            length = -1;
            return false;
        }

        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new HangStream());
    }

    private sealed class FaultStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("connection reset");
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw new IOException("connection reset");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class HangStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> lines = new();

        public IReadOnlyCollection<string> Lines => lines;

        public ILogger CreateLogger(string categoryName) => new Capture(lines, categoryName);

        public void Dispose()
        {
        }

        private sealed class Capture(System.Collections.Concurrent.ConcurrentQueue<string> sink, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                sink.Enqueue($"{category}: {formatter(state, exception)} {exception}");
        }
    }

    internal sealed record Captured(string Uri, string Body);

    internal sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> respond;
        private bool delay;

        private StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => this.respond = respond;

        public List<Captured> Requests { get; } = [];

        public static StubHandler Json(int status, string body) => new(_ => new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });

        public static StubHandler Custom(Func<HttpRequestMessage, HttpResponseMessage> respond) => new(respond);

        public StubHandler WithDelay()
        {
            delay = true;
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new Captured(request.RequestUri!.ToString(), body));
            if (delay)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return respond(request);
        }
    }
}

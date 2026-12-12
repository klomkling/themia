using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Themia.Telegram;

/// <summary>
/// One <c>sendMessage</c> call per request. The status code decides the outcome first and the body second, so an unreadable body
/// can neither turn an accepted message into a retry nor a revoked token into one. Writes no logs: the token is in the URL.
/// </summary>
internal sealed class TelegramBotClient(IHttpClientFactory httpClientFactory, IOptions<TelegramOptions> options) : ITelegramBotClient
{
    internal const string HttpClientName = "Themia.Telegram";
    internal const int MaxDescriptionLength = 256;
    internal const int MaxBodyBytes = 64 * 1024;

    private const string BadRequestPrefix = "Bad Request: ";
    private const string ChatNotFound = "chat not found";
    private const string TelegramApi = "https://api.telegram.org/";

    public async Task<TelegramSendResult> SendMessageAsync(TelegramMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;
        if (!settings.Enabled || string.IsNullOrEmpty(settings.BotToken))
        {
            return new TelegramSendResult { Outcome = TelegramSendOutcome.Disabled };
        }

        if (string.IsNullOrWhiteSpace(message.Text))
        {
            return new TelegramSendResult { Outcome = TelegramSendOutcome.Terminal, Description = "message text is empty" };
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(settings.Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{TelegramApi}bot{settings.BotToken}/sendMessage"))
            {
                Content = BuildBody(message),
            };
            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            return await ClassifyAsync(response, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new TelegramSendResult { Outcome = TelegramSendOutcome.Transient };
        }
        catch (HttpRequestException ex)
        {
            // Not passed on: its message and inner chain can carry the request URI, which holds the token.
            return new TelegramSendResult { Outcome = TelegramSendOutcome.Transient, ErrorCode = (int?)ex.StatusCode };
        }
    }

    private static async Task<TelegramSendResult> ClassifyAsync(HttpResponseMessage response, CancellationToken timeout)
    {
        var status = (int)response.StatusCode;
        var body = await ReadBodyAsync(response, timeout).ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
        {
            // Telegram accepted it. A broken reply must never become a retry: that would send a second copy.
            return new TelegramSendResult { Outcome = TelegramSendOutcome.Sent, MessageId = body?.MessageId };
        }

        var description = Truncate(body?.Description);
        var result = new TelegramSendResult { ErrorCode = status, Description = description, MigratedToChatId = body?.MigrateToChatId };
        return status switch
        {
            (int)HttpStatusCode.TooManyRequests => Copy(result, TelegramSendOutcome.Transient, RetryAfter(body)),
            >= 500 => Copy(result, TelegramSendOutcome.Transient),
            (int)HttpStatusCode.Forbidden => Copy(result, TelegramSendOutcome.RecipientUnreachable),
            (int)HttpStatusCode.BadRequest when IsChatNotFound(description) => Copy(result, TelegramSendOutcome.RecipientUnreachable),
            _ => Copy(result, TelegramSendOutcome.Terminal),
        };
    }

    private static TelegramSendResult Copy(TelegramSendResult from, TelegramSendOutcome outcome, TimeSpan? retryAfter = null) => new()
    {
        Outcome = outcome,
        ErrorCode = from.ErrorCode,
        Description = from.Description,
        MigratedToChatId = from.MigratedToChatId,
        RetryAfter = retryAfter,
    };

    private static TimeSpan? RetryAfter(ParsedBody? body) =>
        body?.RetryAfterSeconds is > 0 and var seconds ? TimeSpan.FromSeconds(Math.Min(seconds, TimeSpan.MaxValue.TotalSeconds / 2)) : null;

    private static bool IsChatNotFound(string? description)
    {
        if (description is null)
        {
            return false;
        }

        var text = description.StartsWith(BadRequestPrefix, StringComparison.OrdinalIgnoreCase) ? description[BadRequestPrefix.Length..] : description;
        return text.Trim().Equals(ChatNotFound, StringComparison.OrdinalIgnoreCase);
    }

    private static string? Truncate(string? text)
    {
        if (text is not { Length: > MaxDescriptionLength })
        {
            return text;
        }

        // Never cut between the two halves of a surrogate pair: a lone half is not valid text.
        var length = char.IsHighSurrogate(text[MaxDescriptionLength - 1]) ? MaxDescriptionLength - 1 : MaxDescriptionLength;
        return text[..length];
    }

    private static ByteArrayContent BuildBody(TelegramMessage message)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("chat_id", message.ChatId);
            writer.WriteString("text", message.Text);
            if (message.ParseMode == TelegramParseMode.Html)
            {
                writer.WriteString("parse_mode", "HTML");
            }

            writer.WriteStartObject("link_preview_options");
            writer.WriteBoolean("is_disabled", message.DisableLinkPreview);
            writer.WriteEndObject();
            WriteButtons(writer, message.Buttons);
            writer.WriteEndObject();
        }

        var content = new ByteArrayContent(stream.ToArray());
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        return content;
    }

    private static void WriteButtons(Utf8JsonWriter writer, IReadOnlyList<TelegramButton>? buttons)
    {
        if (buttons is not { Count: > 0 })
        {
            return;
        }

        writer.WriteStartObject("reply_markup");
        writer.WriteStartArray("inline_keyboard");
        writer.WriteStartArray();
        foreach (var button in buttons)
        {
            writer.WriteStartObject();
            writer.WriteString("text", button.Text);
            if (button.IsWebApp)
            {
                writer.WriteStartObject("web_app");
                writer.WriteString("url", button.Address.AbsoluteUri);
                writer.WriteEndObject();
            }
            else
            {
                writer.WriteString("url", button.Address.AbsoluteUri);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>
    /// Reads what it can of the reply. <see langword="null"/> on any fault, on the timeout and on a cancel by the caller: once the
    /// headers are in, the status has decided, and a cancelled body read must not make an accepted message look unsent.
    /// </summary>
    private static async Task<ParsedBody?> ReadBodyAsync(HttpResponseMessage response, CancellationToken timeout)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(timeout).ConfigureAwait(false);
            var buffer = new MemoryStream();
            var chunk = new byte[4096];
            int read;
            while ((read = await stream.ReadAsync(chunk, timeout).ConfigureAwait(false)) > 0)
            {
                buffer.Write(chunk, 0, read);
                if (buffer.Length > MaxBodyBytes)
                {
                    return null;
                }
            }

            return Parse(buffer.ToArray());
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or HttpRequestException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static ParsedBody? Parse(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new ParsedBody
        {
            Description = root.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null,
            MessageId = root.TryGetProperty("result", out var r) && r.ValueKind == JsonValueKind.Object
                && r.TryGetProperty("message_id", out var m) && m.TryGetInt64(out var id) ? id : null,
            RetryAfterSeconds = ReadParameter(root, "retry_after"),
            MigrateToChatId = ReadParameter(root, "migrate_to_chat_id"),
        };
    }

    private static long? ReadParameter(JsonElement root, string name) =>
        root.TryGetProperty("parameters", out var p) && p.ValueKind == JsonValueKind.Object
        && p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;

    private sealed class ParsedBody
    {
        public string? Description { get; init; }

        public long? MessageId { get; init; }

        public long? RetryAfterSeconds { get; init; }

        public long? MigrateToChatId { get; init; }
    }
}

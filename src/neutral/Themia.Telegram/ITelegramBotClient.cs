namespace Themia.Telegram;

/// <summary>Sends messages through the Telegram Bot API.</summary>
/// <remarks>
/// One attempt per call: the client does not retry and does not sleep, because <c>sendMessage</c> has no idempotency key and a
/// retry after an unclear failure can send twice. Callers with an outbox retry on <see cref="TelegramSendOutcome.Transient"/>.
/// The bot token is part of the request URL: the client never logs it and keeps HTTP diagnostics off its handler. A host that adds
/// handlers through <c>ConfigureHttpClientDefaults</c> (a standard resilience handler would also retry and can send duplicates)
/// or listens to <c>System.Net</c> events is outside that guarantee.
/// </remarks>
public interface ITelegramBotClient
{
    /// <summary>Sends one text message. Does not throw for a delivery problem; the outcome says what happened.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels the call. Throws <see cref="OperationCanceledException"/> only when cancelled before Telegram answered; once Telegram has answered, a cancel while the reply is read changes nothing (a 2xx is still <see cref="TelegramSendOutcome.Sent"/>, with no <see cref="TelegramSendResult.MessageId"/>). A timeout is a <see cref="TelegramSendOutcome.Transient"/> result.</param>
    /// <returns>What happened.</returns>
    Task<TelegramSendResult> SendMessageAsync(TelegramMessage message, CancellationToken cancellationToken = default);
}

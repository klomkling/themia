namespace Themia.Notifications;

/// <summary>Sends an email notification via a configured provider.</summary>
public interface IEmailSender
{
    /// <summary>Sends <paramref name="message"/>. Callers and the outbox drainer own retry.</summary>
    /// <remarks>
    /// <para>
    /// <see cref="NotificationOutcome.Failed"/> means the message was provably not accepted, so sending it
    /// again cannot duplicate it. An exception that is not argument or format validation means acceptance is
    /// unknown. An implementation that cannot tell which applies must throw.
    /// </para>
    /// <para>
    /// The built-in SMTP sender depends on <c>System.Net.Mail.SmtpClient</c>. On .NET 8 that client reports
    /// success when the connection drops instead of the server's final reply.
    /// </para>
    /// </remarks>
    Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default);
}

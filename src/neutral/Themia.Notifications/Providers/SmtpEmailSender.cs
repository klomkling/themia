using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Text;

namespace Themia.Notifications.Providers;

/// <summary><see cref="IEmailSender"/> over <c>System.Net.Mail.SmtpClient</c>. Renders the body from
/// <see cref="NotificationMessage.Template"/> + <see cref="NotificationMessage.Model"/> when no
/// pre-rendered <see cref="NotificationMessage.Body"/> is supplied.</summary>
internal sealed class SmtpEmailSender(SmtpEmailOptions options, INotificationTemplateRenderer renderer) : IEmailSender
{
    // What an empty SmtpEmailOptions.AllowedAttachmentContentTypes allows.
    private const string DefaultAttachmentContentType = "application/pdf";

    public async Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        var body = message.Body ?? (message.Template is not null
            ? renderer.Render(message.Template, message.Model ?? new { })
            : string.Empty);

        var subject = Merge(message.Subject, message.Model) ?? string.Empty;
        var plainText = Merge(message.PlainTextBody, message.Model);

        using var mail = new MailMessage
        {
            From = new MailAddress(options.FromAddress, options.FromDisplayName),
            Subject = subject,
        };
        mail.To.Add(message.Recipient);

        if (plainText is null)
        {
            mail.Body = body;
            mail.IsBodyHtml = options.IsBodyHtml;
        }
        else
        {
            // multipart/alternative. Body stays unset: with it set, MailMessage emits a THIRD part —
            // measured as text/plain; charset=us-ascii, inserted ahead of both views and carrying the HTML
            // source as literal text — which is not what "here are two forms of one message" means.
            //
            // IsBodyHtml is deliberately not consulted. Supplying a text alternative declares Body to be
            // the HTML form, so a deployment-wide flag cannot silently discard the alternative on the
            // hosts most likely to have set it wrong.
            //
            // Order matters: RFC 2046 orders alternatives by INCREASING preference, so the richest form
            // goes last. Reversed, a client honouring the order shows plain text to everyone.
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                plainText, Encoding.UTF8, MediaTypeNames.Text.Plain));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                body, Encoding.UTF8, MediaTypeNames.Text.Html));
        }

        // Address format is MailAddress's job — a malformed entry throws FormatException, which the
        // outbox dispatcher already treats as permanent. NotificationMessage has ruled out CR/LF.
        if (message.Cc is not null)
        {
            foreach (var cc in message.Cc)
                mail.CC.Add(cc);
        }

        if (message.Bcc is not null)
        {
            foreach (var bcc in message.Bcc)
                mail.Bcc.Add(bcc);
        }

        // Verbatim: NotificationMessage validated these on assignment (no CR/LF, no reserved name), so
        // there is nothing left to sanitise here and a second check would only drift from that one.
        if (message.Headers is not null)
        {
            foreach (var (name, value) in message.Headers)
                mail.Headers.Add(name, value);
        }

        AddAttachments(mail, message.Attachments);

        using var client = CreateClient();
        try
        {
            await client.SendMailAsync(mail, cancellationToken).ConfigureAwait(false);
        }
        catch (SmtpException ex) when (WasNotAccepted(ex, mail))
        {
            return NotificationResult.Failure(Describe(ex));
        }

        return NotificationResult.Success();
    }

    // No server text and no address: both can identify the recipient.
    private static string Describe(SmtpException exception) => exception switch
    {
        { StatusCode: not SmtpStatusCode.GeneralFailure } =>
            $"SMTP server did not accept the message ({(int)exception.StatusCode} {exception.StatusCode}).",
        // Several refused recipients carry no status of their own, only one per recipient.
        SmtpFailedRecipientsException several =>
            $"SMTP server refused every recipient ({string.Join(", ", several.InnerExceptions.Select(e => (int)e.StatusCode).Distinct())}).",
        { InnerException: SocketException socket } =>
            $"SMTP connection was not established ({socket.SocketErrorCode}), so the message was not sent.",
        { InnerException: AuthenticationException } =>
            "TLS handshake with the SMTP server failed, so the message was not sent.",
        _ => "SMTP server did not accept the message.",
    };

    // True only when the server provably did not take the message; every other shape keeps throwing, because
    // a caller must treat it as possibly delivered. A partial recipient refusal is the main trap: SmtpClient
    // throws, yet the other recipients were sent the message.
    private static bool WasNotAccepted(SmtpException exception, MailMessage mail)
    {
        var recipients = mail.To.Count + mail.CC.Count + mail.Bcc.Count;
        return exception switch
        {
            SmtpFailedRecipientsException several => several.InnerExceptions.Length == recipients,
            SmtpFailedRecipientException => recipients == 1,
            { StatusCode: SmtpStatusCode.GeneralFailure } =>
                exception.InnerException is SocketException or AuthenticationException,
            // A 2xx or 3xx the client did not expect says nothing about a refusal.
            _ => (int)exception.StatusCode >= 400,
        };
    }

    // Policy lives here, not on the message: the allow-list and the cap are per deployment. A violation is the caller's mistake and can
    // never succeed on retry, so it throws ArgumentException (which the outbox dispatcher already treats as permanent) rather than
    // returning a failed result, which reads as transient.
    private bool IsAllowed(string contentType) => options.AllowedAttachmentContentTypes.Count == 0
        ? string.Equals(contentType, DefaultAttachmentContentType, StringComparison.OrdinalIgnoreCase)
        : options.AllowedAttachmentContentTypes.Contains(contentType);

    private void AddAttachments(MailMessage mail, IReadOnlyList<EmailAttachment>? attachments)
    {
        if (attachments is not { Count: > 0 })
            return;

        long total = 0;
        foreach (var attachment in attachments)
        {
            if (!IsAllowed(attachment.ContentType))
                throw new ArgumentException($"Attachment content type '{attachment.ContentType}' is not allowed by {nameof(SmtpEmailOptions)}.{nameof(SmtpEmailOptions.AllowedAttachmentContentTypes)}.", nameof(attachments));

            total += attachment.Content.Length;
            if (total > options.MaxAttachmentBytes)
                throw new ArgumentException($"The attachments weigh more than {options.MaxAttachmentBytes} bytes ({nameof(SmtpEmailOptions)}.{nameof(SmtpEmailOptions.MaxAttachmentBytes)}).", nameof(attachments));
        }

        foreach (var attachment in attachments)
        {
            // Over the caller's own array when there is one (no copy of up to several MB); the stream is read-only.
            var stream = MemoryMarshal.TryGetArray(attachment.Content, out var segment)
                ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
                : new MemoryStream(attachment.Content.ToArray(), writable: false);
            mail.Attachments.Add(new Attachment(stream, attachment.FileName, attachment.ContentType) { NameEncoding = Encoding.UTF8 });
        }
    }

    // Renders only when the text actually carries a token, so a plain string is not paid for. Shared by
    // the subject and the plain-text part: both are written by the caller and both reach the recipient,
    // so an unmerged {{token}} leaks either way.
    private string? Merge(string? text, object? model) =>
        text is not null && text.Contains("{{", StringComparison.Ordinal)
            ? renderer.Render(text, model ?? new { })
            : text;

    private SmtpClient CreateClient()
    {
        if (!string.IsNullOrEmpty(options.PickupDirectory))
        {
            return new SmtpClient
            {
                DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                PickupDirectoryLocation = options.PickupDirectory,
            };
        }

        var client = new SmtpClient(options.Host, options.Port) { EnableSsl = options.UseSsl };
        if (!string.IsNullOrEmpty(options.UserName))
            client.Credentials = new NetworkCredential(options.UserName, options.Password);
        return client;
    }
}

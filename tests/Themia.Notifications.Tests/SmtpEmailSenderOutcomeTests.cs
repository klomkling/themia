using System.Net.Mail;
using Themia.Notifications;
using Themia.Notifications.Providers;
using Xunit;

namespace Themia.Notifications.Tests;

/// <summary><c>Failed</c> means the server provably did not accept the message; anything unknown still throws.</summary>
public sealed class SmtpEmailSenderOutcomeTests
{
    private const string Recipient = "first@example.test";

    [Theory]
    [InlineData("greeting", "554 go away", "554")]
    [InlineData("MAIL", "550 no", "550")]
    [InlineData("MAIL", "530 authentication required", "530")]
    [InlineData("RCPT1", "550 no such user", "550")]
    [InlineData("RCPT1", "450 busy", "450")]
    [InlineData("DATA", "554 no", "554")]
    [InlineData("final", "451 later", "451")]
    [InlineData("final", "554 rejected", "554")]
    public async Task Send_ReturnsFailedWithStatusCode_WhenServerRefuses(string phase, string reply, string code)
    {
        using var server = new FakeSmtpServer(new() { [phase] = reply });

        var result = await Sut(server.Port).SendAsync(Message());

        Assert.Equal(NotificationOutcome.Failed, result.Outcome);
        Assert.Contains(code, result.Error);
        Assert.DoesNotContain("example.test", result.Error);
    }

    [Fact]
    public async Task Send_ReturnsFailed_WhenEveryRecipientIsRefused()
    {
        using var server = new FakeSmtpServer(new() { ["RCPT1"] = "550 no", ["RCPT2"] = "450 busy" });

        var result = await Sut(server.Port).SendAsync(Message("second@example.test"));

        Assert.Equal(NotificationOutcome.Failed, result.Outcome);
        Assert.DoesNotContain("example.test", result.Error);
        Assert.Contains("every recipient (550, 450)", result.Error);

        // Which verbs a client sends is its own business (the net8 SmtpClient sometimes issues DATA before it has
        // read the last RCPT refusal). What Failed promises is that no message body reached the server.
        await server.WaitUntilServedAsync();
        Assert.False(server.MessageReceived);
    }

    [Theory]
    [InlineData("RCPT1")]
    [InlineData("RCPT2")]
    public async Task Send_Throws_WhenOnlySomeRecipientsAreRefused(string refused)
    {
        using var server = new FakeSmtpServer(new() { [refused] = "550 no" });

        await Assert.ThrowsAnyAsync<SmtpFailedRecipientException>(
            () => Sut(server.Port).SendAsync(Message("second@example.test")));

        await server.WaitUntilServedAsync();
        Assert.Contains("DATA", server.Verbs); // the message went to the other recipient
    }

    // Two failures arrive as the plural exception type, which has its own arm in the sender.
    [Fact]
    public async Task Send_Throws_WhenTwoOfThreeRecipientsAreRefused()
    {
        using var server = new FakeSmtpServer(new() { ["RCPT1"] = "550 no", ["RCPT2"] = "550 no" });

        await Assert.ThrowsAsync<SmtpFailedRecipientsException>(
            () => Sut(server.Port).SendAsync(Message("second@example.test", "third@example.test")));

        await server.WaitUntilServedAsync();
        Assert.Contains("DATA", server.Verbs);
    }

    [Theory]
    [InlineData("EHLO", FakeSmtpServer.Drop)]
    [InlineData("DATA", FakeSmtpServer.Drop)]
    [InlineData("final", "252 cannot verify")]
    public async Task Send_Throws_WhenAcceptanceIsUnknown(string phase, string reply)
    {
        using var server = new FakeSmtpServer(new() { [phase] = reply });

        await Assert.ThrowsAsync<SmtpException>(() => Sut(server.Port).SendAsync(Message()));
    }

    [Fact]
    public async Task Send_NeverReportsFailed_WhenTheConnectionDropsInsteadOfTheFinalReply()
    {
        using var server = new FakeSmtpServer(new() { ["final"] = FakeSmtpServer.Drop });

#if NET8_0
        // The .NET 8 SmtpClient reports this as success. The sender cannot see it; pinned so a change shows up.
        var result = await Sut(server.Port).SendAsync(Message());

        Assert.Equal(NotificationOutcome.Sent, result.Outcome);
#else
        await Assert.ThrowsAsync<SmtpException>(() => Sut(server.Port).SendAsync(Message()));
#endif
    }

    [Fact]
    public async Task Send_ThrowsCancellation_WhenCancelledWaitingForTheGreeting()
    {
        using var server = new FakeSmtpServer(new() { ["greeting"] = FakeSmtpServer.Stall });
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Sut(server.Port).SendAsync(Message(), cancel.Token));
    }

    [Fact]
    public async Task Send_ReturnsFailed_WhenConnectionIsRefused()
    {
        var server = new FakeSmtpServer(new());
        var closedPort = server.Port;
        server.Dispose();

        var result = await Sut(closedPort).SendAsync(Message());

        Assert.Equal(NotificationOutcome.Failed, result.Outcome);
        Assert.Contains("ConnectionRefused", result.Error);
    }

    [Fact]
    public async Task Send_ReturnsFailed_WhenHostDoesNotResolve()
    {
        var result = await Sut(25, host: "no-such-host.invalid").SendAsync(Message());

        Assert.Equal(NotificationOutcome.Failed, result.Outcome);
    }

    [Fact]
    public async Task Send_ReturnsFailed_WhenServerCertificateIsUntrusted()
    {
        using var server = new FakeSmtpServer(new() { ["EHLO"] = "250-x\r\n250 STARTTLS" });

        var result = await Sut(server.Port, useSsl: true).SendAsync(Message());

        Assert.Equal(NotificationOutcome.Failed, result.Outcome);
        Assert.Contains("TLS handshake", result.Error);
        await server.WaitUntilServedAsync();
        Assert.DoesNotContain("MAIL", server.Verbs);
    }

    // SmtpClient reports this as GeneralFailure with no inner exception, which the sender cannot tell apart
    // from other unknown shapes, so it stays a throw.
    [Fact]
    public async Task Send_Throws_WhenStartTlsIsRequiredButNotOffered()
    {
        using var server = new FakeSmtpServer(new());

        await Assert.ThrowsAsync<SmtpException>(() => Sut(server.Port, useSsl: true).SendAsync(Message()));
    }

    private static SmtpEmailSender Sut(int port, string host = "127.0.0.1", bool useSsl = false) => new(
        new SmtpEmailOptions { Host = host, Port = port, UseSsl = useSsl, FromAddress = "noreply@themia.test" },
        new HandlebarsNotificationRenderer(new ThemiaNotificationsOptions()));

    private static NotificationMessage Message(params string[] cc) => new()
    {
        Channel = NotificationChannel.Email,
        Recipient = Recipient,
        Cc = cc.Length == 0 ? null : cc,
        Subject = "s",
        Body = "<p>b</p>",
    };
}

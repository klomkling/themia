using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Themia.Notifications.Tests;

/// <summary>
/// A one-connection loopback SMTP server. Replies are scripted per phase ("greeting", "EHLO", "STARTTLS",
/// "MAIL", "RCPT1", "RCPT2", "DATA", "final"); the value <see cref="Drop"/> resets the connection at that
/// phase and <see cref="Stall"/> never answers it.
/// </summary>
internal sealed class FakeSmtpServer : IDisposable
{
    public const string Drop = "<drop>";
    public const string Stall = "<stall>";

    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly Dictionary<string, string> replies;
    private readonly CancellationTokenSource stop = new();

    public FakeSmtpServer(Dictionary<string, string> replies)
    {
        this.replies = replies;
        listener.Start();
        Served = Task.Run(ServeAsync);
    }

    /// <summary>Completes when the client has gone away (or the conversation ended); the recorded state is final then.</summary>
    public Task Served { get; }

    /// <summary>True once the client sent a whole message body (the terminating dot line), i.e. the server could accept it.</summary>
    public bool MessageReceived { get; private set; }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    /// <summary>The verbs the client sent, in order. Read it only after <see cref="WaitUntilServedAsync"/>: the server thread appends to it.</summary>
    public List<string> Verbs { get; } = [];

    /// <summary>Waits (bounded, so a stuck conversation fails the test instead of hanging it) until the client has gone away.</summary>
    public Task WaitUntilServedAsync() => Served.WaitAsync(TimeSpan.FromSeconds(10));

    public void Dispose()
    {
        stop.Cancel();
        listener.Stop();
        stop.Dispose();
    }

    private async Task ServeAsync()
    {
        try
        {
            using var client = await listener.AcceptTcpClientAsync(stop.Token);
            await ConverseAsync(client, stop.Token);
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException
            or ObjectDisposedException or System.Security.Authentication.AuthenticationException)
        {
            // The client went away, or the test ended. Each is a scripted outcome here.
        }
    }

    private async Task ConverseAsync(TcpClient client, CancellationToken ct)
    {
        var stream = client.GetStream();
        var reader = new StreamReader(stream, Encoding.ASCII);
        if (!await ReplyAsync(client, "greeting", "220 hi", ct))
            return;

        var recipients = 0;
        var accepted = 0;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            var verb = line.Split(' ')[0].ToUpperInvariant();
            Verbs.Add(verb);
            var open = verb switch
            {
                "EHLO" or "HELO" => await ReplyAsync(client, "EHLO", "250 x", ct),
                "STARTTLS" => await StartTlsAsync(client, ct),
                "MAIL" => await ReplyAsync(client, "MAIL", "250 ok", ct),
                "RCPT" => await ReplyRcptAsync(client, ++recipients, () => accepted++, ct),
                "DATA" => await ReceiveAsync(client, reader, accepted, ct),
                "QUIT" => await ReplyAsync(client, "QUIT", "221 bye", ct),
                _ => await ReplyAsync(client, verb, "250 ok", ct),
            };
            if (!open)
                return;
        }
    }

    private async Task<bool> ReplyRcptAsync(TcpClient client, int number, Action accept, CancellationToken ct)
    {
        var open = await ReplyAsync(client, $"RCPT{number}", "250 ok", ct);
        if (open && replies.GetValueOrDefault($"RCPT{number}", "250 ok").StartsWith('2'))
            accept();
        return open;
    }

    private async Task<bool> ReceiveAsync(TcpClient client, StreamReader reader, int acceptedRecipients, CancellationToken ct)
    {
        // A real server refuses DATA when no recipient was accepted; some clients still send it after every RCPT failed.
        var go = replies.GetValueOrDefault("DATA", acceptedRecipients == 0 ? "503 no valid recipients" : "354 go");
        if (!await ReplyAsync(client, "DATA", go, ct))
            return false;
        if (!go.StartsWith('3'))
            return true;

        while (await reader.ReadLineAsync(ct) is { } body && body != ".")
        {
        }

        MessageReceived = true;
        return await ReplyAsync(client, "final", "250 queued", ct);
    }

    private async Task<bool> StartTlsAsync(TcpClient client, CancellationToken ct)
    {
        await ReplyAsync(client, "STARTTLS", "220 go", ct);
        using var certificate = SelfSigned();
        await using var tls = new SslStream(client.GetStream(), leaveInnerStreamOpen: true);
        await tls.AuthenticateAsServerAsync(certificate);
        await tls.ReadExactlyAsync(new byte[1], ct);
        return false;
    }

    private async Task<bool> ReplyAsync(TcpClient client, string phase, string otherwise, CancellationToken ct)
    {
        var reply = replies.GetValueOrDefault(phase, otherwise);
        if (reply == Drop)
        {
            client.Client.LingerState = new LingerOption(true, 0);
            client.Client.Close();
            return false;
        }

        if (reply == Stall)
            await Task.Delay(Timeout.Infinite, ct);

        await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(reply + "\r\n"), ct);
        return true;
    }

    private static X509Certificate2 SelfSigned()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        // Reloaded from PFX so the private key is usable by SslStream on every platform.
#pragma warning disable SYSLIB0057 // X509CertificateLoader does not exist on net8.0.
        return new X509Certificate2(created.Export(X509ContentType.Pfx));
#pragma warning restore SYSLIB0057
    }
}

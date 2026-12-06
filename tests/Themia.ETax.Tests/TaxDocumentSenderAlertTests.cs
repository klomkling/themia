using Microsoft.Extensions.Logging;
using Xunit;

namespace Themia.ETax.Tests;

/// <summary>
/// Alert sinks (ExceptionalSerilogSink) drop a log event that carries no Exception, so every failure the sender wants an
/// operator to see must be logged with one. The exception is built here and holds no original message (PII).
/// </summary>
public sealed class TaxDocumentSenderAlertTests
{
    private const string PiiMessage = "connection to buyer-pii@example.test refused";

    private sealed record Entry(LogLevel Level, string Message, Exception? Exception);

    private sealed class ExceptionCapturingLogger<T> : ILogger<T>
    {
        public List<Entry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add(new Entry(logLevel, formatter(state, exception), exception));
    }

    private static (TaxDocumentSender Sender, ExceptionCapturingLogger<TaxDocumentSender> Log) SenderWith(Flow flow)
    {
        var log = new ExceptionCapturingLogger<TaxDocumentSender>();
        return (new TaxDocumentSender(flow.Store, flow.Mailer, flow.Failures, flow.Renderer, flow.Options, flow.Clock, log), log);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldLogErrorWithPiiFreeException_WhenTheStoreFails()
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();
        flow.Store.BeforeRecordOriginal = () => throw new InvalidOperationException(PiiMessage, new InvalidOperationException(PiiMessage));
        var (sender, log) = SenderWith(flow);

        await sender.RunOnceAsync();

        var entry = Assert.Single(log.Entries, e => e.Level == LogLevel.Error);
        Assert.NotNull(entry.Exception);
        Assert.Null(entry.Exception.InnerException);
        Assert.DoesNotContain("pii", entry.Exception.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(doc.Id.ToString(), entry.Exception.Message);
        Assert.Contains(nameof(InvalidOperationException), entry.Exception.Message);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldLogErrorWithPiiFreeException_WhenASentDocumentCouldNotBeMarked()
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();
        flow.Store.LoseNextMarkSent = true;
        var (sender, log) = SenderWith(flow);

        await sender.RunOnceAsync();

        var entry = Assert.Single(log.Entries, e => e.Message.Contains("lease was lost"));
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.NotNull(entry.Exception);
        Assert.Null(entry.Exception.InnerException);
        Assert.Contains(doc.Id.ToString(), entry.Exception.Message);
        Assert.DoesNotContain("buyer@example.test", entry.Exception.ToString());
    }
}

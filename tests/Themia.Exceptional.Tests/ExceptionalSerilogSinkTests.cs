using Microsoft.AspNetCore.Http;
using Serilog.Events;
using Serilog.Parsing;
using Themia.Exceptional;
using Themia.Exceptional.Serilog;
using Xunit;

namespace Themia.Exceptional.Tests;

public class ExceptionalSerilogSinkTests
{
    private sealed class CapturingStore : IExceptionStore
    {
        public List<ExceptionEntry> Logged { get; } = new();
        public bool Throw { get; set; }
        public Task LogAsync(ExceptionEntry entry, CancellationToken ct = default)
        {
            if (Throw) throw new InvalidOperationException("store down");
            Logged.Add(entry);
            return Task.CompletedTask;
        }
        public Task<ExceptionEntry?> GetAsync(Guid guid, CancellationToken ct = default) => Task.FromResult<ExceptionEntry?>(null);
        public Task<PagedResult<ExceptionEntry>> ListAsync(ExceptionFilter f, CancellationToken ct = default) => Task.FromResult(new PagedResult<ExceptionEntry>());
        public Task<int> CountAsync(ExceptionFilter f, CancellationToken ct = default) => Task.FromResult(0);
        public Task<bool> ProtectAsync(Guid guid, CancellationToken ct = default) => Task.FromResult(false);
        public Task<bool> DeleteAsync(Guid guid, CancellationToken ct = default) => Task.FromResult(false);
        public Task<bool> HardDeleteAsync(Guid guid, CancellationToken ct = default) => Task.FromResult(false);
        public Task<int> PurgeAsync(DateTime olderThanUtc, CancellationToken ct = default) => Task.FromResult(0);
    }

    private static LogEvent Event(LogEventLevel level, Exception? ex) => new(
        DateTimeOffset.UtcNow, level, ex,
        new MessageTemplate("m", Array.Empty<MessageTemplateToken>()), Array.Empty<LogEventProperty>());

    [Fact]
    public void Emit_StoresErrorWithException()
    {
        var store = new CapturingStore();
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" });

        sink.Emit(Event(LogEventLevel.Error, new InvalidOperationException("boom")));

        Assert.Single(store.Logged);
        Assert.Equal("App", store.Logged[0].ApplicationName);
    }

    [Theory]
    [InlineData(LogEventLevel.Information)]
    [InlineData(LogEventLevel.Warning)]
    public void Emit_Ignores_BelowError(LogEventLevel level)
    {
        var store = new CapturingStore();
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" });

        sink.Emit(Event(level, new InvalidOperationException("boom")));

        Assert.Empty(store.Logged);
    }

    [Fact]
    public void Emit_Ignores_ErrorWithoutException()
    {
        var store = new CapturingStore();
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" });

        sink.Emit(Event(LogEventLevel.Error, null));

        Assert.Empty(store.Logged);
    }

    [Fact]
    public void Emit_DoesNotThrow_WhenStoreFails()
    {
        var store = new CapturingStore { Throw = true };
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" });

        // Must not propagate — a logging failure can't break the app.
        sink.Emit(Event(LogEventLevel.Error, new InvalidOperationException("boom")));
    }

    [Fact]
    public void Emit_CapturesRequestBody_FromLogEventProperty()
    {
        var store = new CapturingStore();
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" });
        var props = new[] { new LogEventProperty("RequestBody", new ScalarValue("payload")) };
        var evt = new LogEvent(
            DateTimeOffset.UtcNow, LogEventLevel.Error, new InvalidOperationException("boom"),
            new MessageTemplate("m", Array.Empty<MessageTemplateToken>()), props);

        sink.Emit(evt);

        Assert.Single(store.Logged);
        Assert.Equal("payload", store.Logged[0].RequestBody);
    }

    [Fact]
    public void Emit_Ignores_OperationCanceledException_WhenRequestAborted()
    {
        var store = new CapturingStore();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { RequestAborted = cts.Token } };
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" }, accessor);

        sink.Emit(Event(LogEventLevel.Error, new OperationCanceledException(cts.Token)));

        Assert.Empty(store.Logged);
    }

    [Fact]
    public void Emit_Ignores_TaskCanceledException_WhenRequestAborted()
    {
        var store = new CapturingStore();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { RequestAborted = cts.Token } };
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" }, accessor);

        sink.Emit(Event(LogEventLevel.Error, new TaskCanceledException("aborted")));

        Assert.Empty(store.Logged);
    }

    [Fact]
    public void Emit_Stores_OperationCanceledException_WhenRequestNotAborted()
    {
        var store = new CapturingStore();
        using var cts = new CancellationTokenSource();
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { RequestAborted = cts.Token } };
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" }, accessor);

        sink.Emit(Event(LogEventLevel.Error, new OperationCanceledException("timeout")));

        Assert.Single(store.Logged);
    }

    [Fact]
    public void Emit_Stores_OperationCanceledException_WhenAccessorOrHttpContextIsNull()
    {
        var storeNoAccessor = new CapturingStore();
        var sinkNoAccessor = new ExceptionalSerilogSink(storeNoAccessor, new ExceptionalOptions { ApplicationName = "App" });
        sinkNoAccessor.Emit(Event(LogEventLevel.Error, new OperationCanceledException("timeout")));
        Assert.Single(storeNoAccessor.Logged);

        var storeNullContext = new CapturingStore();
        var accessor = new HttpContextAccessor { HttpContext = null };
        var sinkNullContext = new ExceptionalSerilogSink(storeNullContext, new ExceptionalOptions { ApplicationName = "App" }, accessor);
        sinkNullContext.Emit(Event(LogEventLevel.Error, new OperationCanceledException("timeout")));
        Assert.Single(storeNullContext.Logged);
    }

    [Fact]
    public void Emit_Stores_OtherException_WhenRequestAborted()
    {
        var store = new CapturingStore();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { RequestAborted = cts.Token } };
        var sink = new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "App" }, accessor);

        sink.Emit(Event(LogEventLevel.Error, new InvalidOperationException("boom")));

        Assert.Single(store.Logged);
    }
}

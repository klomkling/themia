using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Themia.AspNetCore.Exceptions;
using Themia.Logging.Abstractions;
using Xunit;

namespace Themia.AspNetCore.Tests;

public sealed class ProblemDetailsMiddlewareMaskingTests
{
    private const string Pii = "somchai@example.com";

    private static async Task<Exception?> LoggedFor(Exception toThrow, bool includeDetail)
    {
        var services = new ServiceCollection();
        services.Configure<ExceptionLogDetailOptions>(o => o.IncludeExceptionDetail = includeDetail);
        await using var provider = services.BuildServiceProvider();
        var ctx = new DefaultHttpContext { RequestServices = provider };
        ctx.Response.Body = new MemoryStream();
        var logger = new ExceptionCapturingLogger();

        await new ProblemDetailsMiddleware(_ => throw toThrow, logger).InvokeAsync(ctx);

        return logger.Exception;
    }

    public static TheoryData<Exception> Failures() => new()
    {
        new InvalidOperationException($"unhandled {Pii}"),
        new NotFoundException($"user {Pii} not found"),
        new ValidationException("email", $"{Pii} is taken"),
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task The_logged_exception_carries_no_message_by_default(Exception thrown)
    {
        var logged = await LoggedFor(thrown, includeDetail: false);

        var masked = Assert.IsType<MaskedException>(logged);
        Assert.Equal(thrown.GetType().FullName, masked.OriginalTypeName);
        Assert.DoesNotContain(Pii, masked.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task The_opt_in_logs_the_original(Exception thrown)
        => Assert.Same(thrown, await LoggedFor(thrown, includeDetail: true));

    private sealed class ExceptionCapturingLogger : ILogger<ProblemDetailsMiddleware>
    {
        public Exception? Exception { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Exception = exception;
    }
}

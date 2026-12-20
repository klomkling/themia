using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Themia.AspNetCore.Exceptions;
using Themia.Logging.Abstractions;
using Themia.MultiTenancy;
using Themia.MultiTenancy.Abstractions;
using Themia.MultiTenancy.Mediator;
using Xunit;

namespace Themia.MultiTenancy.Mediator.Tests;

/// <summary>A throwing tenant validator is logged without its message unless detail is included.</summary>
public sealed class TenantGuardMaskingTests
{
    private const string Pii = "somchai@example.com";

    private sealed class ExceptionLogger<T> : ILogger<T>
    {
        public List<(string Message, Exception? Exception)> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                Errors.Add((formatter(state, exception), exception));
            }
        }
    }

    private static async Task<(string Message, Exception? Exception)> RunAsync(IOptions<ExceptionLogDetailOptions>? detail)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(authenticationType: "test"));
        var options = Options.Create(new TenantGuardOptions
        {
            TenantValidator = _ => throw new InvalidOperationException($"no tenant for {Pii}"),
        });
        var logger = new ExceptionLogger<TenantGuardBehavior<TestRequest, string>>();
        var behavior = new TenantGuardBehavior<TestRequest, string>(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } },
            new FakeTenantAccessor(new TenantInfo("acme", "acme")),
            options,
            logger,
            detail);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            behavior.HandleAsync(new TestRequest(), _ => Task.FromResult("unused"), CancellationToken.None));

        return Assert.Single(logger.Errors);
    }

    [Fact]
    public async Task HandleAsync_ShouldLogMaskedValidatorException_ByDefault()
    {
        var (message, exception) = await RunAsync(detail: null);

        var masked = Assert.IsType<MaskedException>(exception);
        Assert.Equal(typeof(InvalidOperationException).FullName, masked.OriginalTypeName);
        Assert.DoesNotContain(Pii, message + masked, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandleAsync_ShouldLogRawValidatorException_WhenDetailIsIncluded()
    {
        var (_, exception) = await RunAsync(
            Options.Create(new ExceptionLogDetailOptions { IncludeExceptionDetail = true }));

        Assert.Contains(Pii, Assert.IsType<InvalidOperationException>(exception).Message, StringComparison.Ordinal);
    }
}

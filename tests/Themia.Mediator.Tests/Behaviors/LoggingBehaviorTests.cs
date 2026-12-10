using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Themia.AspNetCore;
using Themia.AspNetCore.Exceptions;
using Themia.AspNetCore.Mapping;
using Themia.Logging.Abstractions;
using Themia.Mediator.Abstractions;
using Themia.Mediator.Behaviors;
using Themia.Mediator.Extensions;
using Themia.Mediator.Pipelines;
using Themia.TestSupport;

namespace Themia.Mediator.Tests.Behaviors;

public sealed class LoggingBehaviorTests
{
    private sealed record Ping : IRequest<string>;

    private sealed class PlanLimitException : Exception;

    private sealed class ThrowingMappableException : Exception, IProblemMappable
    {
        public ProblemMapping ToProblemMapping() => throw new InvalidOperationException("mapper bug");
    }

    private static IExceptionLogLevel AspNetCoreLevels()
    {
        var services = new ServiceCollection();
        services.AddThemiaProblemMapping<PlanLimitException>(_ => new ProblemMapping(402));
        return services.BuildServiceProvider().GetRequiredService<IExceptionLogLevel>();
    }

    private static Task<IReadOnlyList<(LogLevel Level, string Message)>> Run(Exception thrown)
        => Run(thrown, new LoggingBehavior<Ping, string>(Logger(out var logger), AspNetCoreLevels()), logger);

    private static RecordingLogger<LoggingBehavior<Ping, string>> Logger(
        out RecordingLogger<LoggingBehavior<Ping, string>> logger)
        => logger = new RecordingLogger<LoggingBehavior<Ping, string>>();

    private static async Task<IReadOnlyList<(LogLevel Level, string Message)>> Run(
        Exception thrown,
        LoggingBehavior<Ping, string> behavior,
        RecordingLogger<LoggingBehavior<Ping, string>> logger)
    {
        var caught = await Assert.ThrowsAnyAsync<Exception>(
            () => behavior.HandleAsync(new Ping(), _ => throw thrown, CancellationToken.None));

        Assert.Same(thrown, caught);
        return logger.Entries;
    }

    [Fact]
    public async Task HandleAsync_logs_a_client_error_as_error_without_a_log_level_registration()
    {
        var logger = new RecordingLogger<LoggingBehavior<Ping, string>>();

        var entries = await Run(new NotFoundException("x"), new LoggingBehavior<Ping, string>(logger), logger);

        Assert.Contains(entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task HandleAsync_logs_a_themia_client_error_as_warning()
    {
        var entries = await Run(new NotFoundException("x"));

        Assert.Contains(entries, e => e.Level == LogLevel.Warning);
        Assert.DoesNotContain(entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task HandleAsync_logs_an_unmapped_exception_as_error()
    {
        var entries = await Run(new InvalidOperationException("x"));

        Assert.Contains(entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task HandleAsync_rethrows_the_original_when_the_mapper_throws()
    {
        var entries = await Run(new ThrowingMappableException());

        Assert.Contains(entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task HandleAsync_logs_cancellation_as_warning()
    {
        var entries = await Run(new OperationCanceledException());

        Assert.DoesNotContain(entries, e => e.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_registered_mapping_reaches_the_behavior_in_either_registration_order(bool mappingFirst)
    {
        var logs = new RecordingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logs));
        void Map() => services.AddThemiaProblemMapping<PlanLimitException>(_ => new ProblemMapping(402));
        if (mappingFirst) Map();
        services.AddApplicationMediator();
        if (!mappingFirst) Map();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var behavior = scope.ServiceProvider.GetServices<IPipelineBehavior<Ping, string>>()
            .OfType<LoggingBehavior<Ping, string>>()
            .Single();

        await Assert.ThrowsAsync<PlanLimitException>(
            () => behavior.HandleAsync(new Ping(), _ => throw new PlanLimitException(), CancellationToken.None));

        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning);
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task The_behavior_resolves_and_logs_error_when_the_app_registers_no_mapping()
    {
        var logs = new RecordingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logs));
        services.AddApplicationMediator();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var behavior = scope.ServiceProvider.GetServices<IPipelineBehavior<Ping, string>>()
            .OfType<LoggingBehavior<Ping, string>>()
            .Single();

        await Assert.ThrowsAsync<NotFoundException>(
            () => behavior.HandleAsync(new Ping(), _ => throw new NotFoundException("x"), CancellationToken.None));

        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Error);
    }
}

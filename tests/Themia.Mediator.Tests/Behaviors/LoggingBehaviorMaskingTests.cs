using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Themia.Exceptional;
using Themia.Exceptional.Serilog;
using Themia.Logging.Abstractions;
using Themia.Mediator.Abstractions;
using Themia.Mediator.Behaviors;
using Themia.Mediator.Extensions;
using Themia.Mediator.Pipelines;

namespace Themia.Mediator.Tests.Behaviors;

public sealed class LoggingBehaviorMaskingTests
{
    private const string Pii = "somchai@example.com";

    private sealed record Ping : IRequest<string>;

    private static Exception Failure()
    {
        try
        {
            try
            {
                throw new ArgumentException($"duplicate key ({Pii})");
            }
            catch (ArgumentException inner)
            {
                var outer = new InvalidOperationException($"save failed for {Pii}", inner);
                outer.Data["email"] = Pii;
                throw outer;
            }
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }
    }

    private static async Task<List<ExceptionEntry>> RunIntoExceptionalSink(Exception thrown, Action<IServiceCollection>? configure = null)
    {
        var store = new CapturingStore();
        using var serilog = new LoggerConfiguration()
            .WriteTo.Sink(new ExceptionalSerilogSink(store, new ExceptionalOptions { ApplicationName = "test" }))
            .CreateLogger();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddSerilog(serilog));
        services.AddApplicationMediator();
        configure?.Invoke(services);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var behavior = scope.ServiceProvider.GetServices<IPipelineBehavior<Ping, string>>()
            .OfType<LoggingBehavior<Ping, string>>()
            .Single();

        var caught = await Assert.ThrowsAnyAsync<Exception>(
            () => behavior.HandleAsync(new Ping(), _ => throw thrown, CancellationToken.None));

        Assert.Same(thrown, caught);
        return store.Entries;
    }

    [Fact]
    public async Task A_failing_command_reaches_the_exception_store_without_the_message_or_data()
    {
        var thrown = Failure();

        var entry = Assert.Single(await RunIntoExceptionalSink(thrown));

        Assert.Equal(typeof(InvalidOperationException).FullName, entry.Type);
        Assert.Contains(nameof(Failure), entry.Detail);
        Assert.Contains(typeof(ArgumentException).FullName!, entry.Detail);
        Assert.DoesNotContain(Pii, entry.Message + entry.Detail);
    }

    [Fact]
    public void A_masked_exception_groups_with_the_one_it_stands_in_for()
    {
        var thrown = Failure();

        Assert.Equal(
            ExceptionEntryFactory.FromException(thrown, "test").ErrorHash,
            ExceptionEntryFactory.FromException(MaskedException.From(thrown), "test").ErrorHash);
    }

    [Fact]
    public async Task The_opt_in_logs_the_original_exception_with_no_level_mapping_registered()
    {
        var entry = Assert.Single(await RunIntoExceptionalSink(
            Failure(),
            services => services.Configure<ExceptionLogDetailOptions>(o => o.IncludeExceptionDetail = true)));

        Assert.Contains(Pii, entry.Message);
    }

    private sealed class CapturingStore : IExceptionStore
    {
        public List<ExceptionEntry> Entries { get; } = [];

        public Task LogAsync(ExceptionEntry entry, CancellationToken cancellationToken = default)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task<ExceptionEntry?> GetAsync(Guid guid, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResult<ExceptionEntry>> ListAsync(ExceptionFilter filter, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<int> CountAsync(ExceptionFilter filter, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ProtectAsync(Guid guid, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(Guid guid, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> HardDeleteAsync(Guid guid, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<int> PurgeAsync(DateTime olderThanUtc, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}

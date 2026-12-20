using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;
using Themia.Caching;
using Themia.Logging;
using Themia.Logging.Abstractions;
using Themia.Mediator.Abstractions;
using Themia.Mediator.Attributes;
using Themia.Mediator.Behaviors;
using Themia.Mediator.Configuration;
using Themia.Mediator.Infrastructure;

namespace Themia.Mediator.Tests.Caching;

/// <summary>Caching warnings carry neither the exception message nor the request data inside a cache key.</summary>
public sealed class CachingLogMaskingTests
{
    private const string Pii = "somchai@example.com";

    [Cacheable(AbsoluteExpirationSeconds = 300)]
    public sealed record FindCustomer(string Email) : IRequest<string>;

    private sealed class ThrowingSerializer : ISerializationProvider
    {
        public byte[] Serialize<T>(T value) => throw new InvalidOperationException($"cannot store {Pii}");

        public T? Deserialize<T>(byte[] data) => default;
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((formatter(state, exception), exception));
    }

    private sealed class Sink : ILogEventSink
    {
        public LogEvent? Last { get; private set; }

        public void Emit(LogEvent logEvent) => Last = logEvent;
    }

    private static MemoryCacheProvider Cache() =>
        new(new MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()), new ThrowingSerializer());

    private static IOptions<ExceptionLogDetailOptions> Detail(bool include) =>
        Options.Create(new ExceptionLogDetailOptions { IncludeExceptionDetail = include });

    private static async Task<(string CacheKeyProperty, CapturingLogger<CachingBehavior<FindCustomer, string>> Behavior,
        CapturingLogger<CacheKeyIndex> Index)> RunAsync(IOptions<ExceptionLogDetailOptions>? detail)
    {
        var cache = Cache();
        var behaviorLogger = new CapturingLogger<CachingBehavior<FindCustomer, string>>();
        var indexLogger = new CapturingLogger<CacheKeyIndex>();
        var index = new CacheKeyIndex(cache, indexLogger, new InMemoryDistributedLockProvider(), detail);
        var behavior = new CachingBehavior<FindCustomer, string>(
            behaviorLogger, cache, new DefaultCacheKeyFactory(), new AttributeCacheMetadataProvider(), index,
            Options.Create(new MediatorCachingOptions()), detail);
        var sink = new Sink();
        using var serilog = new Serilog.LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(sink).CreateLogger();

        await behavior.HandleAsync(
            new FindCustomer(Pii),
            _ =>
            {
                serilog.Information("inside handler");
                return Task.FromResult("ok");
            },
            CancellationToken.None);
        await index.TrackAsync($"t:_:{Pii}", typeof(FindCustomer), null, null);

        return (sink.Last!.Properties["CacheKey"].ToString(), behaviorLogger, indexLogger);
    }

    [Fact]
    public async Task HandleAsync_ShouldLogNoRequestData_ByDefault()
    {
        var (property, behavior, index) = await RunAsync(detail: null);

        var entries = behavior.Entries.Concat(index.Entries).ToList();
        Assert.DoesNotContain(Pii, property, StringComparison.Ordinal);
        Assert.All(entries, e => Assert.DoesNotContain(Pii, e.Message + e.Exception, StringComparison.Ordinal));
        Assert.All(entries.Where(e => e.Exception is not null), e => Assert.IsType<MaskedException>(e.Exception));
        Assert.Contains(index.Entries, e => e.Message.Contains("hmac:", StringComparison.Ordinal));
        var unkeyed = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"t:_:{Pii}")))[..16];
        Assert.All(entries, e => Assert.DoesNotContain(unkeyed, e.Message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task HandleAsync_ShouldLogKeyAndException_WhenDetailIsIncluded()
    {
        var (property, _, index) = await RunAsync(Detail(include: true));

        Assert.Contains(Pii, property, StringComparison.Ordinal);
        Assert.Contains(index.Entries, e => e.Message.Contains(Pii, StringComparison.Ordinal)
            && e.Exception is InvalidOperationException);
    }
}

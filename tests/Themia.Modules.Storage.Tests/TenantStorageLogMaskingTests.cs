using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Paging;
using Themia.Framework.Data.Abstractions.Repositories;
using Themia.Framework.Data.Abstractions.Specifications;
using Themia.Framework.Data.Abstractions.UnitOfWork;
using Themia.Logging.Abstractions;
using Themia.Modules.Storage.Entities;
using Themia.Modules.Storage.Scanning;
using Themia.Modules.Storage.Validation;
using Themia.Storage;
using Xunit;

namespace Themia.Modules.Storage.Tests;

/// <summary>
/// Blob keys are caller-chosen and storage errors echo them, so <see cref="TenantStorage"/> logs the object id and a
/// masked exception unless detail is included.
/// </summary>
public sealed class TenantStorageLogMaskingTests
{
    private const string Key = "invoices/somchai@example.com.pdf";

    public enum Site { Compensation, DeleteBlob, PurgeCdn, OverQuotaDelete }

    [Theory]
    [InlineData(Site.Compensation)]
    [InlineData(Site.DeleteBlob)]
    [InlineData(Site.PurgeCdn)]
    [InlineData(Site.OverQuotaDelete)]
    public async Task Log_ShouldCarryObjectIdButNoKeyOrExceptionMessage_ByDefault(Site site)
    {
        var (entry, objectId) = await RunAsync(site, detail: null);

        Assert.IsType<MaskedException>(entry.Exception);
        Assert.DoesNotContain(Key, entry.Message + entry.Exception, StringComparison.Ordinal);
        Assert.Equal(objectId, entry.Properties["ObjectId"]);
        Assert.Equal("(masked)", entry.Properties["Key"]);
    }

    [Theory]
    [InlineData(Site.Compensation)]
    [InlineData(Site.DeleteBlob)]
    [InlineData(Site.PurgeCdn)]
    [InlineData(Site.OverQuotaDelete)]
    public async Task Log_ShouldCarryRawKeyAndException_WhenDetailIsIncluded(Site site)
    {
        var (entry, objectId) = await RunAsync(
            site, Options.Create(new ExceptionLogDetailOptions { IncludeExceptionDetail = true }));

        Assert.Contains(Key, entry.Exception!.Message, StringComparison.Ordinal);
        Assert.Equal(objectId, entry.Properties["ObjectId"]);
        Assert.Equal(Key, entry.Properties["Key"]);
    }

    private static async Task<(Entry Entry, Guid ObjectId)> RunAsync(Site site, IOptions<ExceptionLogDetailOptions>? detail)
    {
        var fakes = new Fakes(site);
        var options = new StorageModuleOptions { DefaultTenantQuotaBytes = 100 };
        var logger = new CapturingLogger();
        var storage = new TenantStorage(
            fakes, fakes, fakes, fakes, fakes, new NullFileScanner(), options, TimeProvider.System, logger, detail);

        switch (site)
        {
            case Site.Compensation:
                await Assert.ThrowsAsync<AggregateException>(() => storage.PutAsync(
                    Key, new MemoryStream([1]), new StoragePutOptions { ContentType = "application/pdf" }));
                break;
            case Site.DeleteBlob:
            case Site.PurgeCdn:
                fakes.Seed(committed: true);
                await storage.DeleteAsync(Key);
                break;
            default:
                fakes.Seed(committed: false);
                await Assert.ThrowsAsync<StorageQuotaExceededException>(() => storage.CompleteUploadAsync(Key));
                break;
        }

        return (Assert.Single(logger.Entries), fakes.Row!.Id);
    }

    private sealed record Entry(string Message, Exception? Exception, IReadOnlyDictionary<string, object?> Properties);

    private sealed class CapturingLogger : ILogger<TenantStorage>
    {
        public List<Entry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var properties = ((IReadOnlyList<KeyValuePair<string, object?>>)state!).ToDictionary(p => p.Key, p => p.Value);
            Entries.Add(new Entry(formatter(state, exception), exception, properties));
        }
    }

    /// <summary>One row, one blob backend that fails the way the site under test needs.</summary>
    private sealed class Fakes(Site site)
        : IStorageProvider, IRepository<StorageObject, Guid>, IUnitOfWork, ITenantContext, IFileValidator
    {
        private bool blobWriteFailed;

        public StorageObject? Row { get; private set; }

        public TenantId? CurrentTenantId => null;

        public string? Source => null;

        public void Seed(bool committed)
        {
            Row = new StorageObject
            {
                Key = Key,
                ContentType = "application/pdf",
                SizeBytes = 1,
                CommittedAt = committed ? DateTimeOffset.UtcNow : null,
            };
            Row.SetId(Guid.CreateVersion7());
        }

        private static IOException Failure() => new($"backend refused '{Key}'");

        public Task<StorageObjectInfo> PutAsync(string key, Stream content, StoragePutOptions options, CancellationToken cancellationToken = default)
        {
            blobWriteFailed = true;
            throw Failure();
        }

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
            throw (site == Site.PurgeCdn
                ? new CdnPurgeException(new Uri("https://cdn.test/blob"), $"purge failed for '{Key}'")
                : Failure());

        public Task<StorageObjectInfo?> StatAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<StorageObjectInfo?>(new StorageObjectInfo(key, 1000, "application/pdf", null));

        public Task<StorageReadResult?> GetAsync(string key, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Uri> GetPresignedUrlAsync(string key, PresignedUrlRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Uri GetPublicUrl(string key) => throw new NotSupportedException();

        public Task<StorageObject?> FirstOrDefaultAsync(ISpecification<StorageObject> specification, CancellationToken cancellationToken = default) =>
            Task.FromResult(Row);

        public Task<IReadOnlyList<StorageObject>> ListAsync(ISpecification<StorageObject> specification, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StorageObject>>(Row is null ? [] : [Row]);

        public Task AddAsync(StorageObject entity, CancellationToken cancellationToken = default)
        {
            Row = entity;
            return Task.CompletedTask;
        }

        public void Update(StorageObject entity) { }
        public Task<int> UpdateWhereAsync(ISpecification<StorageObject> specification, Action<IBulkUpdateSetters<StorageObject>> setters, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Remove(StorageObject entity) { }
        public Task<StorageObject?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<long> CountAsync(ISpecification<StorageObject> specification, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> AnyAsync(ISpecification<StorageObject> specification, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PagedResult<StorageObject>> PageAsync(ISpecification<StorageObject> specification, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            blobWriteFailed ? throw Failure() : Task.FromResult(1);

        public Task<ITransactionScope> BeginTransactionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default) =>
            work(cancellationToken);

        public FileValidationResult Validate(string key, string contentType, long sizeBytes, Stream? content) =>
            FileValidationResult.Valid;
    }
}

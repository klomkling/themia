using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Themia.Framework.Core.Abstractions.Tenancy;
using Themia.Framework.Data.Abstractions.Repositories;
using Themia.Framework.Data.Abstractions.UnitOfWork;
using Themia.Logging.Abstractions;
using Themia.Modules.Storage.Entities;
using Themia.Modules.Storage.Scanning;
using Themia.Modules.Storage.Specifications;
using Themia.Modules.Storage.Validation;
using Themia.Storage;

namespace Themia.Modules.Storage;

/// <summary>Default <see cref="ITenantStorage"/>. Prefixes every key with the ambient tenant
/// (<see cref="StorageScope"/>), validates + scans uploads, enforces per-tenant quota transactionally
/// (metadata-first), and stores the blob via the configured <see cref="IStorageProvider"/>.</summary>
public sealed class TenantStorage : ITenantStorage
{
    private readonly IStorageProvider provider;
    private readonly IRepository<StorageObject, Guid> objects;
    private readonly IUnitOfWork unitOfWork;
    private readonly ITenantContext tenantContext;
    private readonly IFileValidator validator;
    private readonly IFileScanner scanner;
    private readonly StorageModuleOptions options;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<TenantStorage> logger;
    private readonly bool includeDetail;

    /// <summary>Creates the service.</summary>
    /// <param name="provider">The storage backend.</param>
    /// <param name="objects">The metadata repository.</param>
    /// <param name="unitOfWork">The unit of work.</param>
    /// <param name="tenantContext">The ambient tenant context.</param>
    /// <param name="validator">The upload validator.</param>
    /// <param name="scanner">The upload scanner.</param>
    /// <param name="options">The module options.</param>
    /// <param name="timeProvider">The time source for commit timestamps.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="detail">Whether logs carry the original exception and the blob key; masked when null.</param>
    public TenantStorage(
        IStorageProvider provider,
        IRepository<StorageObject, Guid> objects,
        IUnitOfWork unitOfWork,
        ITenantContext tenantContext,
        IFileValidator validator,
        IFileScanner scanner,
        StorageModuleOptions options,
        TimeProvider timeProvider,
        ILogger<TenantStorage> logger,
        IOptions<ExceptionLogDetailOptions>? detail = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(scanner);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        this.provider = provider;
        includeDetail = detail?.Value.IncludeExceptionDetail == true;
        this.objects = objects;
        this.unitOfWork = unitOfWork;
        this.tenantContext = tenantContext;
        this.validator = validator;
        this.scanner = scanner;
        this.options = options;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    /// <inheritdoc />
    public async Task<StoredObject> PutAsync(string key, Stream content, StoragePutOptions putOptions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        // Visibility is immutable: it selects the container, and no operation moves bytes between
        // containers. Re-putting at a different visibility would either orphan the old blob (write to the
        // new container) or silently ignore the caller (write to the old one). Reject it instead.
        var existing = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: false), cancellationToken).ConfigureAwait(false);
        if (existing is not null && InScope(existing) && existing.Visibility != putOptions.Visibility)
        {
            throw new StorageValidationException(
                $"Object '{key}' already exists with visibility {existing.Visibility}; visibility is immutable. " +
                "Delete the object and re-upload it to change where it lives.");
        }

        var physicalKey = StorageScope.PhysicalKey(tenantContext.CurrentTenantId, key, putOptions.Visibility);

        // Buffer + measure with a hard cap so the size limit holds even for a non-seekable stream
        // (server-proxied uploads are for small files; large uploads use a presigned PUT).
        var buffer = await BufferWithCapAsync(content, options.MaxObjectSizeBytes, cancellationToken).ConfigureAwait(false);
        var size = buffer.Length;

        // BufferWithCapAsync leaves the buffer at position 0; pass it so a future content-sniffing
        // validator can inspect the bytes (the default validator ignores it). Reset to 0 afterward so
        // the scan/store below read from the start.
        var validation = validator.Validate(key, putOptions.ContentType, size, buffer);
        buffer.Position = 0;
        if (!validation.IsValid)
        {
            throw new StorageValidationException(validation.Error ?? "Upload failed validation.");
        }

        var scan = await scanner.ScanAsync(buffer, cancellationToken).ConfigureAwait(false);
        buffer.Position = 0;
        if (!scan.IsClean)
        {
            throw new StorageScanException(scan.Threat ?? "Upload failed the virus scan.");
        }

        // Metadata-first: reserve the row (quota-checked) in a transaction, then write the blob. Server-
        // proxied uploads commit inline (the bytes are written in this call), so the row is visible at once.
        var (row, rowWasCreated, priorContentType, priorSize, priorETag) =
            await ReserveAsync(key, putOptions.ContentType, size, commit: true, putOptions.Visibility, cancellationToken).ConfigureAwait(false);

        try
        {
            var info = await provider.PutAsync(physicalKey, buffer, putOptions, cancellationToken).ConfigureAwait(false);
            if (info.ETag is not null)
            {
                row.ETag = info.ETag;
                objects.Update(row);
                await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
#pragma warning disable THEMIA101 // Deliberate: only the nested compensation catch logs (a distinct secondary error) before surfacing both via AggregateException; the outer catch itself just rethrows the original.
        catch (Exception primary) when (primary is not OperationCanceledException)
        {
            // Do not compensate on cancellation — the reservation row is left for a future reconcile
            // sweep. Compensation runs in its own try/catch so it can never bury the original error.
            try
            {
                if (rowWasCreated)
                {
                    // Compensate: the reservation row was created this call but the blob write failed —
                    // remove it (soft-delete) so no metadata is left without a blob.
                    objects.Remove(row);
                }
                else
                {
                    // Overwrite case: restore (don't soft-delete) the pre-existing object's prior metadata.
                    // Deleting it would silently lose the user's object whose previous blob is still present.
                    row.ContentType = priorContentType;
                    row.SizeBytes = priorSize;
                    row.ETag = priorETag;
                    objects.Update(row);
                }

                // Compensate with CancellationToken.None: if the request token is cancelled mid-
                // compensation, the cancel must not escape this inner catch (it would replace the
                // original `primary` error and leave the reservation row orphaned). Compensation
                // always runs to completion so `primary` is the exception that surfaces.
                await unitOfWork.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception compensation) when (compensation is not OperationCanceledException)
            {
                logger.LogError(ForLog(compensation), "Storage compensation failed for object {ObjectId} (key {Key}); metadata may diverge from the blob state.", row.Id, ForLog(key));
                throw new AggregateException(primary, compensation);
            }

            throw;
        }
#pragma warning restore THEMIA101

        return new StoredObject(row.Id, row.Key, row.SizeBytes, row.ContentType);
    }

    /// <inheritdoc />
    public async Task<StorageReadResult?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        var row = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: true), cancellationToken).ConfigureAwait(false);
        if (row is null || !InScope(row))
        {
            return null;
        }

        return await provider.GetAsync(StorageScope.PhysicalKey(tenantContext.CurrentTenantId, key, row.Visibility), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        // Cannot use AnyAsync: it can't apply the in-scope check below, so fetch the row and verify scope.
        // committedOnly: a pending presigned reservation (CommittedAt == null) is invisible until completed.
        var row = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: true), cancellationToken).ConfigureAwait(false);
        return row is not null && InScope(row);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        var row = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: true), cancellationToken).ConfigureAwait(false);
        if (row is null || !InScope(row))
        {
            return;
        }

        objects.Remove(row); // soft-delete (StorageObject : ISoftDeletable)
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Best-effort blob delete; a backend failure must not fail the already-committed logical
        // delete. An orphaned blob is swept by a future reconcile sweep.
        var physicalKey = StorageScope.PhysicalKey(tenantContext.CurrentTenantId, key, row.Visibility);
        try
        {
            await provider.DeleteAsync(physicalKey, cancellationToken).ConfigureAwait(false);
        }
        catch (CdnPurgeException ex)
        {
            // The blob IS deleted; only the CDN purge was refused. The edge may keep serving the object, and
            // nothing here retries the purge (the row is already gone), so say that instead of promising a sweep.
            logger.LogWarning(ForLog(ex), "Blob for object {ObjectId} (key {Key}) was deleted but the CDN purge failed; the edge may keep serving it until its cache expires, and nothing retries the purge from here.", row.Id, ForLog(key));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ForLog(ex), "Best-effort blob delete failed for object {ObjectId} (key {Key}); left for a future reconcile sweep.", row.Id, ForLog(key));
        }
    }

    /// <inheritdoc />
// RS0027: the overload with a disposition takes a required token on purpose, so no existing call can bind to it.
#pragma warning disable RS0027
    public Task<Uri> GetDownloadUrlAsync(string key, TimeSpan expiry, CancellationToken cancellationToken = default) =>
        CreateDownloadUrlAsync(key, expiry, null, cancellationToken);
#pragma warning restore RS0027

    /// <inheritdoc />
    public Task<Uri> GetDownloadUrlAsync(string key, TimeSpan expiry, string contentDisposition, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentDisposition);
        return CreateDownloadUrlAsync(key, expiry, contentDisposition, cancellationToken);
    }

    private async Task<Uri> CreateDownloadUrlAsync(string key, TimeSpan expiry, string? contentDisposition, CancellationToken cancellationToken)
    {
        var row = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: true), cancellationToken).ConfigureAwait(false);
        var visibility = row is not null && InScope(row) ? row.Visibility : StorageVisibility.Private;

        return await provider.GetPresignedUrlAsync(
            StorageScope.PhysicalKey(tenantContext.CurrentTenantId, key, visibility),
            new PresignedUrlRequest(PresignedUrlOperation.Get, expiry) { ContentDisposition = contentDisposition },
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Uri> GetUploadUrlAsync(string key, string contentType, long sizeBytes, TimeSpan expiry, StorageVisibility visibility = StorageVisibility.Private, CancellationToken cancellationToken = default)
    {
        // Presigned upload: only the declared metadata is known here, no bytes to sniff.
        var validation = validator.Validate(key, contentType, sizeBytes, content: null);
        if (!validation.IsValid)
        {
            throw new StorageValidationException(validation.Error ?? "Upload failed validation.");
        }

        // Visibility is immutable (same rule as PutAsync): a presigned upload at a different visibility than
        // an existing object would mint a PUT into the other container, orphaning bytes and leaving the row
        // pointing at the wrong one. Reject it here rather than let CompleteUploadAsync silently diverge.
        var existing = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: false), cancellationToken).ConfigureAwait(false);
        if (existing is not null && InScope(existing) && existing.Visibility != visibility)
        {
            throw new StorageValidationException(
                $"Object '{key}' already exists with visibility {existing.Visibility}; visibility is immutable. " +
                "Delete the object and re-upload it to change where it lives.");
        }

        // Reserve a quota-counted but PENDING metadata row up front (declared size is authoritative for
        // the reservation; CommittedAt stays null so the row is invisible to reads until CompleteUploadAsync
        // confirms it). The bytes are written by the subsequent presigned PUT; nothing here writes a blob.
        await ReserveAsync(key, contentType, sizeBytes, commit: false, visibility, cancellationToken).ConfigureAwait(false);

        return await provider.GetPresignedUrlAsync(
            StorageScope.PhysicalKey(tenantContext.CurrentTenantId, key, visibility),
            new PresignedUrlRequest(PresignedUrlOperation.Put, expiry, contentType),
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Uri> GetPublicUrlAsync(string key, CancellationToken cancellationToken = default)
    {
        var row = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: true), cancellationToken).ConfigureAwait(false);
        if (row is null || !InScope(row))
        {
            throw new StorageNotPublicException($"Object '{key}' does not exist; asking for the public URL of a missing object is a caller bug.");
        }

        if (row.Visibility != StorageVisibility.Public)
        {
            throw new StorageNotPublicException($"Object '{key}' is private and has no public URL. Visibility is chosen at write time and is immutable.");
        }

        return provider.GetPublicUrl(StorageScope.PhysicalKey(tenantContext.CurrentTenantId, key, StorageVisibility.Public));
    }

    /// <inheritdoc />
    public async Task<StoredObject> CompleteUploadAsync(string key, CancellationToken cancellationToken = default)
    {
        var pending = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: false), cancellationToken).ConfigureAwait(false);
        if (pending is null || !InScope(pending))
        {
            throw new StorageValidationException($"No reservation to complete for key '{key}'.");
        }

        var physicalKey = StorageScope.PhysicalKey(tenantContext.CurrentTenantId, key, pending.Visibility);

        // Stat the actually-stored bytes; absent means the client never uploaded (nothing to complete).
        var stat = await provider.StatAsync(physicalKey, cancellationToken).ConfigureAwait(false);
        if (stat is null)
        {
            throw new StorageValidationException($"No uploaded object found for key '{key}' to complete.");
        }

        var actualSize = stat.Length;

        StoredObject result = null!;
        var completion = unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            // committedOnly: false — the reservation is still pending here; load it to reconcile.
            var existingRow = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: false), ct).ConfigureAwait(false);
            var row = existingRow is not null && InScope(existingRow) ? existingRow : null;
            if (row is null)
            {
                throw new StorageValidationException($"No reservation to complete for key '{key}'.");
            }

            // Enforce the size cap (and any other rules) against the ACTUAL stored bytes, not the
            // declared size, so a client cannot under-declare to bypass the cap.
            var validation = validator.Validate(key, row.ContentType, actualSize, content: null);
            if (!validation.IsValid)
            {
                throw new StorageValidationException(validation.Error ?? "Upload failed validation.");
            }

            // Reconcile quota to the actual size: swap this row's reserved size for the actual size.
            var all = await objects.ListAsync(new AllStorageObjectsSpec(tenantContext.CurrentTenantId), ct).ConfigureAwait(false);
            var usage = all.Where(InScope).Sum(o => o.SizeBytes) - row.SizeBytes + actualSize;
            if (usage > options.DefaultTenantQuotaBytes)
            {
                // The actual upload overruns the quota: discard the reservation row, then surface the quota
                // error. The orphaned blob is discarded after this transaction ends (below): deleting it is an
                // external call, and a decorated provider may also purge a CDN over HTTP.
                objects.Remove(row);
                await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
                throw new StorageQuotaExceededException(
                    $"Completing '{key}' ({actualSize} bytes) would exceed the tenant quota of {options.DefaultTenantQuotaBytes} bytes.");
            }

            row.SizeBytes = actualSize;
            row.ETag = stat.ETag;
            row.CommittedAt = timeProvider.GetUtcNow();
            objects.Update(row);
            await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);

            result = new StoredObject(row.Id, row.Key, row.SizeBytes, row.ContentType);
        }, cancellationToken);

        try
        {
            await completion.ConfigureAwait(false);
        }
        catch (StorageQuotaExceededException)
        {
            // The transaction has ended (rolled back), so no database transaction is open for this external call.
            // Best-effort: an upload that overran the quota leaves an orphaned blob; failing to delete it must not
            // replace the quota error the caller is about to get.
            try
            {
                await provider.DeleteAsync(physicalKey, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ForLog(ex), "Best-effort blob delete of an over-quota upload failed for object {ObjectId} (key {Key}); left for a future reconcile sweep.", pending.Id, ForLog(key));
            }

            throw;
        }

        return result;
    }

    // Reserves (creates or overwrites) the quota-counted metadata row for a key in a transaction.
    // When commit is true the row is marked committed (visible) inline; when false it is left PENDING
    // (CommittedAt unchanged: null on a new row, untouched on an existing one) so a presigned re-upload
    // never hides an already-committed object. Returns the row plus the prior in-scope state so a caller
    // writing a blob afterwards can compensate (restore an overwrite / remove a new reservation) if that
    // write fails.
    private async Task<(StorageObject Row, bool WasCreated, string PriorContentType, long PriorSize, string? PriorETag)> ReserveAsync(
        string key, string contentType, long size, bool commit, StorageVisibility visibility, CancellationToken cancellationToken)
    {
        StorageObject row = null!;
        var rowWasCreated = false;
        var priorContentType = string.Empty;
        long priorSize = 0;
        string? priorETag = null;
        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            // committedOnly: false — a pending reservation must be visible here so a re-reserve updates it
            // (rather than inserting a duplicate that hits the (tenant_id, key) unique constraint).
            var existingRow = await objects.FirstOrDefaultAsync(new StorageObjectByKeySpec(key, tenantContext.CurrentTenantId, committedOnly: false), ct).ConfigureAwait(false);
            var existing = existingRow is not null && InScope(existingRow) ? existingRow : null;
            var existingSize = existing?.SizeBytes ?? 0;
            var all = await objects.ListAsync(new AllStorageObjectsSpec(tenantContext.CurrentTenantId), ct).ConfigureAwait(false);
            // Sum only this scope's own rows (and subtract the in-scope existing row, captured above).
            // See InScope: EF's IncludeGlobalRecordsForTenants defaults true so the ambient filter
            // can leak platform (tenant_id IS NULL) rows into a tenant query; storage objects are
            // strictly tenant-owned, so platform bytes must never count against a tenant's quota.
            var usage = all.Where(InScope).Sum(o => o.SizeBytes) - existingSize;
            if (usage + size > options.DefaultTenantQuotaBytes)
            {
                throw new StorageQuotaExceededException(
                    $"Storing '{key}' ({size} bytes) would exceed the tenant quota of {options.DefaultTenantQuotaBytes} bytes.");
            }

            if (existing is null)
            {
                rowWasCreated = true;
                row = new StorageObject
                {
                    Key = key,
                    ContentType = contentType,
                    SizeBytes = size,
                    CommittedAt = commit ? timeProvider.GetUtcNow() : null,
                    Visibility = visibility,
                };
                row.SetId(Guid.CreateVersion7());
                await objects.AddAsync(row, ct).ConfigureAwait(false);
            }
            else
            {
                // Capture the prior metadata so a failed blob write can be rolled back without
                // soft-deleting the user's pre-existing object (whose old blob is still present).
                priorContentType = existing.ContentType;
                priorSize = existing.SizeBytes;
                priorETag = existing.ETag;
                existing.ContentType = contentType;
                existing.SizeBytes = size;
                // Commit inline (server-proxied) marks it visible; a pending presigned re-reservation
                // leaves CommittedAt unchanged so an already-committed object is never hidden mid-upload.
                if (commit)
                {
                    existing.CommittedAt = timeProvider.GetUtcNow();
                }

                objects.Update(existing);
                row = existing;
            }

            await unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);

        return (row, rowWasCreated, priorContentType, priorSize, priorETag);
    }

    private static async Task<MemoryStream> BufferWithCapAsync(Stream source, long cap, CancellationToken cancellationToken)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > cap)
            {
                throw new StorageValidationException($"Object exceeds the maximum size of {cap} bytes.");
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        return buffer;
    }

    // Strict scope match: a tenant scope sees only its own rows, a platform scope (CurrentTenantId == null)
    // only platform rows. Needed because EF's ThemiaDbContext.IncludeGlobalRecordsForTenants defaults true
    // (a tenant query also returns tenant_id IS NULL rows) while Dapper defaults it false — so the ambient
    // filter alone diverges. Storage objects are strictly tenant-owned, so we enforce parity here.
    private Exception ForLog(Exception exception) => includeDetail ? exception : MaskedException.From(exception);

    // Blob keys are caller-chosen and may hold file names or addresses; the object id finds the row instead.
    private string ForLog(string key) => includeDetail ? key : "(masked)";

    private bool InScope(StorageObject row) =>
        EqualityComparer<TenantId?>.Default.Equals(row.TenantId, tenantContext.CurrentTenantId);
}

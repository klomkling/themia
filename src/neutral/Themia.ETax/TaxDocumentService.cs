using System.Data.Common;
using Microsoft.Extensions.Logging;

namespace Themia.ETax;

/// <summary>
/// Issues documents inside the caller's transaction, renders copies, and requeues failed ones. Logs ids, kinds,
/// states and codes only; snapshot contents (names, tax ids, addresses) never reach a log or an exception message.
/// </summary>
public sealed class TaxDocumentService
{
    private const string PendingNumber = "PENDING";

    private readonly ITaxDocumentStore _store;
    private readonly ITaxDocumentNumberSource _numbers;
    private readonly ITaxDocumentPdfRenderer _renderer;
    private readonly TaxDocumentValidationOptions _validation;
    private readonly ITaxDocumentLogoSource _logos;
    private readonly TaxDocumentTemplateOptions _templates;
    private readonly ITaxDocumentTemplateCatalog _catalog;
    private readonly TimeProvider _clock;
    private readonly ILogger<TaxDocumentService> _logger;

    private const int MaxStoredTemplateVersionLength = 10;

    private static readonly (TaxDocumentKind Kind, TaxDocumentForm Form)[] IssuablePairs =
    [
        (TaxDocumentKind.TaxInvoiceReceipt, TaxDocumentForm.Full),
        (TaxDocumentKind.TaxInvoiceReceipt, TaxDocumentForm.Abbreviated),
        (TaxDocumentKind.CreditNote, TaxDocumentForm.Full),
        (TaxDocumentKind.DebitNote, TaxDocumentForm.Full),
    ];

    /// <summary>Creates the service.</summary>
    /// <param name="store">The app's store.</param>
    /// <param name="numbers">The gapless number source.</param>
    /// <param name="renderer">Renders copies.</param>
    /// <param name="validation">Validation options for new input.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">The logger.</param>
    public TaxDocumentService(
        ITaxDocumentStore store,
        ITaxDocumentNumberSource numbers,
        ITaxDocumentPdfRenderer renderer,
        TaxDocumentValidationOptions validation,
        TimeProvider clock,
        ILogger<TaxDocumentService> logger)
        : this(store, numbers, renderer, validation, new TaxDocumentTemplateOptions(), clock, logger)
    {
    }

    /// <summary>Creates the service.</summary>
    /// <param name="store">The app's store.</param>
    /// <param name="numbers">The gapless number source.</param>
    /// <param name="renderer">Renders copies.</param>
    /// <param name="validation">Validation options for new input.</param>
    /// <param name="templates">The adopter's template options; the service reads <see cref="TaxDocumentTemplateOptions.TemplateVersion"/> for new documents, and <see cref="TaxDocumentTemplateOptions.Logo"/> as the one logo of every seller.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">The logger.</param>
    public TaxDocumentService(
        ITaxDocumentStore store,
        ITaxDocumentNumberSource numbers,
        ITaxDocumentPdfRenderer renderer,
        TaxDocumentValidationOptions validation,
        TaxDocumentTemplateOptions templates,
        TimeProvider clock,
        ILogger<TaxDocumentService> logger)
        : this(store, numbers, renderer, validation, templates, new OptionsTaxDocumentLogoSource(templates ?? throw new ArgumentNullException(nameof(templates))), clock, logger)
    {
    }

    /// <summary>Creates the service.</summary>
    /// <param name="store">The app's store.</param>
    /// <param name="numbers">The gapless number source.</param>
    /// <param name="renderer">Renders copies.</param>
    /// <param name="validation">Validation options for new input.</param>
    /// <param name="templates">The adopter's template options; the service reads <see cref="TaxDocumentTemplateOptions.TemplateVersion"/> for new documents.</param>
    /// <param name="logos">Where a new document of a paged template gets its seller's logo.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">The logger.</param>
    public TaxDocumentService(
        ITaxDocumentStore store,
        ITaxDocumentNumberSource numbers,
        ITaxDocumentPdfRenderer renderer,
        TaxDocumentValidationOptions validation,
        TaxDocumentTemplateOptions templates,
        ITaxDocumentLogoSource logos,
        TimeProvider clock,
        ILogger<TaxDocumentService> logger)
        : this(store, numbers, renderer, validation, templates, logos, new LegacyTaxDocumentTemplateCatalog(), clock, logger)
    {
    }

    /// <summary>Creates the service.</summary>
    /// <param name="store">The app's store.</param>
    /// <param name="numbers">The gapless number source.</param>
    /// <param name="renderer">Renders copies.</param>
    /// <param name="validation">Validation options for new input.</param>
    /// <param name="templates">The adopter's template options; the service reads <see cref="TaxDocumentTemplateOptions.TemplateVersion"/> for new documents.</param>
    /// <param name="logos">Where a new document of a template with a logo slot gets its seller's logo.</param>
    /// <param name="catalog">What each stored template version prints; the version stamped on a document comes from it, per kind.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">The logger.</param>
    /// <exception cref="InvalidOperationException">The configured version is not issuable as every kind, or <paramref name="renderer"/> cannot print one of the stored versions.</exception>
    public TaxDocumentService(
        ITaxDocumentStore store,
        ITaxDocumentNumberSource numbers,
        ITaxDocumentPdfRenderer renderer,
        TaxDocumentValidationOptions validation,
        TaxDocumentTemplateOptions templates,
        ITaxDocumentLogoSource logos,
        ITaxDocumentTemplateCatalog catalog,
        TimeProvider clock,
        ILogger<TaxDocumentService> logger)
    {
        ArgumentNullException.ThrowIfNull(templates);
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        templates.Validate(_catalog);
        _templates = templates;
        _logos = logos ?? throw new ArgumentNullException(nameof(logos));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        foreach (var (kind, form) in IssuablePairs)
        {
            var stored = _templates.StoredVersionOf(_catalog, kind, form);
            if (stored.Length > MaxStoredTemplateVersionLength)
                throw new InvalidOperationException($"Template version '{stored}' ({kind}, {form}) is {stored.Length} characters; the stored column holds at most {MaxStoredTemplateVersionLength}.");
            if (!_catalog.IsSupported(stored) || !_renderer.Supports(stored))
                throw new InvalidOperationException($"The registered {nameof(ITaxDocumentPdfRenderer)} cannot print template version '{stored}' ({kind}, {form}); register the renderer for it.");
        }
        _validation = validation ?? throw new ArgumentNullException(nameof(validation));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Issues a document in <paramref name="tx"/>: dedupes on the key, validates, checks the note or replacement
    /// preconditions, cancels the replaced document, allocates the number and stores the snapshot. Nothing is committed here.
    /// The transaction must be READ COMMITTED (the number source requires it).
    /// </summary>
    /// <param name="tx">The caller's open transaction.</param>
    /// <param name="request">What to issue.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome. Roll back unless it is <see cref="TaxDocumentIssueOutcome.Issued"/> or <see cref="TaxDocumentIssueOutcome.AlreadyIssued"/>.</returns>
    public async Task<TaxDocumentIssueResult> IssueAsync(DbTransaction tx, IssueTaxDocumentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SellerId);

        // A duplicate is answered BEFORE a number is allocated, so it consumes nothing. The store serialises racing issuers of one key.
        var existing = await _store.FindByKeyForIssueAsync(tx, request.Key, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            // The key carries no seller. A row of another seller must not leak its id, and must not read as "already issued" to a seller
            // that never issued it.
            return existing.SellerId == request.SellerId
                ? new TaxDocumentIssueResult { Outcome = TaxDocumentIssueOutcome.AlreadyIssued, DocumentId = existing.Id }
                : Failed(TaxDocumentIssueOutcome.SourceConflict);
        }

        // The logo hash is the service's to stamp: a value from the caller is refused, not silently replaced.
        var draft = request.Snapshot with { DocumentNumber = PendingNumber, LogoSha256 = null };
        var errors = Validate(draft, request.Key);
        if (request.Snapshot.LogoSha256 is not null)
            errors.Add(new TaxDocumentValidationError(TaxDocumentValidationCode.NotAllowed, "logo_sha256"));
        if (errors.Count > 0)
            return Failed(TaxDocumentIssueOutcome.ValidationFailed, errors);

        if (draft.Note is { } note && !await NoteReferenceIsValidAsync(tx, note, request.SellerId, ct).ConfigureAwait(false))
            return Failed(TaxDocumentIssueOutcome.NoteReferenceInvalid);

        var id = Guid.NewGuid();
        if (draft.Replacement is { } replacement)
        {
            var replaced = await ReplaceAsync(tx, replacement, request.Key, id, request.SellerId, ct).ConfigureAwait(false);
            if (replaced is not null)
                return replaced;
        }

        // Before the number: a source that fails must not leave a taken number (a hole in a gapless sequence) behind.
        // The stored version is per kind; the configured (family) id never reaches a row. The kind is defined here: validation above refused anything else.
        var storedVersion = _templates.StoredVersionOf(_catalog, request.Key.Kind, draft.Form);
        var logo = draft.Form == TaxDocumentForm.Abbreviated || !_catalog.HasLogoSlot(storedVersion)
            ? null
            : await _logos.GetCurrentAsync(request.SellerId, ct).ConfigureAwait(false);

        var number = await _numbers.NextNumberForFormAsync(tx, request.SellerId, request.Key.Kind, draft.Form, draft.IssueDate, ct).ConfigureAwait(false);
        var snapshot = draft with { DocumentNumber = number, LogoSha256 = logo?.Sha256 };
        errors = Validate(snapshot, request.Key);
        if (errors.Count > 0)
            return Failed(TaxDocumentIssueOutcome.ValidationFailed, errors);

        var json = TaxDocumentSnapshotSerializer.Serialize(snapshot);
        await _store.InsertAsync(tx, new NewTaxDocument
        {
            Id = id,
            Key = request.Key,
            SellerId = request.SellerId,
            DocumentNumber = number,
            IssueDate = snapshot.IssueDate,
            SnapshotJson = json,
            SnapshotSchemaVersion = snapshot.SchemaVersion,
            SnapshotSha256 = TaxDocumentSnapshotSerializer.ComputeHash(json),
            TemplateVersion = storedVersion,
            BuyerEmail = request.BuyerEmail,
            CreatedAt = _clock.GetUtcNow(),
        }, ct).ConfigureAwait(false);

        _logger.LogInformation("Tax document {DocumentId} ({Kind}) issued.", id, request.Key.Kind);
        return new TaxDocumentIssueResult { Outcome = TaxDocumentIssueOutcome.Issued, DocumentId = id };
    }

    /// <summary>
    /// Renders a stored document as a COPY (or a cancelled copy with the CANCELLED watermark). The ORIGINAL is only ever
    /// rendered by <see cref="TaxDocumentSender"/> on the send path. Downloads are not stored: each call renders again.
    /// </summary>
    /// <param name="id">The document id.</param>
    /// <param name="sellerId">The caller's seller. A document of another seller is reported exactly like a missing one.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The render, or <see langword="null"/> when there is no such document for this seller.</returns>
    /// <exception cref="TaxDocumentSnapshotException">The stored snapshot does not match its hash.</exception>
    public async Task<TaxDocumentRender?> RenderCopyAsync(Guid id, string sellerId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sellerId);

        var document = await _store.GetAsync(null, id, sellerId, ct).ConfigureAwait(false);
        if (document is null || document.SellerId != sellerId)
            return null;

        var snapshot = TaxDocumentSnapshotSerializer.Deserialize(document.SnapshotJson, document.SnapshotSha256);
        var marker = document.State == TaxDocumentState.Cancelled ? TaxDocumentMarker.CancelledCopy : TaxDocumentMarker.Copy;
        return await _renderer.RenderForSellerAsync(sellerId, snapshot, document.TemplateVersion, marker, ct).ConfigureAwait(false);
    }

    /// <summary>Returns a Failed document to automation (see <see cref="ITaxDocumentStore.RequeueAsync"/>). Logs who and when.</summary>
    /// <param name="id">The document id.</param>
    /// <param name="sellerId">The caller's seller. A document of another seller is reported exactly like a missing one.</param>
    /// <param name="requestedBy">An opaque id of the actor; it is logged, so never a name or an email.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="false"/> when the document is not Failed, or does not exist for this seller.</returns>
    public async Task<bool> RequeueAsync(Guid id, string sellerId, string requestedBy, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sellerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedBy);

        var requeued = await _store.RequeueAsync(id, sellerId, requestedBy, _clock.GetUtcNow(), ct).ConfigureAwait(false);
        if (requeued)
            _logger.LogInformation("Tax document {DocumentId} requeued by {RequestedBy}.", id, requestedBy);
        return requeued;
    }

    private List<TaxDocumentValidationError> Validate(TaxDocumentSnapshot snapshot, TaxDocumentKey key)
    {
        var errors = TaxDocumentSnapshotValidator.Validate(snapshot, _validation).ToList();
        if (snapshot.Kind != key.Kind)
            errors.Add(new TaxDocumentValidationError(TaxDocumentValidationCode.Malformed, "kind"));
        if (Enum.IsDefined(key.Kind) && Enum.IsDefined(snapshot.Form) && Array.IndexOf(IssuablePairs, (key.Kind, snapshot.Form)) >= 0)
            errors.AddRange(CatalogErrors(snapshot, _templates.StoredVersionOf(_catalog, key.Kind, snapshot.Form)));
        return errors;
    }

    // What the stored version cannot print is refused BEFORE a number is allocated: a numbered document the renderer then refuses is never deliverable.
    private List<TaxDocumentValidationError> CatalogErrors(TaxDocumentSnapshot snapshot, string storedVersion)
    {
        var errors = new List<TaxDocumentValidationError>();
        if (Enum.IsDefined(snapshot.Form) && !_catalog.PrintsForm(storedVersion, snapshot.Form))
            errors.Add(new TaxDocumentValidationError(TaxDocumentValidationCode.NotAllowed, "form"));
        if (snapshot.Payment is { } payment && Enum.IsDefined(payment.Method) && !_catalog.PrintsPaymentMethod(storedVersion, payment.Method))
            errors.Add(new TaxDocumentValidationError(TaxDocumentValidationCode.NotAllowed, "payment.method"));
        if (snapshot.Discount is not null && !_catalog.PrintsDiscount(storedVersion))
            errors.Add(new TaxDocumentValidationError(TaxDocumentValidationCode.NotAllowed, "discount"));
        return errors;
    }

    private async Task<bool> NoteReferenceIsValidAsync(DbTransaction tx, TaxNoteReference note, string sellerId, CancellationToken ct)
    {
        var original = await _store.GetAsync(tx, note.OriginalDocumentId, sellerId, ct).ConfigureAwait(false);
        return original is not null
            && original.SellerId == sellerId
            && original.State != TaxDocumentState.Cancelled
            && original.OriginalRenderedAt is not null
            && original.DocumentNumber == note.OriginalDocumentNumber;
    }

    private async Task<TaxDocumentIssueResult?> ReplaceAsync(
        DbTransaction tx, TaxDocumentReplacement replacement, TaxDocumentKey key, Guid newId, string sellerId, CancellationToken ct)
    {
        var replaced = await _store.GetAsync(tx, replacement.ReplacesDocumentId, sellerId, ct).ConfigureAwait(false);
        if (replaced is null || replaced.SellerId != sellerId || replaced.DocumentNumber != replacement.OriginalDocumentNumber)
            return Failed(TaxDocumentIssueOutcome.ReplacementInvalid);

        // A replacement is the next revision of the SAME source event, never a document for a different event or kind.
        if (replaced.Kind != key.Kind || replaced.SourceEventId != key.SourceEventId || key.Revision != replaced.Revision + 1)
            return Failed(TaxDocumentIssueOutcome.ReplacementInvalid);

        var outcome = await _store.CancelForReplacementAsync(
            tx, replacement.ReplacesDocumentId, newId, sellerId, _clock.GetUtcNow(), ct).ConfigureAwait(false);
        return outcome switch
        {
            TaxDocumentCancelOutcome.Cancelled => null,
            TaxDocumentCancelOutcome.LeaseHeld => Failed(TaxDocumentIssueOutcome.ReplacedDocumentBusy),
            _ => Failed(TaxDocumentIssueOutcome.ReplacementInvalid),
        };
    }

    private static TaxDocumentIssueResult Failed(TaxDocumentIssueOutcome outcome, IReadOnlyList<TaxDocumentValidationError>? errors = null) =>
        new() { Outcome = outcome, Errors = errors ?? [] };
}

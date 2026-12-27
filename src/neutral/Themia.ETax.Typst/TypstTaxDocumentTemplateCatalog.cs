namespace Themia.ETax.Typst;

/// <summary>
/// The template catalog for an app that prints with the Typst modules. The configured family id is <see cref="FamilyVersion"/>: a full receipt / tax invoice is
/// stored as <see cref="ReceiptVersion"/>, an abbreviated receipt / tax invoice as <see cref="AbbreviatedVersion"/> (9 characters), and a credit or debit note as
/// <see cref="NoteVersion"/> (exactly 10 characters, the width of the stored column).
/// The legacy Chromium versions "1" to "7" answer exactly as <see cref="LegacyTaxDocumentTemplateCatalog"/>, so rows issued under them keep validating and printing.
/// Every answer for a Typst id is what that module prints: <see cref="ReceiptVersion"/> and <see cref="NoteVersion"/> print the full form only with a logo slot;
/// <see cref="AbbreviatedVersion"/> prints the abbreviated form only with no buyer, no discount, and no logo slot; both receipt modules print every payment method,
/// and only <see cref="ReceiptVersion"/> prints discount rows.
/// </summary>
public sealed class TypstTaxDocumentTemplateCatalog : ITaxDocumentTemplateCatalog
{
    /// <summary>The configured id that selects the Typst modules: <c>TaxDocumentTemplateOptions.TemplateVersion = "tax/v2"</c>.</summary>
    public const string FamilyVersion = ReceiptVersion;

    /// <summary>The stored id of a full receipt / tax invoice.</summary>
    public const string ReceiptVersion = "tax/v2";

    /// <summary>The stored id of an abbreviated receipt / tax invoice (§86/6). Nine characters fits the <c>varchar(10)</c> column.</summary>
    public const string AbbreviatedVersion = "taxabb/v1";

    /// <summary>The stored id of a credit or debit note. Ten characters is the column width: a longer id needs a column change.</summary>
    public const string NoteVersion = "taxnote/v2";

    private readonly ITaxDocumentTemplateCatalog _legacy;

    /// <summary>Creates the catalog over the legacy one.</summary>
    public TypstTaxDocumentTemplateCatalog()
        : this(new LegacyTaxDocumentTemplateCatalog())
    {
    }

    /// <summary>Creates the catalog over the given legacy catalog (the one that answers "1" to "7").</summary>
    /// <param name="legacy">Answers every id that is not a Typst id.</param>
    public TypstTaxDocumentTemplateCatalog(ITaxDocumentTemplateCatalog legacy) =>
        _legacy = legacy ?? throw new ArgumentNullException(nameof(legacy));

    /// <inheritdoc/>
    public bool IsSupported(string? templateVersion) => IsTypst(templateVersion) || _legacy.IsSupported(templateVersion);

    /// <inheritdoc/>
    public string StoredVersionFor(string configuredVersion, TaxDocumentKind kind) =>
        StoredVersionFor(configuredVersion, kind, TaxDocumentForm.Full);

    /// <inheritdoc/>
    public string StoredVersionFor(string configuredVersion, TaxDocumentKind kind, TaxDocumentForm form)
    {
        if (configuredVersion != FamilyVersion)
            return _legacy.StoredVersionFor(configuredVersion, kind, form);

        return (kind, form) switch
        {
            (TaxDocumentKind.TaxInvoiceReceipt, TaxDocumentForm.Full) => ReceiptVersion,
            (TaxDocumentKind.TaxInvoiceReceipt, TaxDocumentForm.Abbreviated) => AbbreviatedVersion,
            (TaxDocumentKind.CreditNote or TaxDocumentKind.DebitNote, TaxDocumentForm.Full) => NoteVersion,
            (TaxDocumentKind.CreditNote or TaxDocumentKind.DebitNote, TaxDocumentForm.Abbreviated) =>
                throw new ArgumentException($"Abbreviated form is not supported for {kind}.", nameof(form)),
            _ => throw new ArgumentException($"Unknown tax document kind {kind} or form {form}.", nameof(kind)),
        };
    }

    /// <inheritdoc/>
    public bool PrintsForm(string storedVersion, TaxDocumentForm form) => storedVersion switch
    {
        AbbreviatedVersion => form == TaxDocumentForm.Abbreviated,
        ReceiptVersion or NoteVersion => form == TaxDocumentForm.Full,
        _ => _legacy.PrintsForm(storedVersion, form),
    };

    /// <inheritdoc/>
    public bool PrintsPaymentMethod(string storedVersion, TaxPaymentMethod method) =>
        IsTypst(storedVersion) ? storedVersion is ReceiptVersion or AbbreviatedVersion : _legacy.PrintsPaymentMethod(storedVersion, method);

    /// <inheritdoc/>
    public bool PrintsDiscount(string storedVersion) =>
        IsTypst(storedVersion) ? storedVersion == ReceiptVersion : _legacy.PrintsDiscount(storedVersion);

    /// <inheritdoc/>
    public bool HasLogoSlot(string storedVersion) =>
        IsTypst(storedVersion) ? storedVersion is ReceiptVersion or NoteVersion : _legacy.HasLogoSlot(storedVersion);

    internal static bool IsTypst(string? templateVersion) => templateVersion is ReceiptVersion or AbbreviatedVersion or NoteVersion;
}

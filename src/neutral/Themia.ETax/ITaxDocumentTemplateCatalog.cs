namespace Themia.ETax;

/// <summary>
/// What each stored template version can print, asked at ISSUE time (service construction and <see cref="TaxDocumentService.IssueAsync"/>). A document is only
/// issued and numbered when its stored version prints everything it carries, so a numbered document is never left unprintable. Print time is the renderer's
/// question (<see cref="ITaxDocumentPdfRenderer.Supports"/>), never the catalog's.
/// </summary>
/// <remarks>
/// An answer means exactly what that version's template prints: a module with no payment row answers <c>false</c> for every payment method, a module with no
/// discount rows answers <c>false</c> for <see cref="PrintsDiscount"/>. Stored ids are written to a <c>varchar(10)</c> column, so each must be at most 10
/// characters ("taxnote/v2" is exactly 10; a later "taxnote/v10" would not fit and needs a column change first).
/// The default is <see cref="LegacyTaxDocumentTemplateCatalog"/> (versions "1" to "7"); a renderer for other templates registers its own catalog.
/// </remarks>
public interface ITaxDocumentTemplateCatalog
{
    /// <summary>True when <paramref name="templateVersion"/> is a version this catalog knows: a stored id, or a configurable family id.</summary>
    /// <param name="templateVersion">A version string.</param>
    bool IsSupported(string? templateVersion);

    /// <summary>
    /// The version stamped on a new document of <paramref name="kind"/> when the adopter configured <paramref name="configuredVersion"/>. A single-template
    /// catalog returns it unchanged; a family id maps each kind to its module (a receipt and a credit note print with different modules). The family id itself
    /// never reaches a stored row.
    /// </summary>
    /// <param name="configuredVersion">The adopter's <see cref="TaxDocumentTemplateOptions.TemplateVersion"/>.</param>
    /// <param name="kind">The kind being issued.</param>
    /// <exception cref="ArgumentException">The version is not a configurable id, or the kind is undefined. Fails closed.</exception>
    string StoredVersionFor(string configuredVersion, TaxDocumentKind kind);

    /// <summary>
    /// The version stamped on a new document of <paramref name="kind"/> and <paramref name="form"/> when the adopter configured
    /// <paramref name="configuredVersion"/>. Defaults to <see cref="StoredVersionFor(string, TaxDocumentKind)"/> for catalogs that do not vary by form.
    /// </summary>
    /// <param name="configuredVersion">The adopter's <see cref="TaxDocumentTemplateOptions.TemplateVersion"/>.</param>
    /// <param name="kind">The kind being issued.</param>
    /// <param name="form">Full or abbreviated.</param>
    /// <exception cref="ArgumentException">The version is not a configurable id, or the kind/form pair is undefined or not issuable. Fails closed.</exception>
    string StoredVersionFor(string configuredVersion, TaxDocumentKind kind, TaxDocumentForm form) => StoredVersionFor(configuredVersion, kind);

    /// <summary>Whether <paramref name="storedVersion"/> prints <paramref name="form"/>.</summary>
    /// <param name="storedVersion">A stored version.</param>
    /// <param name="form">Full or abbreviated.</param>
    bool PrintsForm(string storedVersion, TaxDocumentForm form);

    /// <summary>Whether the payment line of <paramref name="storedVersion"/> has a box for <paramref name="method"/>.</summary>
    /// <param name="storedVersion">A stored version.</param>
    /// <param name="method">The payment method.</param>
    bool PrintsPaymentMethod(string storedVersion, TaxPaymentMethod method);

    /// <summary>Whether <paramref name="storedVersion"/> prints the purchase / less / remaining rows of a discount.</summary>
    /// <param name="storedVersion">A stored version.</param>
    bool PrintsDiscount(string storedVersion);

    /// <summary>Whether <paramref name="storedVersion"/> has a slot for the seller's logo. False: a configured logo is refused and no logo hash is stamped.</summary>
    /// <param name="storedVersion">A stored version.</param>
    bool HasLogoSlot(string storedVersion);
}

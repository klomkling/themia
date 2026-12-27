namespace Themia.ETax.Typst;

/// <summary>
/// Prints a stored document with the renderer that owns its stored template version: the Typst renderer for <c>tax/v2</c>, <c>taxabb/v1</c>, and <c>taxnote/v2</c>,
/// the legacy renderer for everything else. The stored id pins the template per row, so a row never mixes renderers and a legacy row prints as it did.
/// </summary>
public sealed class CompositeTaxDocumentRenderer : ITaxDocumentPdfRenderer
{
    private readonly ITaxDocumentPdfRenderer _typst;
    private readonly ITaxDocumentPdfRenderer _legacy;

    /// <summary>Creates the composite.</summary>
    /// <param name="typst">Prints <c>tax/v2</c>, <c>taxabb/v1</c>, and <c>taxnote/v2</c>.</param>
    /// <param name="legacy">Prints the versions "1" to "7".</param>
    public CompositeTaxDocumentRenderer(ITaxDocumentPdfRenderer typst, ITaxDocumentPdfRenderer legacy)
    {
        _typst = typst ?? throw new ArgumentNullException(nameof(typst));
        _legacy = legacy ?? throw new ArgumentNullException(nameof(legacy));
    }

    /// <inheritdoc/>
    public bool Supports(string templateVersion) => RendererFor(templateVersion).Supports(templateVersion);

    /// <inheritdoc/>
    public Task<TaxDocumentRender> RenderForSellerAsync(
        string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default) =>
        RendererFor(templateVersion).RenderForSellerAsync(sellerId, snapshot, templateVersion, marker, ct);

    private ITaxDocumentPdfRenderer RendererFor(string templateVersion) =>
        TypstTaxDocumentTemplateCatalog.IsTypst(templateVersion) ? _typst : _legacy;
}

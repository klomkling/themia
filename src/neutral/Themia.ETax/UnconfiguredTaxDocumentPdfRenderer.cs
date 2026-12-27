namespace Themia.ETax;

/// <summary>
/// Placeholder renderer used when no <see cref="ILegacyTaxDocumentPdfRenderer"/> (and no Typst renderer for a version) is registered.
/// Fails closed with <see cref="Supports"/> returning <see langword="false"/> so <see cref="TaxDocumentService"/> rejects unprintable versions before allocating a number.
/// </summary>
internal sealed class UnconfiguredTaxDocumentPdfRenderer : ITaxDocumentPdfRenderer
{
    public static UnconfiguredTaxDocumentPdfRenderer Instance { get; } = new();

    private UnconfiguredTaxDocumentPdfRenderer()
    {
    }

    public bool Supports(string templateVersion) => false;

    public Task<TaxDocumentRender> RenderForSellerAsync(
        string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default) =>
        throw new InvalidOperationException(
            $"No renderer is registered for template version '{templateVersion}'. Call AddThemiaETaxTypst() for Typst templates, or reference Themia.ETax.Chromium and call AddThemiaETaxRendering() for legacy templates.");
}

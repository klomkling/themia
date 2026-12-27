namespace Themia.ETax;

/// <summary>
/// Turns a stored <see cref="TaxDocumentSnapshot"/> into a PDF with its evidence. <see cref="TaxDocumentSender"/> and
/// <see cref="TaxDocumentService"/> render only through this seam, so an adopter can change the snapshot-to-PDF step
/// without forking their lease, retry and evidence logic. Register <c>AddThemiaETaxTypst</c> for Typst or <c>Themia.ETax.Chromium</c> (<c>AddThemiaETaxRendering</c>) for legacy HTML templates.
/// </summary>
public interface ITaxDocumentPdfRenderer
{
    /// <summary>True when this renderer can print documents issued under <paramref name="templateVersion"/>.</summary>
    /// <param name="templateVersion">The version recorded on a document.</param>
    bool Supports(string templateVersion);

    /// <summary>Renders <paramref name="snapshot"/> with the version it was issued under, finding its logo (if any) for <paramref name="sellerId"/>.</summary>
    /// <param name="sellerId">The seller the document belongs to.</param>
    /// <param name="snapshot">The hash-verified snapshot read back from storage.</param>
    /// <param name="templateVersion">The template version recorded on the document.</param>
    /// <param name="marker">ORIGINAL on the send path only; COPY otherwise; CancelledCopy for a cancelled document.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The PDF bytes with the hash and renderer version recorded as evidence. Never a partial PDF: a failure throws.</returns>
    Task<TaxDocumentRender> RenderForSellerAsync(
        string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default);
}

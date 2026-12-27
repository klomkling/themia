namespace Themia.ETax.Withholding;

/// <summary>
/// Seam for rendering legacy HTML/Chromium withholding certificate template versions (<c>"1"</c> and <c>"2"</c>),
/// so <c>Themia.ETax.Withholding</c> stays free of <c>Themia.Pdf</c>, <c>PuppeteerSharp</c>, and <c>Handlebars.Net</c>.
/// </summary>
public interface ILegacyWithholdingPdfRenderer
{
    /// <summary>Whether this renderer can print <paramref name="templateVersion"/>.</summary>
    /// <param name="templateVersion">The version stored with a certificate.</param>
    bool Supports(string? templateVersion);

    /// <summary>Renders a withholding certificate snapshot using a legacy template version.</summary>
    /// <param name="snapshot">The certificate content.</param>
    /// <param name="templateVersion">The template version stored with the certificate.</param>
    /// <param name="copy">Which of the two listed copies this is.</param>
    /// <param name="mode">As issued, replacement copy, or cancelled.</param>
    /// <param name="signature">The payer's signature image, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<TaxDocumentRender> RenderAsync(
        WithholdingCertificateSnapshot snapshot,
        string templateVersion,
        WithholdingCopy copy,
        WithholdingRenderMode mode,
        WithholdingSignatureImage? signature = null,
        CancellationToken ct = default);
}

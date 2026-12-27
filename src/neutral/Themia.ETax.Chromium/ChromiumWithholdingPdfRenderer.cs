using System.Security.Cryptography;
using HandlebarsDotNet;
using Themia.Pdf;

namespace Themia.ETax.Withholding;

/// <summary>
/// Renders legacy withholding certificate template versions (<c>"1"</c> and <c>"2"</c>) through Handlebars and Chromium (<see cref="IVersionedPdfRenderer"/>).
/// </summary>
public sealed class ChromiumWithholdingPdfRenderer : ILegacyWithholdingPdfRenderer
{
    private static readonly Lazy<string> FontCss = new(TaxDocumentRenderModel.FontFaceCss);

    internal static readonly PdfRenderOptions PrintOptions = new()
    {
        PaperFormat = PdfPaperFormat.A4,
        PrintBackground = true,
        // A tagged PDF embeds structure-element ids from a per-browser counter, so two renders would never match.
        Tagged = false,
        MarginTop = "8mm",
        MarginBottom = "8mm",
        MarginLeft = "8mm",
        MarginRight = "8mm",
    };

    // Deliberately NOT the shared IHtmlTemplateRenderer: that one runs the adopter's ThemiaPdfOptions.ConfigureHandlebars (extra helpers,
    // overridden built-ins, changed escaping), and any of those would silently change what a pinned template version prints.
    private static readonly IHandlebars Handlebars = HandlebarsDotNet.Handlebars.Create();

    private readonly IVersionedPdfRenderer _pdf;

    /// <summary>Creates the legacy withholding renderer.</summary>
    /// <param name="pdf">The PDF renderer (Themia.Pdf's Puppeteer renderer when registered with <c>AddThemiaETaxWithholdingChromiumRendering</c>).</param>
    public ChromiumWithholdingPdfRenderer(IVersionedPdfRenderer pdf)
    {
        _pdf = pdf ?? throw new ArgumentNullException(nameof(pdf));
    }

    /// <inheritdoc/>
    public bool Supports(string? templateVersion) => templateVersion is "1" or "2";

    /// <inheritdoc/>
    public async Task<TaxDocumentRender> RenderAsync(
        WithholdingCertificateSnapshot snapshot,
        string templateVersion,
        WithholdingCopy copy,
        WithholdingRenderMode mode,
        WithholdingSignatureImage? signature = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(templateVersion);

        var html = RenderHtml(snapshot, templateVersion, copy, mode, signature);
        var printed = await _pdf.RenderHtmlWithVersionAsync(html, PrintOptions, ct).ConfigureAwait(false);
        var pdf = TaxDocumentPdfNormaliser.NormaliseDates(printed.Bytes, snapshot.IssueDate);
        return new TaxDocumentRender(
            pdf,
            Convert.ToHexString(SHA256.HashData(pdf)).ToLowerInvariant(),
            $"{printed.RendererVersion}|{TaxDocumentPdfNormaliser.Version}");
    }

    internal string RenderHtml(
        WithholdingCertificateSnapshot snapshot, string templateVersion, WithholdingCopy copy, WithholdingRenderMode mode, WithholdingSignatureImage? signature = null)
    {
        if (!Enum.IsDefined(copy))
            throw new ArgumentOutOfRangeException(nameof(copy), copy, "Unknown copy.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown render mode.");

        return Handlebars.Compile(ChromiumWithholdingTemplates.Get(templateVersion))(
            WithholdingRenderModel.Build(snapshot, copy, mode, FontCss.Value, signature));
    }
}

using System.Security.Cryptography;
using Themia.Pdf.Typst;

namespace Themia.ETax.Typst;

/// <summary>
/// Prints a stored <c>tax/v2</c> (full receipt / tax invoice), <c>taxabb/v1</c> (abbreviated receipt / tax invoice), or <c>taxnote/v2</c> (credit / debit note)
/// document with the Typst modules of <c>Themia.Pdf.Typst</c>. The data comes from <see cref="TaxDocumentTypstData"/>; the creation instant is the issue date, so a
/// re-render of an issued document is byte-identical under the same <c>RendererVersion</c>. <see cref="TaxDocumentPdfNormaliser"/> is not used: Typst output has no dates to rewrite.
/// </summary>
public sealed class TypstTaxDocumentRenderer : ITypstTaxDocumentRenderer
{
    // The entry points are part of the issued document: a change here changes the bytes of every re-render, so it is a new module version, never an edit.
    internal const string TaxMainSource = "#import \"/themia/tax/v2/tax.typ\": tax-document\n#tax-document(json(\"data.json\"))\n";
    internal const string AbbreviatedMainSource = "#import \"/themia/taxabb/v1/taxabb.typ\": taxabb-document\n#taxabb-document(json(\"data.json\"))\n";
    internal const string NoteMainSource = "#import \"/themia/taxnote/v2/taxnote.typ\": taxnote-document\n#taxnote-document(json(\"data.json\"))\n";

    private readonly ITypstPdfRenderer _typst;
    private readonly ITaxDocumentLogoSource _logos;

    /// <summary>Creates the renderer.</summary>
    /// <param name="typst">The Typst CLI renderer (<c>AddThemiaTypst</c>).</param>
    /// <param name="logos">Finds the seller's logo by the hash recorded on the snapshot.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public TypstTaxDocumentRenderer(ITypstPdfRenderer typst, ITaxDocumentLogoSource logos)
    {
        _typst = typst ?? throw new ArgumentNullException(nameof(typst));
        _logos = logos ?? throw new ArgumentNullException(nameof(logos));
    }

    /// <inheritdoc />
    public bool Supports(string templateVersion) => TypstTaxDocumentTemplateCatalog.IsTypst(templateVersion);

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="templateVersion"/> is not a Typst template version, or <paramref name="sellerId"/> is blank.</exception>
    /// <exception cref="TaxDocumentLogoException">The snapshot records a logo the source does not hold.</exception>
    /// <exception cref="NotSupportedException">The snapshot is not printable by the module (the catalog is meant to refuse it at issue time).</exception>
    public async Task<TaxDocumentRender> RenderForSellerAsync(
        string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sellerId);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!Supports(templateVersion))
            throw new ArgumentException($"Template version '{templateVersion}' is not printed by the Typst renderer.", nameof(templateVersion));

        TypstDocument document;
        if (templateVersion == TypstTaxDocumentTemplateCatalog.AbbreviatedVersion)
        {
            document = Compose(AbbreviatedMainSource, TaxDocumentTypstData.ForTaxAbbreviatedV1(snapshot, marker));
        }
        else
        {
            var logo = snapshot.LogoSha256 is { } sha
                ? await _logos.FindAsync(sellerId, sha, ct).ConfigureAwait(false) ?? throw new TaxDocumentLogoException(sha)
                : null;

            var receipt = templateVersion == TypstTaxDocumentTemplateCatalog.ReceiptVersion;
            var data = receipt
                ? TaxDocumentTypstData.ForTaxV2(snapshot, marker, logo)
                : TaxDocumentTypstData.ForTaxNoteV2(snapshot, marker, logo);
            document = Compose(receipt ? TaxMainSource : NoteMainSource, data);
        }

        var rendered = await _typst.RenderAsync(document, ct).ConfigureAwait(false);
        return new TaxDocumentRender(rendered.Pdf, Convert.ToHexString(SHA256.HashData(rendered.Pdf)).ToLowerInvariant(), rendered.RendererVersion);
    }

    /// <summary>The exact document handed to Typst; internal so the golden tests pin it without a Typst binary.</summary>
    internal static TypstDocument Compose(string mainSource, TaxDocumentTypstData data) =>
        new(mainSource, data.DataJson, data.CreationTimestampUtc, data.Files);
}

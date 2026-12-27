using System.Security.Cryptography;
using Themia.Pdf.Typst;

namespace Themia.ETax.Withholding;

/// <summary>
/// Renders a stored withholding certificate as a PDF on the layout of the official form (หนังสือรับรองการหักภาษี ณ ที่จ่าย, form 50 ทวิ),
/// with the template version it was issued under. The same inputs give the same bytes: embedded Sarabun, no clock, no culture.
/// Rendering never validates and never logs; a snapshot is checked against its hash before it is printed.
/// Legacy template versions (<c>"1"</c> and <c>"2"</c>) delegate to <see cref="ILegacyWithholdingPdfRenderer"/> (provided by <c>Themia.ETax.Chromium</c>);
/// <see cref="WithholdingTemplates.TypstVersion"/> (<c>"wht/v1"</c>) renders through <see cref="ITypstPdfRenderer"/>.
/// </summary>
public sealed class WithholdingCertificateRenderer
{
    private readonly ITypstPdfRenderer? _typst;
    private readonly ILegacyWithholdingPdfRenderer? _legacy;

    /// <summary>Creates a Typst-only renderer for <see cref="WithholdingTemplates.TypstVersion"/>.</summary>
    /// <param name="typst">The Typst renderer (<c>AddThemiaTypst</c>).</param>
    public WithholdingCertificateRenderer(ITypstPdfRenderer typst)
    {
        _typst = typst ?? throw new ArgumentNullException(nameof(typst));
    }

    /// <summary>
    /// Creates a renderer supporting whichever backends are supplied. Either or both arguments may be <see langword="null"/>;
    /// when both are <see langword="null"/>, <see cref="Supports"/> returns <see langword="false"/> for every version (fail closed).
    /// </summary>
    /// <param name="typst">The Typst renderer (<c>AddThemiaTypst</c>) for <see cref="WithholdingTemplates.TypstVersion"/>, or <see langword="null"/>.</param>
    /// <param name="legacy">The legacy HTML/Chromium renderer (<c>Themia.ETax.Chromium</c>) for versions <c>"1"</c> and <c>"2"</c>, or <see langword="null"/>.</param>
    public WithholdingCertificateRenderer(ITypstPdfRenderer? typst, ILegacyWithholdingPdfRenderer? legacy)
    {
        _typst = typst;
        _legacy = legacy;
    }

    /// <summary>
    /// Whether THIS renderer can print <paramref name="templateVersion"/>: <see cref="WithholdingTemplates.TypstVersion"/> requires an
    /// <see cref="ITypstPdfRenderer"/>; legacy versions (<c>"1"</c> and <c>"2"</c>) require an <see cref="ILegacyWithholdingPdfRenderer"/> that supports them.
    /// </summary>
    /// <param name="templateVersion">The version stored with a certificate.</param>
    public bool Supports(string? templateVersion)
    {
        if (string.IsNullOrEmpty(templateVersion))
            return false;
        if (WithholdingTemplates.IsTypst(templateVersion))
            return _typst is not null;
        return WithholdingTemplates.IsSupported(templateVersion) && _legacy?.Supports(templateVersion) == true;
    }

    /// <summary>Renders a snapshot with <paramref name="templateVersion"/>.</summary>
    /// <param name="snapshot">The certificate content.</param>
    /// <param name="templateVersion">The template version stored with the certificate (see <see cref="WithholdingTemplates.IsSupported"/>).</param>
    /// <param name="copy">Which of the two listed copies this is.</param>
    /// <param name="mode">As issued, a replacement copy (ใบแทน) or cancelled.</param>
    /// <param name="signature">The payer's signature image to print on the signature line, or <see langword="null"/> for none. Render-time only: it is not part of the stored certificate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="ArgumentException">The template version is unknown.</exception>
    /// <exception cref="InvalidOperationException">No backend is registered for the requested template version.</exception>
    public async Task<TaxDocumentRender> RenderAsync(
        WithholdingCertificateSnapshot snapshot, string templateVersion, WithholdingCopy copy, WithholdingRenderMode mode,
        WithholdingSignatureImage? signature = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(templateVersion);

        if (WithholdingTemplates.IsTypst(templateVersion))
            return await RenderTypstAsync(snapshot, copy, mode, signature, ct).ConfigureAwait(false);

        if (!WithholdingTemplates.IsSupported(templateVersion))
            throw new ArgumentException($"Unknown withholding certificate template version '{templateVersion}'.", nameof(templateVersion));

        ValidateOptions(copy, mode);
        if (_legacy is null || !_legacy.Supports(templateVersion))
            throw new InvalidOperationException(
                $"Template version '{templateVersion}' needs an ILegacyWithholdingPdfRenderer: reference Themia.ETax.Chromium and call AddThemiaETaxWithholdingChromiumRendering().");

        return await _legacy.RenderAsync(snapshot, templateVersion, copy, mode, signature, ct).ConfigureAwait(false);
    }

    // The certificate is checked the same way for every version; only the printing differs. Typst output has no dates to rewrite,
    // so TaxDocumentPdfNormaliser is not used and the renderer version is the Typst fingerprint.
    private async Task<TaxDocumentRender> RenderTypstAsync(
        WithholdingCertificateSnapshot snapshot, WithholdingCopy copy, WithholdingRenderMode mode, WithholdingSignatureImage? signature, CancellationToken ct)
    {
        if (_typst is null)
            throw new InvalidOperationException(
                $"Template version '{WithholdingTemplates.TypstVersion}' needs an ITypstPdfRenderer: register AddThemiaTypst, or construct the renderer with one.");
        ValidateOptions(copy, mode);

        var rendered = await _typst.RenderAsync(WithholdingTypstData.Build(snapshot, copy, mode, signature), ct).ConfigureAwait(false);
        return new TaxDocumentRender(rendered.Pdf, Convert.ToHexString(SHA256.HashData(rendered.Pdf)).ToLowerInvariant(), rendered.RendererVersion);
    }

    private static void ValidateOptions(WithholdingCopy copy, WithholdingRenderMode mode)
    {
        if (!Enum.IsDefined(copy))
            throw new ArgumentOutOfRangeException(nameof(copy), copy, "Unknown copy.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown render mode.");
    }

    /// <summary>
    /// Renders a stored certificate: verifies the snapshot against its hash, checks the signature image against the SHA-256 recorded when the
    /// certificate was issued (<see cref="WithholdingCertificateRecord.SignatureSha256"/>), renders it with the template version it was issued under, and
    /// prints a cancelled certificate with the cancelled watermark whatever <paramref name="mode"/> asks.
    /// </summary>
    /// <param name="record">The stored certificate.</param>
    /// <param name="copy">Which of the two listed copies this is.</param>
    /// <param name="mode">As issued or a replacement copy (ใบแทน); ignored for a cancelled certificate.</param>
    /// <param name="signature">The image recorded at issue, to print on the signature line; <see langword="null"/> exactly when the certificate was issued without one.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="WithholdingSignatureException">The image differs from the recorded one, is missing, or was not recorded at issue.</exception>
    /// <exception cref="TaxDocumentSnapshotException">The stored snapshot does not match its hash or cannot be read.</exception>
    /// <exception cref="ArgumentException">The stored template version is unknown.</exception>
    public Task<TaxDocumentRender> RenderStoredAsync(
        WithholdingCertificateRecord record, WithholdingCopy copy, WithholdingRenderMode mode = WithholdingRenderMode.Issued,
        WithholdingSignatureImage? signature = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        CheckSignature(record, signature);
        var snapshot = WithholdingSnapshotSerializer.Deserialize(record.SnapshotJson, record.SnapshotSha256);
        var effective = record.State == WithholdingCertificateState.Cancelled ? WithholdingRenderMode.Cancelled : mode;
        return RenderAsync(snapshot, record.TemplateVersion, copy, effective, signature, ct);
    }

    // An old certificate is never re-rendered with a different signer's signature, with none, or with one it never had.
    private static void CheckSignature(WithholdingCertificateRecord record, WithholdingSignatureImage? signature)
    {
        if (record.SignatureSha256 is null)
        {
            if (signature is not null)
                throw new WithholdingSignatureException(WithholdingSignatureFailure.NotIssuedWithOne);
        }
        else if (signature is null)
        {
            throw new WithholdingSignatureException(WithholdingSignatureFailure.MissingImage);
        }
        else if (!string.Equals(signature.Sha256, record.SignatureSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new WithholdingSignatureException(WithholdingSignatureFailure.DifferentImage);
        }
    }
}

namespace Themia.ETax;

/// <summary>
/// Marker interface over <see cref="ITaxDocumentPdfRenderer"/> identifying the legacy HTML/Chromium renderer for versions <c>"1"</c> to <c>"7"</c>,
/// so <c>AddThemiaETaxDocuments</c> and <c>AddThemiaETaxTypst</c> can resolve it lazily regardless of registration order without referencing <c>Themia.ETax.Chromium</c>.
/// </summary>
public interface ILegacyTaxDocumentPdfRenderer : ITaxDocumentPdfRenderer
{
}

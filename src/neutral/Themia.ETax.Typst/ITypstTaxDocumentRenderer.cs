namespace Themia.ETax.Typst;

/// <summary>
/// Prints <c>tax/v2</c>, <c>taxabb/v1</c>, and <c>taxnote/v2</c> with Typst. A marker over <see cref="ITaxDocumentPdfRenderer"/> so the composite can tell it apart from
/// the legacy Chromium renderer in the container.
/// </summary>
public interface ITypstTaxDocumentRenderer : ITaxDocumentPdfRenderer
{
}

using System.Reflection;
using System.Text.Json;
using Themia.ETax;

namespace Themia.Pdf.Typst.Spike;

/// <summary>Turns a <see cref="TaxDocumentSnapshot"/> into a Typst document, through the same paged model the Handlebars template reads.</summary>
internal static class TaxInvoiceTypst
{
    public const string TemplateVersion = "6";

    private static readonly Lazy<string> Template = new(() =>
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("tax-document.v6.typ")
            ?? throw new InvalidOperationException("The embedded Typst template is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    public static TypstDocument Build(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker = TaxDocumentMarker.Original)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Kind != TaxDocumentKind.TaxInvoiceReceipt || snapshot.Form == TaxDocumentForm.Abbreviated)
            throw new NotSupportedException("The spike template covers the full receipt / tax invoice only.");

        var model = TaxDocumentPagedModel.Build(
            snapshot, marker, fontCss: string.Empty, TaxDocumentTemplates.EtModeOf(TemplateVersion), logo: null, TaxDocumentPageSize.A4Portrait);
        var issued = new DateTimeOffset(snapshot.IssueDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return new TypstDocument(Template.Value, JsonSerializer.Serialize(model), issued);
    }
}

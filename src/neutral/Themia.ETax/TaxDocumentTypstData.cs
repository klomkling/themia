using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Themia.ETax;

/// <summary>
/// The <c>data.json</c> and PDF creation instant for rendering a <see cref="TaxDocumentSnapshot"/> with the
/// shared Typst module <c>/themia/tax/v1/tax.typ</c>. One deterministic mapping, so every app that adopts the
/// module prints the same bytes for the same snapshot.
/// </summary>
/// <param name="DataJson">The JSON document the module reads (<c>json("data.json")</c>).</param>
/// <param name="CreationTimestampUtc">The instant to pass as the document creation timestamp; the issue date at 00:00 UTC.</param>
public sealed record TaxDocumentTypstData(string DataJson, DateTimeOffset CreationTimestampUtc)
{
    // DataJson carries buyer name, address and tax id: keep it out of ToString() so it never reaches a log line.
    private bool PrintMembers(StringBuilder builder) => false;

    /// <summary>
    /// Builds the data for <c>tax/v1</c>: the A4 portrait full receipt / tax invoice, Thai and English, paged by
    /// <see cref="TaxDocumentPageLayout"/>. The output is frozen for <c>tax/v1</c>; a change needs a <c>tax/v2</c> builder.
    /// </summary>
    /// <param name="snapshot">The issued snapshot. Never read live master data on a resend.</param>
    /// <param name="marker">Original or Copy. <see cref="TaxDocumentMarker.CancelledCopy"/> is not supported by <c>tax/v1</c>.</param>
    /// <returns>The data JSON and the creation timestamp to pass to the Typst renderer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    /// <exception cref="NotSupportedException">
    /// <c>tax/v1</c> cannot print this input and would change the issued document: a credit note, a debit note, an
    /// abbreviated form, a logo, a replacement reference, or the cancelled mark.
    /// </exception>
    public static TaxDocumentTypstData ForTaxV1(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker = TaxDocumentMarker.Original)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        EnsureSupported(snapshot, marker);

        var model = TaxDocumentPagedModel.Build(
            snapshot, marker, fontCss: string.Empty, ThaiBahtTextEtMode.TensOnly, logo: null, TaxDocumentPageSize.A4Portrait);
        var json = snapshot.Payment is null ? WithEmptyPayment(model) : JsonSerializer.Serialize(model);
        var issued = new DateTimeOffset(snapshot.IssueDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return new TaxDocumentTypstData(json, issued);
    }

    private static void EnsureSupported(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker)
    {
        if (snapshot.Kind == TaxDocumentKind.CreditNote)
            throw Unsupported("a credit note");
        if (snapshot.Kind == TaxDocumentKind.DebitNote)
            throw Unsupported("a debit note");
        if (snapshot.Form == TaxDocumentForm.Abbreviated)
            throw Unsupported("an abbreviated form");
        if (snapshot.LogoSha256 is not null)
            throw Unsupported("a logo");
        if (snapshot.Replacement is not null)
            throw Unsupported("a replacement reference");
        if (marker == TaxDocumentMarker.CancelledCopy)
            throw Unsupported("the cancelled mark");

        // Fail closed: a kind, form or marker added later is refused until a module version prints it.
        if (snapshot.Kind != TaxDocumentKind.TaxInvoiceReceipt
            || snapshot.Form != TaxDocumentForm.Full
            || marker is not (TaxDocumentMarker.Original or TaxDocumentMarker.Copy))
            throw Unsupported("this kind, form or marker");
    }

    private static NotSupportedException Unsupported(string what) =>
        new($"The Typst tax/v1 module cannot print {what}; rendering it would change the issued document.");

    // A receipt may have no Payment; tax/v1 reads payment.cash and fails on none, so print the row with empty boxes.
    private static string WithEmptyPayment(object model)
    {
        var node = JsonSerializer.SerializeToNode(model)!.AsObject();
        node["payment"] = new JsonObject
        {
            ["cash"] = false,
            ["transfer"] = false,
            ["card"] = false,
            ["mobileBanking"] = false,
            ["wallet"] = false,
            ["date"] = null,
        };
        return node.ToJsonString();
    }
}

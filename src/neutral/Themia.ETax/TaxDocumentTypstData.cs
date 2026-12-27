using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Themia.ETax;

/// <summary>
/// The <c>data.json</c> and PDF creation instant for rendering a <see cref="TaxDocumentSnapshot"/> with the
/// shared Typst module <c>/themia/tax/v1/tax.typ</c>, <c>/themia/tax/v2/tax.typ</c>, <c>/themia/taxabb/v1/taxabb.typ</c> or <c>/themia/taxnote/v2/taxnote.typ</c>. One deterministic mapping, so every app that adopts the
/// module prints the same bytes for the same snapshot.
/// </summary>
/// <param name="DataJson">The JSON document the module reads (<c>json("data.json")</c>).</param>
/// <param name="CreationTimestampUtc">The instant to pass as the document creation timestamp; the issue date at 00:00 UTC.</param>
public sealed record TaxDocumentTypstData(string DataJson, DateTimeOffset CreationTimestampUtc)
{
    // DataJson carries buyer name, address and tax id: keep it out of ToString() so it never reaches a log line.
    private bool PrintMembers(StringBuilder builder) => false;

    /// <summary>
    /// Files the module reads next to <c>main.typ</c> (name to bytes): the seller's logo for <c>tax/v2</c> when the document carries one,
    /// otherwise null. Pass it as <c>TypstDocument.Files</c>.
    /// </summary>
    public IReadOnlyDictionary<string, byte[]>? Files { get; init; }

    /// <summary>
    /// The lines the buyer card of <c>tax/v1</c>, <c>tax/v2</c> and <c>taxnote/v2</c> prints, for a preview or a form that must show the
    /// buyer the way the PDF will: name, address, then the grouped tax id with the branch. Whitespace runs collapse to one space, as typeset.
    /// </summary>
    /// <param name="snapshot">The snapshot the PDF is built from.</param>
    /// <returns>The lines, never empty (the name is always the first).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    public static IReadOnlyList<string> BuyerLines(TaxDocumentSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return TaxDocumentBuyerBlock.Lines(snapshot.Buyer, TypstBuyerTemplateVersion);
    }

    private const string TypstBuyerTemplateVersion = "4";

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
        EnsureSupportedV1(snapshot, marker);
        return Build(snapshot, marker, TaxDocumentPageSize.A4Portrait);
    }

    /// <summary>
    /// Builds the data for <c>tax/v2</c>: the same A4 portrait full receipt / tax invoice and the same JSON as
    /// <see cref="ForTaxV1"/>, in the card-and-chip layout. Unlike <c>tax/v1</c> it prints a replacement reference
    /// (the correction flow), the cancelled mark (a watermark) and the seller's logo. The output is frozen for <c>tax/v2</c>.
    /// </summary>
    /// <param name="snapshot">The issued snapshot. Never read live master data on a resend.</param>
    /// <param name="marker">Original, Copy or <see cref="TaxDocumentMarker.CancelledCopy"/>.</param>
    /// <returns>The data JSON and the creation timestamp to pass to the Typst renderer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    /// <exception cref="NotSupportedException">
    /// <c>tax/v2</c> cannot print this input and would change the issued document: a credit note, a debit note, an
    /// abbreviated form.
    /// </exception>
    /// <exception cref="TaxDocumentLogoException">The snapshot records a logo and <paramref name="logo"/> is missing or is a different image.</exception>
    /// <exception cref="ArgumentException"><paramref name="logo"/> is given but the snapshot records none: an image the document was not issued with is never printed.</exception>
    /// <param name="logo">The image whose SHA-256 the snapshot records (<see cref="TaxDocumentSnapshot.LogoSha256"/>), or null when it records none.</param>
    public static TaxDocumentTypstData ForTaxV2(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker = TaxDocumentMarker.Original, TaxDocumentLogo? logo = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        EnsureSupportedV2(snapshot, marker);
        return Build(snapshot, marker, TaxDocumentPageSize.A4PortraitSpaced, ResolveLogo(snapshot, logo));
    }

    /// <summary>
    /// Builds the data for <c>taxnote/v2</c>: the A4 portrait credit note or debit note, in the <c>tax/v2</c> look. It is the
    /// <see cref="ForTaxV1"/> JSON plus a <c>noteValues</c> node with the VAT-inclusive original and correct values and the
    /// cash refunded. A full cancellation carries no values of its own, so they are derived here: original value = the
    /// credit total (incl. VAT), correct value = 0. The output is frozen for <c>taxnote/v2</c>.
    /// </summary>
    /// <param name="snapshot">The issued credit or debit note. Never read live master data on a resend.</param>
    /// <param name="marker">Original, Copy or <see cref="TaxDocumentMarker.CancelledCopy"/>.</param>
    /// <returns>The data JSON and the creation timestamp to pass to the Typst renderer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    /// <exception cref="NotSupportedException">
    /// <c>taxnote/v2</c> cannot print this input: a tax invoice / receipt (use <see cref="ForTaxV2"/>), an abbreviated form,
    /// a note with no note reference, or an undefined kind, form, marker or note mode.
    /// </exception>
    /// <exception cref="TaxDocumentLogoException">The snapshot records a logo and <paramref name="logo"/> is missing or is a different image.</exception>
    /// <exception cref="ArgumentException"><paramref name="logo"/> is given but the snapshot records none.</exception>
    /// <param name="logo">The image whose SHA-256 the snapshot records, or null when it records none.</param>
    public static TaxDocumentTypstData ForTaxNoteV2(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker = TaxDocumentMarker.Original, TaxDocumentLogo? logo = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        EnsureSupportedNoteV2(snapshot, marker);
        return Build(snapshot, marker, TaxDocumentPageSize.A4PortraitSpaced, ResolveLogo(snapshot, logo), NoteValues(snapshot));
    }

    /// <summary>
    /// Builds the data for <c>taxabb/v1</c>: the A4 portrait abbreviated tax invoice / receipt (Thai Revenue Code §86/6) in the <c>tax/v2</c> look.
    /// Explicitly removes the <c>buyer</c> node so any stored buyer PII never enters <c>DataJson</c> or the PDF, and overrides <c>titleTh</c>/<c>titleEn</c>
    /// to the statutory abbreviated title. Keeps empty payment boxes when <see cref="TaxDocumentSnapshot.Payment"/> is null and supports <see cref="TaxDocumentMarker.CancelledCopy"/>.
    /// </summary>
    /// <param name="snapshot">The issued abbreviated snapshot.</param>
    /// <param name="marker">Original, Copy or <see cref="TaxDocumentMarker.CancelledCopy"/>.</param>
    /// <returns>The data JSON and the creation timestamp to pass to the Typst renderer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    /// <exception cref="NotSupportedException">
    /// <c>taxabb/v1</c> cannot print this input: a credit or debit note, a full form (use <see cref="ForTaxV2"/>), an unsupported marker,
    /// a discount, a logo, or withholding tax.
    /// </exception>
    public static TaxDocumentTypstData ForTaxAbbreviatedV1(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker = TaxDocumentMarker.Original)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        EnsureSupportedAbbreviatedV1(snapshot, marker);

        var model = TaxDocumentPagedModel.Build(
            snapshot, marker, fontCss: string.Empty, ThaiBahtTextEtMode.TensOnly, logo: null, TaxDocumentPageSize.A4PortraitSpaced);
        var json = snapshot.Payment is null ? WithEmptyPayment(model) : JsonSerializer.Serialize(model);
        var node = JsonNode.Parse(json)!.AsObject();
        node.Remove("buyer");
        node["titleTh"] = "ใบกำกับภาษีอย่างย่อ/ใบเสร็จรับเงิน";
        node["titleEn"] = "Abbreviated Tax Invoice / Receipt";
        var issued = new DateTimeOffset(snapshot.IssueDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return new TaxDocumentTypstData(node.ToJsonString(), issued);
    }

    private static TaxDocumentLogo? ResolveLogo(TaxDocumentSnapshot snapshot, TaxDocumentLogo? logo)
    {
        if (snapshot.LogoSha256 is null)
            return logo is null ? null : throw new ArgumentException("The snapshot records no logo; the document was not issued with one.", nameof(logo));
        if (logo is null || !string.Equals(logo.Sha256, snapshot.LogoSha256, StringComparison.Ordinal))
            throw new TaxDocumentLogoException(snapshot.LogoSha256);
        return logo;
    }

    // The paged model is built without a logo (it would emit a data URI); a logo adds the file name to the JSON and the bytes to Files.
    private static TaxDocumentTypstData Build(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker, TaxDocumentPageSize size, TaxDocumentLogo? logo = null, JsonObject? noteValues = null)
    {
        var model = TaxDocumentPagedModel.Build(
            snapshot, marker, fontCss: string.Empty, ThaiBahtTextEtMode.TensOnly, logo: null, size);
        var json = snapshot.Payment is null ? WithEmptyPayment(model) : JsonSerializer.Serialize(model);
        var issued = new DateTimeOffset(snapshot.IssueDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        if (logo is null && noteValues is null)
            return new TaxDocumentTypstData(json, issued);

        var node = JsonNode.Parse(json)!.AsObject();
        if (noteValues is not null)
            node["noteValues"] = noteValues;
        if (logo is null)
            return new TaxDocumentTypstData(node.ToJsonString(), issued);

        node["logo"] = logo.TypstFileName;
        return new TaxDocumentTypstData(node.ToJsonString(), issued)
        {
            Files = new Dictionary<string, byte[]> { [logo.TypstFileName] = logo.CopyBytes() },
        };
    }

    // VAT-inclusive document values. A full cancellation repeats the whole document, so its original value is the
    // credit total and its correct value is 0; an adjustment carries the issuer's own values (null when not given).
    private static JsonObject NoteValues(TaxDocumentSnapshot snapshot)
    {
        var note = snapshot.Note!;
        return note.Mode switch
        {
            TaxNoteMode.FullCancellation => new JsonObject
            {
                ["mode"] = "fullCancellation",
                ["originalValue"] = TaxDocumentRenderModel.Money(snapshot.Totals.InclVatSatang),
                ["correctedValue"] = TaxDocumentRenderModel.Money(0),
                ["refundedNet"] = Money(note.RefundedNetSatang),
            },
            _ => new JsonObject
            {
                ["mode"] = "adjustment",
                ["originalValue"] = Money(note.OriginalValueSatang),
                ["correctedValue"] = Money(note.CorrectedValueSatang),
                ["refundedNet"] = null,
            },
        };
    }

    private static string? Money(long? satang) => satang is { } value ? TaxDocumentRenderModel.Money(value) : null;

    private static void EnsureSupportedV1(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker)
    {
        EnsureShared(snapshot, "tax/v1");
        if (snapshot.LogoSha256 is not null)
            throw Unsupported("tax/v1", "a logo");
        if (snapshot.Replacement is not null)
            throw Unsupported("tax/v1", "a replacement reference");
        if (marker == TaxDocumentMarker.CancelledCopy)
            throw Unsupported("tax/v1", "the cancelled mark");

        // Fail closed: a kind, form or marker added later is refused until a module version prints it.
        if (snapshot.Kind != TaxDocumentKind.TaxInvoiceReceipt
            || snapshot.Form != TaxDocumentForm.Full
            || marker is not (TaxDocumentMarker.Original or TaxDocumentMarker.Copy))
            throw Unsupported("tax/v1", "this kind, form or marker");
    }

    private static void EnsureSupportedV2(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker)
    {
        EnsureShared(snapshot, "tax/v2");

        if (snapshot.Kind != TaxDocumentKind.TaxInvoiceReceipt
            || snapshot.Form != TaxDocumentForm.Full
            || marker is not (TaxDocumentMarker.Original or TaxDocumentMarker.Copy or TaxDocumentMarker.CancelledCopy))
            throw Unsupported("tax/v2", "this kind, form or marker");
    }

    private static void EnsureSupportedNoteV2(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker)
    {
        const string module = "taxnote/v2";
        if (snapshot.Kind == TaxDocumentKind.TaxInvoiceReceipt)
            throw Unsupported(module, "a tax invoice / receipt (use ForTaxV2)");
        if (snapshot.Form == TaxDocumentForm.Abbreviated)
            throw Unsupported(module, "an abbreviated form");

        // Fail closed: a kind, form, marker or mode added later is refused until a module version prints it.
        if (snapshot.Kind is not (TaxDocumentKind.CreditNote or TaxDocumentKind.DebitNote)
            || snapshot.Form != TaxDocumentForm.Full
            || marker is not (TaxDocumentMarker.Original or TaxDocumentMarker.Copy or TaxDocumentMarker.CancelledCopy))
            throw Unsupported(module, "this kind, form or marker");
        if (snapshot.Note is null)
            throw Unsupported(module, "a note with no note reference");
        if (snapshot.Note.Mode is not (TaxNoteMode.FullCancellation or TaxNoteMode.Adjustment))
            throw Unsupported(module, "this note mode");
    }

    private static void EnsureSupportedAbbreviatedV1(TaxDocumentSnapshot snapshot, TaxDocumentMarker marker)
    {
        const string module = "taxabb/v1";
        if (snapshot.Kind is TaxDocumentKind.CreditNote or TaxDocumentKind.DebitNote)
            throw Unsupported(module, "a credit or debit note");
        if (snapshot.Form == TaxDocumentForm.Full)
            throw Unsupported(module, "a full form (use ForTaxV2)");
        if (snapshot.Kind != TaxDocumentKind.TaxInvoiceReceipt
            || snapshot.Form != TaxDocumentForm.Abbreviated
            || marker is not (TaxDocumentMarker.Original or TaxDocumentMarker.Copy or TaxDocumentMarker.CancelledCopy))
            throw Unsupported(module, "this kind, form or marker");
        if (snapshot.Discount is not null)
            throw Unsupported(module, "a discount");
        if (snapshot.LogoSha256 is not null)
            throw Unsupported(module, "a logo");
        if (snapshot.Totals.WithheldSatang > 0)
            throw Unsupported(module, "withholding tax");
    }

    private static void EnsureShared(TaxDocumentSnapshot snapshot, string module)
    {
        if (snapshot.Kind == TaxDocumentKind.CreditNote)
            throw Unsupported(module, "a credit note");
        if (snapshot.Kind == TaxDocumentKind.DebitNote)
            throw Unsupported(module, "a debit note");
        if (snapshot.Form == TaxDocumentForm.Abbreviated)
            throw Unsupported(module, "an abbreviated form");
    }

    private static NotSupportedException Unsupported(string module, string what) =>
        new($"The Typst {module} module cannot print {what}; rendering it would change the issued document.");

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

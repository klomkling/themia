using Themia.ETax.Typst;
using Themia.Pdf.Typst;
using Xunit;

namespace Themia.ETax.Tests;

/// <summary>
/// The catalog decides what may be ISSUED under <c>tax/v2</c> / <c>taxnote/v2</c>; the builders decide what can be PRINTED. A combination the catalog
/// accepts that the renderer throws on is a numbered document that can never be delivered (the sender retries it to MaxAttempts, then fails it).
/// </summary>
public sealed class TypstCatalogBuilderMatrixTests
{
    private static readonly TypstTaxDocumentTemplateCatalog Catalog = new();
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private sealed class NoopTypst : ITypstPdfRenderer
    {
        public Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default) =>
            Task.FromResult(new TypstRenderResult([1], "noop"));
    }

    private sealed class Logos(TaxDocumentLogo logo) : ITaxDocumentLogoSource
    {
        public Task<TaxDocumentLogo?> GetCurrentAsync(string sellerId, CancellationToken ct = default) => Task.FromResult<TaxDocumentLogo?>(logo);
        public Task<TaxDocumentLogo?> FindAsync(string sellerId, string sha256, CancellationToken ct = default) => Task.FromResult<TaxDocumentLogo?>(logo);
    }

    private static TaxDocumentSnapshot BaseFor(TaxDocumentKind kind, TaxNoteMode mode) => (kind, mode) switch
    {
        (TaxDocumentKind.TaxInvoiceReceipt, _) => Samples.Receipt(),
        (TaxDocumentKind.CreditNote, TaxNoteMode.FullCancellation) => Samples.FullCancellationCreditNote(),
        _ => Samples.AdjustmentNote(kind, 214_000, 107_000),
    };

    private static TaxDocumentSnapshot Variant(
        TaxDocumentKind kind, TaxNoteMode mode, TaxDocumentForm form, TaxPaymentMethod? method, bool discount, TaxDocumentLogo? logo)
    {
        var snapshot = BaseFor(kind, mode) with { Form = form, Payment = method is { } m ? new TaxPayment { Method = m, Date = new DateOnly(2026, 10, 14) } : null };
        if (form == TaxDocumentForm.Abbreviated)
            snapshot = snapshot with { Totals = snapshot.Totals with { WithheldSatang = 0, NetReceivedSatang = snapshot.Totals.InclVatSatang } };
        if (discount)
            snapshot = snapshot with { Discount = new TaxDocumentDiscount { Description = "Credit applied", AmountExVatSatang = 1_000 } };
        return logo is null ? snapshot : snapshot with { LogoSha256 = logo.Sha256 };
    }

    private static IEnumerable<(TaxDocumentKind Kind, TaxNoteMode Mode)> KindsAndModes() =>
    [
        (TaxDocumentKind.TaxInvoiceReceipt, TaxNoteMode.Adjustment),
        (TaxDocumentKind.CreditNote, TaxNoteMode.FullCancellation),
        (TaxDocumentKind.CreditNote, TaxNoteMode.Adjustment),
        (TaxDocumentKind.DebitNote, TaxNoteMode.Adjustment),
    ];

    private static IEnumerable<TaxPaymentMethod?> Methods() => [null, .. Enum.GetValues<TaxPaymentMethod>().Cast<TaxPaymentMethod?>()];

    // What issue time accepts (TaxDocumentService.CatalogErrors + logo gate), asked of the same catalog.
    private static bool IssueAccepts(string stored, TaxDocumentForm form, TaxPaymentMethod? method, bool discount, bool withLogo) =>
        Catalog.PrintsForm(stored, form)
        && (method is not { } m || Catalog.PrintsPaymentMethod(stored, m))
        && (!discount || Catalog.PrintsDiscount(stored))
        && (!withLogo || Catalog.HasLogoSlot(stored));

    [Fact]
    public async Task Renderer_ShouldNotThrow_ForEveryCombinationTheCatalogAcceptsAtIssueTime()
    {
        var logo = new TaxDocumentLogo(PngBytes);
        var renderer = new TypstTaxDocumentRenderer(new NoopTypst(), new Logos(logo));
        var accepted = 0;
        var refused = 0;

        foreach (var (kind, mode) in KindsAndModes())
        foreach (var form in Enum.GetValues<TaxDocumentForm>())
        foreach (var marker in Enum.GetValues<TaxDocumentMarker>())
        foreach (var method in Methods())
        foreach (var discount in new[] { false, true })
        foreach (var withLogo in new[] { false, true })
        {
            if (kind != TaxDocumentKind.TaxInvoiceReceipt && form == TaxDocumentForm.Abbreviated)
            {
                Assert.Throws<ArgumentException>(() => Catalog.StoredVersionFor(TypstTaxDocumentTemplateCatalog.FamilyVersion, kind, form));
                refused++;
                continue;
            }

            var stored = Catalog.StoredVersionFor(TypstTaxDocumentTemplateCatalog.FamilyVersion, kind, form);
            if (!IssueAccepts(stored, form, method, discount, withLogo))
            {
                refused++;
                continue;
            }

            accepted++;
            var snapshot = Variant(kind, mode, form, method, discount, withLogo ? logo : null);
            var combination = $"{kind} {mode} {form} {marker} {method} discount={discount} logo={withLogo}";
            var ex = await Record.ExceptionAsync(() => renderer.RenderForSellerAsync("seller-1", snapshot, stored, marker));
            Assert.True(ex is null, $"issue time accepts [{combination}] but the renderer throws {ex?.GetType().Name}: {ex?.Message}");
        }

        Assert.True(accepted > 0 && refused > 0, $"vacuous matrix: accepted={accepted} refused={refused}");
    }

    [Fact]
    public void Catalog_ShouldPrintEveryPaymentMethodOnReceipts_AndDiscountAndLogoOnlyWhereSupported()
    {
        foreach (var method in Enum.GetValues<TaxPaymentMethod>())
        {
            Assert.True(Catalog.PrintsPaymentMethod(TypstTaxDocumentTemplateCatalog.ReceiptVersion, method), method.ToString());
            Assert.True(Catalog.PrintsPaymentMethod(TypstTaxDocumentTemplateCatalog.AbbreviatedVersion, method), method.ToString());
            Assert.False(Catalog.PrintsPaymentMethod(TypstTaxDocumentTemplateCatalog.NoteVersion, method), method.ToString());
        }

        Assert.True(Catalog.PrintsDiscount(TypstTaxDocumentTemplateCatalog.ReceiptVersion));
        Assert.False(Catalog.PrintsDiscount(TypstTaxDocumentTemplateCatalog.AbbreviatedVersion));
        Assert.False(Catalog.PrintsDiscount(TypstTaxDocumentTemplateCatalog.NoteVersion));

        Assert.True(Catalog.HasLogoSlot(TypstTaxDocumentTemplateCatalog.ReceiptVersion));
        Assert.False(Catalog.HasLogoSlot(TypstTaxDocumentTemplateCatalog.AbbreviatedVersion));
        Assert.True(Catalog.HasLogoSlot(TypstTaxDocumentTemplateCatalog.NoteVersion));
    }

    [Fact]
    public void ReceiptData_ShouldCarryEveryPaymentMethodDistinctly_AsTheCatalogClaims()
    {
        var nodes = Enum.GetValues<TaxPaymentMethod>()
            .Select(m => TaxDocumentTypstData.ForTaxV2(Variant(TaxDocumentKind.TaxInvoiceReceipt, TaxNoteMode.Adjustment, TaxDocumentForm.Full, m, false, null)))
            .Select(d => System.Text.Json.JsonDocument.Parse(d.DataJson).RootElement.GetProperty("payment").GetRawText())
            .ToList();

        Assert.Equal(nodes.Count, nodes.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void ReceiptData_ShouldCarryTheDiscount_AsTheCatalogClaims()
    {
        var plain = TaxDocumentTypstData.ForTaxV2(Variant(TaxDocumentKind.TaxInvoiceReceipt, TaxNoteMode.Adjustment, TaxDocumentForm.Full, null, false, null));
        var discounted = TaxDocumentTypstData.ForTaxV2(Variant(TaxDocumentKind.TaxInvoiceReceipt, TaxNoteMode.Adjustment, TaxDocumentForm.Full, null, true, null));

        Assert.Contains("Credit applied", discounted.DataJson, StringComparison.Ordinal);
        Assert.DoesNotContain("Credit applied", plain.DataJson, StringComparison.Ordinal);
    }
}

using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Themia.ETax;
using UglyToad.PdfPig;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// Compiles and renders <c>taxabb/v1/taxabb.typ</c> with the real pinned typst binary and checks §86/6 requirements
/// via PdfPig text extraction (abbreviated title, no buyer PII, ex-VAT subtotal label, VAT-included Grand Total bar,
/// and CancelledCopy watermark). Set <c>TYPST_PATH</c> locally; CI sets <c>THEMIA_REQUIRE_TYPST=1</c>.
/// </summary>
[Trait("Category", "Integration")]
public sealed class TaxAbbV1RenderTests
{
    private const string PinnedVersion = "typst 0.15.1 (9dfd3a08)";
    private const string MainSource = "#import \"/themia/taxabb/v1/taxabb.typ\": taxabb-document\n#taxabb-document(json(\"data.json\"))\n";

    private static TaxDocumentSnapshot AbbreviatedSnapshot(int lineCount = 1, TaxPayment? payment = null)
    {
        var lines = Enumerable.Range(1, lineCount)
            .Select(i => new TaxDocumentLine
            {
                Description = $"บริการรายการที่ {i}",
                Quantity = 1,
                Unit = "รายการ",
                UnitPriceSatang = 10_000,
                AmountExVatSatang = 10_000,
            })
            .ToArray();
        var exVat = lineCount * 10_000L;
        var amounts = VatMath.AddVat(exVat, 700);
        return new TaxDocumentSnapshot
        {
            Kind = TaxDocumentKind.TaxInvoiceReceipt,
            Form = TaxDocumentForm.Abbreviated,
            DocumentNumber = "RTA-2026-000001",
            IssueDate = new DateOnly(2026, 10, 14),
            Seller = new TaxParty
            {
                Name = "บริษัท ตัวอย่าง จำกัด",
                TaxId = "0105536078673",
                Branch = "00000",
                Address = "1 ถนนพหลโยธิน กรุงเทพมหานคร",
            },
            Buyer = new TaxParty
            {
                Name = "สมชาย ใจดี",
                TaxId = "1101700230708",
                Branch = "00001",
                Address = "99 สุขุมวิท กรุงเทพมหานคร",
            },
            Lines = lines,
            Totals = new TaxDocumentTotals
            {
                ExVatSatang = amounts.ExVatSatang,
                VatSatang = amounts.VatSatang,
                InclVatSatang = amounts.InclVatSatang,
                WithheldSatang = 0,
                NetReceivedSatang = amounts.InclVatSatang,
                VatRateBasisPoints = 700,
            },
            Payment = payment,
        };
    }

    private static TypstPdfRenderer NewRenderer(string typstPath) => new(
        Microsoft.Extensions.Options.Options.Create(new ThemiaTypstOptions { ExecutablePath = typstPath, ExpectedVersion = PinnedVersion }),
        NullLogger<TypstPdfRenderer>.Instance);

    private static string ExtractAllText(byte[] pdfBytes)
    {
        using var pdf = PdfDocument.Open(pdfBytes);
        return string.Join("\n", pdf.GetPages().Select(p => p.Text));
    }

    private static string StripControlChars(string text) =>
        new(text.Where(c => !char.IsControl(c) || c == '\n').ToArray());

    [Fact]
    public async Task TaxAbbV1_ShouldCompileDeterministically_StripBuyerPii_AndPrintStatutoryLabels()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;

        using var renderer = NewRenderer(typst);
        var data = TaxDocumentTypstData.ForTaxAbbreviatedV1(
            AbbreviatedSnapshot(lineCount: 1, payment: new TaxPayment { Method = TaxPaymentMethod.Card, Date = new DateOnly(2026, 10, 14) }));
        var doc = new TypstDocument(MainSource, data.DataJson, data.CreationTimestampUtc, data.Files);

        var first = await renderer.RenderAsync(doc);
        var second = await renderer.RenderAsync(doc);

        Assert.Equal(first.Pdf, second.Pdf);
        using (var json = JsonDocument.Parse(data.DataJson))
            Assert.Equal("ใบกำกับภาษีอย่างย่อ/ใบเสร็จรับเงิน", json.RootElement.GetProperty("titleTh").GetString());

        // PdfPig splits/duplicates Sarabun Thai GSUB/GPOS marks in typst 0.15.1 output (e.g.
        // "ยกเลิ\x05ก", "บริ\x03ษัษัท", "จำ\x10า"), so assert exact ASCII/digit counterparts from the
        // same template blocks (matching the convention of the other *RenderTests.cs suites).
        var text = ExtractAllText(first.Pdf);
        var cleaned = StripControlChars(text);
        var digitsOnly = new string(text.Where(char.IsDigit).ToArray());
        Assert.Contains("Abbreviated Tax Invoice", text, StringComparison.Ordinal);
        Assert.Contains("Subtotal ex VAT", text, StringComparison.Ordinal);
        Assert.Contains("Total (VAT included)", text, StringComparison.Ordinal);
        Assert.Contains("RTA-2026-000001", text, StringComparison.Ordinal);
        Assert.Contains("0105536078673", digitsOnly, StringComparison.Ordinal);

        Assert.DoesNotContain("สมชาย", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("1101700230708", digitsOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("สุขุมวิท", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("ผู้ซื้อ", cleaned, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TaxAbbV1_ShouldPrintCancelledWatermark_AndSupportEmptyPaymentAndMultiplePages()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;

        using var renderer = NewRenderer(typst);
        var data = TaxDocumentTypstData.ForTaxAbbreviatedV1(AbbreviatedSnapshot(lineCount: 40, payment: null), TaxDocumentMarker.CancelledCopy);
        var doc = new TypstDocument(MainSource, data.DataJson, data.CreationTimestampUtc, data.Files);

        var rendered = await renderer.RenderAsync(doc);
        using var pdf = PdfDocument.Open(rendered.Pdf);
        var text = string.Join("\n", pdf.GetPages().Select(p => p.Text));
        var cleaned = StripControlChars(text);
        var digitsOnly = new string(text.Where(char.IsDigit).ToArray());

        Assert.True(pdf.NumberOfPages >= 2, $"Expected multi-page output for 40 lines, got {pdf.NumberOfPages}");
        Assert.Contains("CANCELLED", text, StringComparison.Ordinal);
        Assert.DoesNotContain("สมชาย", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("1101700230708", digitsOnly, StringComparison.Ordinal);
    }
}

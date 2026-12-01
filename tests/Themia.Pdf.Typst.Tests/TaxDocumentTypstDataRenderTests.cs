using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;
using Themia.ETax;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// The public ETax builder must produce exactly the data the tax/v1 fixtures pin, and the PDF those fixtures render to.
/// The data comparison always runs; the render needs TYPST_PATH (see <see cref="RealTypstTests"/>).
/// </summary>
public sealed class TaxDocumentTypstDataRenderTests
{
    internal const string PinnedVersion = "typst 0.15.1 (9dfd3a08)";
    private const string Main = """
        #import "/themia/tax/v1/tax.typ": tax-document
        #tax-document(json("data.json"))
        """;

    [Theory]
    [InlineData("tax-one-line.json", 1)]
    [InlineData("tax-forty-lines.json", 40)]
    public async Task ForTaxV1_ShouldMatchTheFixtureBytes_WhenBuiltFromTheSameSnapshot(string fixture, int lines)
    {
        var data = TaxDocumentTypstData.ForTaxV1(Invoice(lines));

        Assert.Equal(await ReadFixture(fixture), data.DataJson);
    }

    [Theory]
    [InlineData(1, "82e5340ae6243930c0d7da704495f1f3e3161669d82813b4a7fca8d75020a6f9")]
    [InlineData(40, "666c19c5532ed3e5d375c0640d4eff0bb2569f0ad88fad8629b8b31fb6e18fb4")]
    public async Task ForTaxV1_ShouldRenderTheFixturePdf_WhenRenderedTwice(int lines, string expectedSha256)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = CreateRenderer(typst);
        var data = TaxDocumentTypstData.ForTaxV1(Invoice(lines));
        var document = new TypstDocument(Main, data.DataJson, data.CreationTimestampUtc);

        var first = await renderer.RenderAsync(document);
        var second = await renderer.RenderAsync(document);

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant());
    }

    [Fact]
    public async Task ForTaxV1_ShouldRender_WhenReceiptHasNoPayment()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = CreateRenderer(typst);
        var data = TaxDocumentTypstData.ForTaxV1(Invoice(1) with { Payment = null });

        var result = await renderer.RenderAsync(new TypstDocument(Main, data.DataJson, data.CreationTimestampUtc));

        Assert.NotEmpty(result.Pdf);
    }

    internal static TypstPdfRenderer CreateRenderer(string typst) => new(
        Microsoft.Extensions.Options.Options.Create(new ThemiaTypstOptions { ExecutablePath = typst, ExpectedVersion = PinnedVersion }),
        NullLogger<TypstPdfRenderer>.Instance);

    internal static Task<string> ReadFixture(string name) => File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    // The same synthetic invoice the fixtures were generated from (tools/Themia.Pdf.Typst.Spike Cases "one-line" / "forty-lines").
    internal static TaxDocumentSnapshot Invoice(int lineCount)
    {
        var lines = lineCount == 1
            ? [Line("Boost package", 100_000, 1)]
            : Enumerable.Range(1, lineCount).Select(i => Line($"บริการรายเดือน แพ็กเกจที่ {i}", 10_000L * i, i)).ToList();
        var vat = VatMath.AddVat(lines.Sum(l => l.AmountExVatSatang), 700);
        return new TaxDocumentSnapshot
        {
            Kind = TaxDocumentKind.TaxInvoiceReceipt,
            DocumentNumber = "TAX-2026-000001",
            IssueDate = new DateOnly(2026, 10, 14),
            Seller = new TaxParty { Name = "บริษัท ตัวอย่าง จำกัด", TaxId = "0105536078673", Branch = "00000", Address = "1 ถนนสุขุมวิท แขวงคลองเตย เขตคลองเตย กรุงเทพมหานคร 10110" },
            Buyer = new TaxParty { Name = "คุณสมชาย ใจดี", TaxId = "1101700230708", Branch = null, Address = "99/9 หมู่ 3 ตำบลในเมือง อำเภอเมือง จังหวัดขอนแก่น 40000" },
            Lines = lines,
            Payment = new TaxPayment { Method = TaxPaymentMethod.Transfer, Date = new DateOnly(2026, 10, 14) },
            Totals = new TaxDocumentTotals
            {
                ExVatSatang = vat.ExVatSatang,
                VatSatang = vat.VatSatang,
                InclVatSatang = vat.InclVatSatang,
                WithheldSatang = 0,
                NetReceivedSatang = vat.InclVatSatang,
                VatRateBasisPoints = 700,
            },
        };
    }

    internal static TaxDocumentLine Line(string description, long unitPriceSatang, int quantity) => new()
    {
        Description = description,
        Quantity = quantity,
        Unit = "ชิ้น",
        UnitPriceSatang = unitPriceSatang,
        AmountExVatSatang = unitPriceSatang * quantity,
    };
}

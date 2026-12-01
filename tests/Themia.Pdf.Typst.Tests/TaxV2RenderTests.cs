using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Themia.ETax;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// tax/v2 is fed by <see cref="TaxDocumentTypstData.ForTaxV2"/>. The data comparison always runs; the renders need
/// TYPST_PATH (see <see cref="RealTypstTests"/>). Pinned hashes freeze the module: a changed pixel is a new version.
/// </summary>
public sealed partial class TaxV2RenderTests
{
    private const string Main = """
        #import "/themia/tax/v2/tax.typ": tax-document
        #tax-document(json("data.json"))
        """;

    private static TaxDocumentReplacement Replaces() => new()
    {
        ReplacesDocumentId = Guid.Parse("00000000-0000-0000-0000-000000000001"),
        OriginalDocumentNumber = "TAX-2026-000000",
        OriginalIssueDate = new DateOnly(2026, 10, 1),
        Reason = "wrong buyer name",
    };

    private static (TaxDocumentSnapshot Snapshot, TaxDocumentMarker Marker) Case(string name) => name switch
    {
        "one-line" => (TaxDocumentTypstDataRenderTests.Invoice(1), TaxDocumentMarker.Original),
        "forty-lines" => (TaxDocumentTypstDataRenderTests.Invoice(40), TaxDocumentMarker.Original),
        "replacement" => (TaxDocumentTypstDataRenderTests.Invoice(1) with { Replacement = Replaces() }, TaxDocumentMarker.Original),
        "cancelled" => (TaxDocumentTypstDataRenderTests.Invoice(1), TaxDocumentMarker.CancelledCopy),
        "copy" => (TaxDocumentTypstDataRenderTests.Invoice(1), TaxDocumentMarker.Copy),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("tax-one-line.json", "one-line")]
    [InlineData("tax-forty-lines.json", "forty-lines")]
    [InlineData("tax-v2-replacement.json", "replacement")]
    [InlineData("tax-v2-cancelled.json", "cancelled")]
    public async Task ForTaxV2_ShouldMatchTheFixtureBytes_WhenBuiltFromTheSameSnapshot(string fixture, string name)
    {
        var (snapshot, marker) = Case(name);

        Assert.Equal(await TaxDocumentTypstDataRenderTests.ReadFixture(fixture), TaxDocumentTypstData.ForTaxV2(snapshot, marker).DataJson);
    }

    [Theory]
    [InlineData("one-line", 1, "3f734601756875c0280516334ffdb7471c1b275ecd5fd63df27b1439943f47cf")]
    [InlineData("forty-lines", 2, "81d6c4859639e7f8851edf42983a69aed895920e2408f8bd6806623ab678b091")]
    [InlineData("replacement", 1, "32b482fd0a04a2c55431eb59cef53621080f4cc18e7dad8ad50be2335d98d93e")]
    [InlineData("cancelled", 1, "73fd116b67ff8ade15eff31dbf3dac1107c7016cd1081f8134fb061e29dbee51")]
    [InlineData("copy", 1, "dc0d7bebf4f25f8f114f5634c79c8875e298c6851047f95afa642086e6247ef4")]
    public async Task ForTaxV2_ShouldRenderThePinnedPdf_WhenRenderedTwice(string name, int pages, string expectedSha256)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var (snapshot, marker) = Case(name);
        var document = ToDocument(TaxDocumentTypstData.ForTaxV2(snapshot, marker));

        var first = await renderer.RenderAsync(document);
        var second = await renderer.RenderAsync(document);

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(pages, PageCount(first.Pdf));
        Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant());
    }

    // The page budget (32 rows alone; 32 then 34 with the closing blocks) is shared with the other templates, so v2 must fit it.
    [Theory]
    [InlineData(32, false, 1)]
    [InlineData(66, false, 2)]
    [InlineData(66, true, 2)]
    public async Task ForTaxV2_ShouldFitThePageBudget_WhenRowsAreAtTheLimit(int lines, bool discountAndWithholding, int pages)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var snapshot = TaxDocumentTypstDataRenderTests.Invoice(lines);
        if (discountAndWithholding)
            snapshot = WithDiscountAndWithholding(snapshot);

        var result = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxV2(snapshot, TaxDocumentMarker.CancelledCopy)));

        Assert.Equal(pages, PageCount(result.Pdf));
    }

    [Fact]
    public async Task ForTaxV2_ShouldRender_WhenOptionalDataIsAbsent()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var snapshot = TaxDocumentTypstDataRenderTests.Invoice(1) with { Payment = null };
        snapshot = snapshot with { Buyer = new TaxParty { Name = string.Concat(Enumerable.Repeat("ผู้ซื้อชื่อยาวมาก ", 12)), TaxId = null, Branch = null, Address = null } };

        var result = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxV2(snapshot)));

        Assert.Equal(1, PageCount(result.Pdf));
    }

    private static TaxDocumentSnapshot WithDiscountAndWithholding(TaxDocumentSnapshot snapshot)
    {
        const long discount = 100_000;
        var vat = VatMath.AddVat(snapshot.Lines.Sum(l => l.AmountExVatSatang) - discount, 700);
        var withheld = vat.ExVatSatang * 3 / 100;
        return snapshot with
        {
            Discount = new TaxDocumentDiscount { Description = "ส่วนลดพิเศษ", AmountExVatSatang = discount },
            Totals = snapshot.Totals with
            {
                ExVatSatang = vat.ExVatSatang,
                VatSatang = vat.VatSatang,
                InclVatSatang = vat.InclVatSatang,
                WithheldSatang = withheld,
                NetReceivedSatang = vat.InclVatSatang - withheld,
            },
        };
    }

    private static TypstDocument ToDocument(TaxDocumentTypstData data) => new(Main, data.DataJson, data.CreationTimestampUtc);

    private static int PageCount(byte[] pdf) => int.Parse(PagesCountRegex().Match(System.Text.Encoding.Latin1.GetString(pdf)).Groups[1].Value);

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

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
        "replacement-cancelled" => (TaxDocumentTypstDataRenderTests.Invoice(1) with { Replacement = Replaces() }, TaxDocumentMarker.CancelledCopy),
        "copy" => (TaxDocumentTypstDataRenderTests.Invoice(1), TaxDocumentMarker.Copy),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("tax-one-line.json", "one-line")]
    [InlineData("tax-v2-forty-lines.json", "forty-lines")]
    [InlineData("tax-v2-replacement.json", "replacement")]
    [InlineData("tax-v2-cancelled.json", "cancelled")]
    public async Task ForTaxV2_ShouldMatchTheFixtureBytes_WhenBuiltFromTheSameSnapshot(string fixture, string name)
    {
        var (snapshot, marker) = Case(name);

        Assert.Equal(await TaxDocumentTypstDataRenderTests.ReadFixture(fixture), TaxDocumentTypstData.ForTaxV2(snapshot, marker).DataJson);
    }

    [Theory]
    [InlineData("one-line", 1, "b9afddcdd6b22f8d573bd7c15e3897046c71f2e0d8d1fac14911ffd23d3d6047")]
    [InlineData("forty-lines", 3, "28641cfa5876b87143cad7ca11023d5f8aa1c63a0feace09165c16a81335f7fb")]
    [InlineData("replacement", 1, "296de816c1f346f81786e66354f9b82e06f7214452c2c65204af032d0296a197")]
    [InlineData("cancelled", 1, "733b5737d459ae51cd7792cd9cf67681c2215c7d850d7a78e0fbb5c1421f5c95")]
    [InlineData("replacement-cancelled", 1, "26bdc201055e948be97dfa1ed9d766b1fc224f3434d770eb65b09c12fff5bb55")]
    [InlineData("copy", 1, "e555b559d6f3f15238409eff8060daae9463982558a7d10096e9b2ae97c3c7a4")]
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

    // The v2 page budget (TaxDocumentPageSize.A4PortraitSpaced: 9 rows alone; 9 then 11 with the closing blocks) at the limit.
    [Theory]
    [InlineData(9, false, 1)]
    [InlineData(20, false, 2)]
    [InlineData(20, true, 2)]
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

    private static TaxDocumentLogo ReadLogo(string name) =>
        new(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Logos", name)));

    private static TaxDocumentSnapshot WithLogo(TaxDocumentSnapshot snapshot, TaxDocumentLogo logo) => snapshot with { LogoSha256 = logo.Sha256 };

    // The worst case the page slack was sized for: two-line addresses, wrapped descriptions, a replacement reference, discount and withholding.
    private static TaxDocumentSnapshot Crowded(int lines, bool addr = true, bool repl = true, bool disc = true, bool wrap = true)
    {
        const string LongAddress = "เลขที่ 1234/56 หมู่บ้านตัวอย่างการเคหะ ซอยสุขุมวิท 101/1 ถนนสุขุมวิท แขวงบางจาก เขตพระโขนง กรุงเทพมหานคร 10260";
        const string LongDescription = "บริการรายเดือน แพ็กเกจพรีเมียม พร้อมบริการติดตั้งและฝึกอบรมการใช้งานระบบสำหรับเจ้าหน้าที่ทุกแผนก ตามใบเสนอราคาเลขที่ 2026-00123";
        var snapshot = TaxDocumentTypstDataRenderTests.Invoice(lines);
        if (disc)
            snapshot = WithDiscountAndWithholding(snapshot);
        var wrapped = snapshot.Lines.Select((l, i) => wrap && i % 8 == 3 ? l with { Description = LongDescription } : l).ToList();
        return snapshot with
        {
            Lines = wrapped,
            Seller = addr ? snapshot.Seller with { Address = LongAddress } : snapshot.Seller,
            Buyer = addr ? snapshot.Buyer with { Address = LongAddress } : snapshot.Buyer,
            Replacement = repl ? Replaces() : null,
        };
    }

    [Theory]
    [InlineData("square.png", "70a5d63e74fbe3f6e83df2063c8d79889f8ac7e507f75c629153b7c67b766d39")]
    [InlineData("square.jpg", "0124ee0d6c90aa694a157d7ba90e2adbf172cad785ad7814e1e35cdda1528f32")]
    [InlineData("wide.png", "5374071439619adfc370c49b87ed5c8ea2f1dcd122e667f4211b50784c8b411f")]
    [InlineData("tall.png", "9f3e845a5d37780b8b73ad86006dfd7e9c250746ac405ad4bb908eef9d475ece")]
    [InlineData("progressive.jpg", "88fc711071f459da6fe9fa1cf7e99ecad2d02443c283f273ac51796873e56fd1")]
    [InlineData("depth16.png", "70a5d63e74fbe3f6e83df2063c8d79889f8ac7e507f75c629153b7c67b766d39")]
    [InlineData("cmyk.jpg", "2a862140ce6f9dcf5ded53156d44dcd83d139dac4fbef9bf0c9f3e5cd4e77deb")]
    public async Task ForTaxV2_ShouldRenderTheLogo_WhenTheSnapshotRecordsOne(string file, string expectedSha256)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var logo = ReadLogo(file);
        var document = ToDocument(TaxDocumentTypstData.ForTaxV2(WithLogo(TaxDocumentTypstDataRenderTests.Invoice(1), logo), TaxDocumentMarker.Original, logo));

        var first = await renderer.RenderAsync(document);
        var second = await renderer.RenderAsync(document);
        var withoutLogo = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxV2(TaxDocumentTypstDataRenderTests.Invoice(1))));

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.NotEqual(withoutLogo.Pdf, first.Pdf);
        Assert.Equal(1, PageCount(first.Pdf));
        Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant());
    }

    // Logo on every page (full head 16 mm, compact head 13 mm), at the page capacities: 9 alone, 9 + 11, and 9 + 20 + 11 with a full middle page.
    [Theory]
    [InlineData(9, 1)]
    [InlineData(20, 2)]
    [InlineData(40, 3)]
    public async Task ForTaxV2_ShouldFitThePageBudget_WhenCrowdedWithALogo(int lines, int pages)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var logo = ReadLogo("square.png");
        var snapshot = WithLogo(Crowded(lines), logo);

        var result = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxV2(snapshot, TaxDocumentMarker.CancelledCopy, logo)));

        Assert.Equal(pages, PageCount(result.Pdf));
    }

    [Theory]
    [InlineData(9, 1)]
    [InlineData(20, 2)]
    [InlineData(40, 3)]
    public async Task ForTaxV2_ShouldFitThePageBudget_WhenCrowdedWithoutALogo(int lines, int pages)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        var result = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxV2(Crowded(lines), TaxDocumentMarker.CancelledCopy)));

        Assert.Equal(pages, PageCount(result.Pdf));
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

    private static TypstDocument ToDocument(TaxDocumentTypstData data) => new(Main, data.DataJson, data.CreationTimestampUtc, data.Files);

    private static int PageCount(byte[] pdf) => PagesCountRegex().Matches(System.Text.Encoding.Latin1.GetString(pdf)).Max(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

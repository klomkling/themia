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
    [InlineData("tax-v2-forty-lines.json", "forty-lines")]
    [InlineData("tax-v2-replacement.json", "replacement")]
    [InlineData("tax-v2-cancelled.json", "cancelled")]
    public async Task ForTaxV2_ShouldMatchTheFixtureBytes_WhenBuiltFromTheSameSnapshot(string fixture, string name)
    {
        var (snapshot, marker) = Case(name);

        Assert.Equal(await TaxDocumentTypstDataRenderTests.ReadFixture(fixture), TaxDocumentTypstData.ForTaxV2(snapshot, marker).DataJson);
    }

    [Theory]
    [InlineData("one-line", 1, "e140f4c4d3e33e1716138c22559bb82f747b0aabb5a3870ab0babb66828f9765")]
    [InlineData("forty-lines", 4, "2bda9789743e3f45a1ca9245e9e4063133ef2a04a905a9e87e8a10c101f02a61")]
    [InlineData("replacement", 1, "78e6121450a73a850bf117a33797ba404f35bcc516a9f3aa52d1833fe5d63186")]
    [InlineData("cancelled", 1, "9011e167552b4ed0923932f2347bef8f0fc70f64b3abd709126f9251d09859a2")]
    [InlineData("copy", 1, "905734a637468019e4aa6908481f77c4aa5ac37e34470b29244c4728e50d0261")]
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

    // The v2 page budget (TaxDocumentPageSize.A4PortraitSpaced: 8 rows alone; 8 then 10 with the closing blocks) at the limit.
    [Theory]
    [InlineData(8, false, 1)]
    [InlineData(18, false, 2)]
    [InlineData(18, true, 2)]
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
    [InlineData("square.png", "84c57c19ad18753791fcd30aa8f0234be669911802f13645bef3e1d47e5d384a")]
    [InlineData("square.jpg", "632e9df08d0d2c637ce98d943eee1912fab0368c6fcb738eeb18d980949f72ec")]
    [InlineData("wide.png", "227ffdda58cb4d90db15a45d91925369176cc4edc9edd0571de96d7ddd403868")]
    [InlineData("tall.png", "e08ea24e9607cfeceb3833b2a243fc20a28035dfd7aa271b34fe430816b77004")]
    [InlineData("progressive.jpg", "f3f234ffea31aa7b668cde2b40821a86f25f59a6cdc9ad84a4339278d220e459")]
    [InlineData("depth16.png", "84c57c19ad18753791fcd30aa8f0234be669911802f13645bef3e1d47e5d384a")]
    [InlineData("cmyk.jpg", "8297a20807caf9ad508f8686d1491de71dd6e0c751e9b0070dff140e6031648d")]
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

    // Logo on every page (full head 16 mm, compact head 13 mm), at the page capacities: 8 alone, 8 + 10, and 8 + 20 + 10 with a full middle page.
    [Theory]
    [InlineData(8, 1)]
    [InlineData(18, 2)]
    [InlineData(38, 3)]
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
    [InlineData(8, 1)]
    [InlineData(18, 2)]
    [InlineData(38, 3)]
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

    private static int PageCount(byte[] pdf) => int.Parse(PagesCountRegex().Match(System.Text.Encoding.Latin1.GetString(pdf)).Groups[1].Value);

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

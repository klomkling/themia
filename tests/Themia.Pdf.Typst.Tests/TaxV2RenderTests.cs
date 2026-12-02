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
    [InlineData("one-line", 1, "f81ac21c3985eb85f844737687a59fbf66621f781069a5dc28fbfb41592c540b")]
    [InlineData("forty-lines", 3, "32c8c28050f2b77f10a624a108a800f271af91f12261e6ffe3a1270bdd51c0dc")]
    [InlineData("replacement", 1, "7c5ffb64804596b3e849797e837eddba6f420b72f65d8fbe22f0c20a610ad9d5")]
    [InlineData("cancelled", 1, "ea5fdaa1ae76b1a31d0d654b63ee97b7ea25624b6e181a06f465544cf7be6c18")]
    [InlineData("copy", 1, "ef70c88eb0061c9136ce6d016981f15093085516111ac1213e7183fa7a687ee3")]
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

    // The v2 page budget (TaxDocumentPageSize.A4PortraitSpaced: 13 rows alone; 13 then 14 with the closing blocks) at the limit.
    [Theory]
    [InlineData(13, false, 1)]
    [InlineData(27, false, 2)]
    [InlineData(27, true, 2)]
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
    [InlineData("square.png", "c191bda41efd002ce8ec94982a5865884a32e541d949b422723050a4304888ae")]
    [InlineData("square.jpg", "2d788a6b029c9ea92393a751730ca2e592b2e095710d68f363f668b1c23f2e87")]
    [InlineData("wide.png", "13b72a88b0bc4db436f8c98fe227776f1151c0a1c28dc4db1962e0791d62b255")]
    [InlineData("tall.png", "535636d234f8196b9abdb1f1508b5989bbf2e33f52e1066d4eb6183e5817251c")]
    [InlineData("progressive.jpg", "0f5610f731849e869f2cca9956441e122f987f6b94c7101cd272625acb2034de")]
    [InlineData("depth16.png", "c191bda41efd002ce8ec94982a5865884a32e541d949b422723050a4304888ae")]
    [InlineData("cmyk.jpg", "c7f8aa4f8bd90db3244cb839bb05945e4e08e27932867ae9ab02fa3c9051416d")]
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

    // Logo on every page (full head 16 mm, compact head 13 mm), at the page capacities: 13 alone, 13 + 14, and 13 + 23 + 14 with a full middle page.
    [Theory]
    [InlineData(13, 1)]
    [InlineData(27, 2)]
    [InlineData(50, 3)]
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
    [InlineData(13, 1)]
    [InlineData(27, 2)]
    [InlineData(50, 3)]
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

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
    [InlineData("one-line", 1, "2446bcb565df5b541b2728456167002ef97e4bf722171e2445ddfacddd7709f9")]
    [InlineData("forty-lines", 2, "93831d398b2c373a6c2ca88edf2d4b611573c535998d9340e4daefa99604e786")]
    [InlineData("replacement", 1, "24d893c945b4600dd2b09c6fda4edbd442f11a767ec7561eaac4b9d44f2576c0")]
    [InlineData("cancelled", 1, "0eb1f83500dd6d520f0b388dca4451661b188e8f756346d936f19d831bc472f3")]
    [InlineData("copy", 1, "47ac35dc6027e9e298d1f0e363ca89f87f238845e4660016ce899261f2e637ef")]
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

    private static TaxDocumentLogo ReadLogo(string name) =>
        new(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Logos", name)));

    private static TaxDocumentSnapshot WithLogo(TaxDocumentSnapshot snapshot, TaxDocumentLogo logo) => snapshot with { LogoSha256 = logo.Sha256 };

    // The worst case the page slack was sized for: two-line addresses, wrapped descriptions, a replacement reference, discount and withholding.
    private static TaxDocumentSnapshot Crowded(int lines, bool addr = true, bool repl = true, bool disc = true, int wraps = 0)
    {
        const string LongAddress = "เลขที่ 1234/56 หมู่บ้านตัวอย่างการเคหะ ซอยสุขุมวิท 101/1 ถนนสุขุมวิท แขวงบางจาก เขตพระโขนง กรุงเทพมหานคร 10260";
        const string LongDescription = "บริการรายเดือน แพ็กเกจพรีเมียม พร้อมบริการติดตั้งและฝึกอบรมการใช้งานระบบสำหรับเจ้าหน้าที่ทุกแผนก ตามใบเสนอราคาเลขที่ 2026-00123";
        var snapshot = TaxDocumentTypstDataRenderTests.Invoice(lines);
        if (disc)
            snapshot = WithDiscountAndWithholding(snapshot);
        var wrapped = snapshot.Lines.Select((l, i) => i % 8 == 3 && i / 8 < wraps ? l with { Description = LongDescription } : l).ToList();
        return snapshot with
        {
            Lines = wrapped,
            Seller = addr ? snapshot.Seller with { Address = LongAddress } : snapshot.Seller,
            Buyer = addr ? snapshot.Buyer with { Address = LongAddress } : snapshot.Buyer,
            Replacement = repl ? Replaces() : null,
        };
    }

    [Theory]
    [InlineData("square.png", "9f300963f6882cc33294c0aee3040b154b692d8df15fb853a8688ea62971d545")]
    [InlineData("square.jpg", "73732b402bbb42ef25b91fbec5ea9024c476637c0ffa1282a893dc49e9dbb65c")]
    [InlineData("wide.png", "914d0532c6b66f38231b19566353f54655427617bebddc639b1a59af50f059c6")]
    [InlineData("tall.png", "d5d06fd9d243b46d56361a8757deaa0757caabfaa53e24dd1a32ac168451bd6e")]
    [InlineData("progressive.jpg", "b4f88d53bb661b44c234c6c9acefd31da07e037170f35a21c47688d50f6c20c1")]
    [InlineData("depth16.png", "9f300963f6882cc33294c0aee3040b154b692d8df15fb853a8688ea62971d545")]
    [InlineData("cmyk.jpg", "f753f5e23cc86f67a234c3e9fed745654bca85bc89b40b92a494ca80debdca65")]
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

    // Logo on every page (full head 16 mm, compact head 13 mm), at the page capacities: 32 alone, 32 + 34, and 32 + 38 + 34 with a full middle page.
    [Theory]
    [InlineData(32, 0, 1)]
    [InlineData(66, 3, 2)]
    [InlineData(104, 3, 3)]
    public async Task ForTaxV2_ShouldFitThePageBudget_WhenCrowdedWithALogo(int lines, int wraps, int pages)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var logo = ReadLogo("square.png");
        var snapshot = WithLogo(Crowded(lines, wraps: wraps), logo);

        var result = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxV2(snapshot, TaxDocumentMarker.CancelledCopy, logo)));

        Assert.Equal(pages, PageCount(result.Pdf));
    }

    [Theory]
    [InlineData(32, 0, 1)]
    [InlineData(66, 3, 2)]
    [InlineData(104, 3, 3)]
    public async Task ForTaxV2_ShouldFitThePageBudget_WhenCrowdedWithoutALogo(int lines, int wraps, int pages)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        var result = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxV2(Crowded(lines, wraps: wraps), TaxDocumentMarker.CancelledCopy)));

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

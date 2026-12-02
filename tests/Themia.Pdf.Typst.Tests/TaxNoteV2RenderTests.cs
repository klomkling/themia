using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Themia.ETax;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// taxnote/v2 is fed by <see cref="TaxDocumentTypstData.ForTaxNoteV2"/>. The data comparison always runs; the renders need
/// TYPST_PATH (see <see cref="RealTypstTests"/>). Pinned hashes freeze the module: a changed pixel is a new version.
/// </summary>
public sealed partial class TaxNoteV2RenderTests
{
    private const string Main = """
        #import "/themia/taxnote/v2/taxnote.typ": taxnote-document
        #taxnote-document(json("data.json"))
        """;

    private const string LongReason =
        "ลูกค้าขอยกเลิกบริการบางส่วนเนื่องจากพื้นที่ใช้งานจริงน้อยกว่าที่ระบุในสัญญา และได้รับความเห็นชอบจากผู้จัดการฝ่ายบัญชีแล้ว " +
        "จึงออกใบลดหนี้เพื่อปรับมูลค่าของรายการให้ถูกต้องตามที่ตกลงกันไว้";

    private const string WrapSuffix =
        " บริการเสริมพิเศษตามที่ตกลงกันในสัญญาฉบับลงวันที่หนึ่งตุลาคมสองพันห้าร้อยหกสิบเก้า ครอบคลุมทุกสาขา";

    private const string TwoLineAddress =
        "99/9 หมู่ 3 ตำบลในเมือง อำเภอเมือง จังหวัดขอนแก่น 40000 อาคารสำนักงานชั้น 12 ห้อง 1204 ถนนมิตรภาพ ตำบลในเมือง";

    private static TaxDocumentReplacement Replaces() => new()
    {
        ReplacesDocumentId = Guid.Parse("00000000-0000-0000-0000-000000000002"),
        OriginalDocumentNumber = "CN-2026-000000",
        OriginalIssueDate = new DateOnly(2026, 10, 1),
        Reason = "wrong buyer name",
    };

    // An adjustment note over `lines` lines, each with an original and a correct value; totals follow the line differences.
    private static TaxDocumentSnapshot Note(TaxDocumentKind kind, int lines, bool crowded = false)
    {
        var rows = Enumerable.Range(1, lines).Select(i => new TaxDocumentLine
        {
            Description = $"บริการรายเดือน แพ็กเกจที่ {i}",
            AmountExVatSatang = 5_000,
            OriginalAmountExVatSatang = 15_000,
            CorrectAmountExVatSatang = 10_000,
        }).ToList();
        var vat = VatMath.AddVat(5_000L * lines, 700);
        var snapshot = TaxDocumentTypstDataRenderTests.Invoice(1) with
        {
            Kind = kind,
            DocumentNumber = "NOTE-2026-000001",
            Payment = null,
            Note = Reference(TaxNoteMode.Adjustment) with
            {
                Reason = "Price correction",
                ReasonKind = kind == TaxDocumentKind.CreditNote ? TaxNoteReason.PriceReduction : null,
                OriginalValueSatang = vat.InclVatSatang * 3,
                CorrectedValueSatang = vat.InclVatSatang * 2,
            },
            Lines = rows,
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
        if (!crowded)
            return snapshot;
        // Every eighth description wraps to two lines, as in the tax/v2 worst case.
        return snapshot with
        {
            Lines = [.. snapshot.Lines.Select((l, i) => i % 8 == 3 ? l with { Description = l.Description + WrapSuffix } : l)],
            Replacement = Replaces(),
            Buyer = snapshot.Buyer with { Address = TwoLineAddress },
            Seller = snapshot.Seller with { Address = TwoLineAddress },
            Note = snapshot.Note! with { Reason = LongReason },
        };
    }

    private static TaxNoteReference Reference(TaxNoteMode mode) => new()
    {
        OriginalDocumentId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        OriginalDocumentNumber = "TAX-2026-000001",
        OriginalIssueDate = new DateOnly(2026, 10, 14),
        Mode = mode,
        Reason = "Refund",
    };

    // Full refund of a receipt where the buyer withheld tax: the cash refunded (1,040.00) is below the credit total (1,070.00).
    private static TaxDocumentSnapshot CancellationWithWithholding() => TaxDocumentTypstDataRenderTests.Invoice(1) with
    {
        Kind = TaxDocumentKind.CreditNote,
        DocumentNumber = "CN-2026-000001",
        Payment = null,
        Lines = [new TaxDocumentLine { Description = "Boost package", AmountExVatSatang = 100_000 }],
        Totals = new TaxDocumentTotals
        {
            ExVatSatang = 100_000,
            VatSatang = 7_000,
            InclVatSatang = 107_000,
            WithheldSatang = 3_000,
            NetReceivedSatang = 104_000,
            VatRateBasisPoints = 700,
        },
        Note = Reference(TaxNoteMode.FullCancellation) with { ReasonKind = TaxNoteReason.ServiceCancelled, RefundedNetSatang = 104_000 },
    };

    private static (TaxDocumentSnapshot Snapshot, TaxDocumentMarker Marker) Case(string name) => name switch
    {
        "credit-one-line" => (Note(TaxDocumentKind.CreditNote, 1), TaxDocumentMarker.Original),
        "credit-forty-lines" => (Note(TaxDocumentKind.CreditNote, 40), TaxDocumentMarker.Original),
        "debit" => (Note(TaxDocumentKind.DebitNote, 1), TaxDocumentMarker.Original),
        "cancellation" => (CancellationWithWithholding(), TaxDocumentMarker.Original),
        "legacy-reason" => (Note(TaxDocumentKind.CreditNote, 1) with { Note = Note(TaxDocumentKind.CreditNote, 1).Note! with { ReasonKind = null } }, TaxDocumentMarker.Original),
        "credit-8-crowded" => (Note(TaxDocumentKind.CreditNote, 8, crowded: true), TaxDocumentMarker.Original),
        "credit-38-crowded" => (Note(TaxDocumentKind.CreditNote, 38, crowded: true), TaxDocumentMarker.Original),
        "credit-18-crowded" => (Note(TaxDocumentKind.CreditNote, 18, crowded: true), TaxDocumentMarker.Original),
        "replacement-cancelled" => (Note(TaxDocumentKind.CreditNote, 1) with { Replacement = Replaces() }, TaxDocumentMarker.CancelledCopy),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };



    [Theory]
    [InlineData("taxnote-v2-credit-one-line.json", "credit-one-line")]
    [InlineData("taxnote-v2-credit-forty-lines.json", "credit-forty-lines")]
    [InlineData("taxnote-v2-debit.json", "debit")]
    [InlineData("taxnote-v2-cancellation.json", "cancellation")]
    [InlineData("taxnote-v2-legacy-reason.json", "legacy-reason")]
    [InlineData("taxnote-v2-credit-8-crowded.json", "credit-8-crowded")]
    [InlineData("taxnote-v2-credit-18-crowded.json", "credit-18-crowded")]
    [InlineData("taxnote-v2-credit-38-crowded.json", "credit-38-crowded")]
    public async Task ForTaxNoteV2_ShouldMatchTheFixtureBytes_WhenBuiltFromTheSameSnapshot(string fixture, string name)
    {
        var (snapshot, marker) = Case(name);

        Assert.Equal(await TaxDocumentTypstDataRenderTests.ReadFixture(fixture), TaxDocumentTypstData.ForTaxNoteV2(snapshot, marker).DataJson);
    }

    [Theory]
    [InlineData("credit-one-line", 1, "01c0e866ef33e3b20fb980a34cbc893f60f98d5c09aa9d43fc2b27634790644f")]
    [InlineData("credit-forty-lines", 4, "18f7dc4f41cffa917830c5b8325811909fd04a035777bb8c3ea2a7c675d75165")]
    [InlineData("debit", 1, "f7189c77b8060ca34e62df562ca4b4b2c8ef68ca17694a946dd0d7fbfdab732a")]
    [InlineData("cancellation", 1, "b4fba4dea8a3c0ec87367b1a2b0daab5b86a93400fb77e5c1636deca4b3c86c5")]
    [InlineData("legacy-reason", 1, "0b5854ea6c0046b024df53ffecec23d7f943f3d129b3bc9a39bf081b0d5c8524")]
    [InlineData("replacement-cancelled", 1, "a8d0274c1a41821a22974728432fe6ad6a9be3d2bd7252b1ef5bcd952d5ecfdd")]
    public async Task ForTaxNoteV2_ShouldRenderThePinnedPdf_WhenRenderedTwice(string name, int pages, string expectedSha256)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var (snapshot, marker) = Case(name);
        var document = ToDocument(TaxDocumentTypstData.ForTaxNoteV2(snapshot, marker));

        var first = await renderer.RenderAsync(document);
        var second = await renderer.RenderAsync(document);

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(pages, PageCount(first.Pdf));
        var sha = Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant();
        Assert.Equal(expectedSha256, sha);
    }

    // The note page budget (single 8, then 8 + 10, and 8 + 20 + 10) is the spaced note budget; the crowded cases carry the original
    // reference, a replacement line, two-line addresses and a long reason, and the physical pages must equal pages[0].count.
    [Theory]
    [InlineData("credit-8-crowded", 1)]
    [InlineData("credit-18-crowded", 2)]
    [InlineData("credit-38-crowded", 3)]
    public async Task ForTaxNoteV2_ShouldFitThePageBudget_WhenRowsAreAtTheLimit(string name, int pages)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var (snapshot, marker) = Case(name);
        var data = TaxDocumentTypstData.ForTaxNoteV2(snapshot, marker);

        var result = await renderer.RenderAsync(ToDocument(data));

        Assert.Equal(pages, System.Text.Json.JsonDocument.Parse(data.DataJson).RootElement.GetProperty("pages")[0].GetProperty("count").GetInt32());
        Assert.Equal(pages, PageCount(result.Pdf));
    }

    // The logo (16 mm on the full head, 13 mm on the compact one) sits on every page; the budget still holds at the page capacities.
    [Theory]
    [InlineData(8, 1)]
    [InlineData(18, 2)]
    [InlineData(38, 3)]
    public async Task ForTaxNoteV2_ShouldFitThePageBudget_WhenCrowdedWithALogo(int lines, int pages)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var logo = new TaxDocumentLogo(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Logos", "square.png")));
        var snapshot = Note(TaxDocumentKind.CreditNote, lines, crowded: true) with { LogoSha256 = logo.Sha256 };

        var result = await renderer.RenderAsync(ToDocument(TaxDocumentTypstData.ForTaxNoteV2(snapshot, TaxDocumentMarker.CancelledCopy, logo)));

        Assert.Equal(pages, PageCount(result.Pdf));
    }

    private static TypstDocument ToDocument(TaxDocumentTypstData data) => new(Main, data.DataJson, data.CreationTimestampUtc, data.Files);

    private static int PageCount(byte[] pdf) => PagesCountRegex().Matches(System.Text.Encoding.Latin1.GetString(pdf)).Max(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

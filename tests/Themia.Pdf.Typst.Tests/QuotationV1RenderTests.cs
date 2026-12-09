using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// quotation/v1 takes final display strings; amounts are never computed or rounded by the module.
/// The renders need TYPST_PATH (see <see cref="RealTypstTests"/>). Pinned hashes freeze the module:
/// a changed pixel is a new version (quotation/v2).
/// </summary>
public sealed partial class QuotationV1RenderTests
{
    private static readonly DateTimeOffset Issued = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private const string Main = """
        #import "/themia/quotation/v1/quotation.typ": quotation-document
        #quotation-document(json("data.json"))
        """;

    private const string LongThai =
        "งานติดตั้งระบบปรับอากาศแบบแยกส่วนพร้อมเดินท่อน้ำยาและท่อน้ำทิ้งความยาวไม่เกินสามเมตรรวมค่าแรงและอุปกรณ์ติดตั้งมาตรฐานทั้งหมดตามข้อกำหนดของผู้ผลิต";

    private const string VerifyUrl =
        "https://example.test/api/v1/documents/0192f3a4-5b6c-7d8e-9f01-23456789abcd/verify?token=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private const string MarkupText = "*bold* #let x = 1 $a$ _x_ `raw` <label> @ref";

    private static object Column(string label, string align = "left", double? width = null) => new { label, align, width };

    private static object[] LineColumns() =>
    [
        Column("Description", width: 3), Column("Kind"), Column("Qty", "right"), Column("Unit", "right"), Column("Amount", "right"),
    ];

    private static string[][] Lines(int count, string description) =>
        Enumerable.Range(0, count).Select(i => new[] { $"{description} {i}", "Service", "1.00", "1,000.00", "1,000.00" }).ToArray();

    private static object Summary(string label, string value, bool emphasis = false) => new { label, value, emphasis };

    private static string Serialize(object document) =>
        JsonSerializer.Serialize(document, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private static object Document(
        object[] meta, object[] parties, object[] columns, string[][] rows, object[] summary, object[] blocks, string[] footnotes,
        string? banner = null) =>
        new { title = "ใบเสนอราคา / QT-2026-0001", banner, meta, parties, columns, rows, summary, blocks, footnotes };

    private static object Party(string heading, params string[] lines) => new { heading, lines };

    private static string Case(string name) => name switch
    {
        "typical" => Serialize(Document(
            [new { label = "Issued", value = "01/12/2026" }, new { label = "Valid until", value = "31/12/2026" }],
            [Party("ผู้รับจ้าง (Contractor)", "บริษัท ทดสอบ จำกัด", "Tax ID: 0105500000001", "123 ถนนสุขุมวิท กรุงเทพฯ"), Party("ผู้ว่าจ้าง (Customer)", "สมชาย ใจดี", "Site: 99/9 หมู่บ้านทดสอบ")],
            LineColumns(),
            Lines(4, "Install"),
            [Summary("Contract value", "4,000.00"), Summary("Survey fee rebate", "-500.00"), Summary("Balance due", "3,500.00", emphasis: true), Summary("Deposit 30%", "1,050.00")],
            [new { heading = "Scope of work", text = "Line one\nLine two\n\nLine four" }],
            ["Warranty: 365 days from completion", $"Verify: {VerifyUrl}"])),
        "minimal" => Serialize(Document([], [], LineColumns(), Lines(1, "Item"), [], [], [])),
        "header-only" => Serialize(Document([], [], LineColumns(), [], [], [], [])),
        "long-thai-wrap" => Serialize(Document(
            [new { label = "Issued", value = "01/12/2026" }],
            [Party("ผู้รับจ้าง", LongThai), Party("ผู้ว่าจ้าง", "สมชาย ใจดี")],
            LineColumns(),
            [[LongThai, "Service", "1.00", "1,000.00", "1,000.00"]],
            [Summary("Balance due", "1,000.00")],
            [new { heading = "Scope", text = LongThai + "\n" + LongThai }],
            [LongThai])),
        "many-rows" => Serialize(Document([], [], LineColumns(), Lines(60, "Item"), [Summary("Balance due", "60,000.00")], [], ["Warranty"])),
        "banner" => Serialize(Document([], [], LineColumns(), Lines(1, "Item"), [Summary("Balance due", "1,000.00", emphasis: true)], [], [], banner: "VOID: superseded by QT-2026-0002")),
        "narrow-thai" => Serialize(Document(
            [],
            [Party("ผู้รับจ้าง", LongThai, LongThai)],
            [Column("รายการ", width: 0.5), Column("Qty", "right"), Column("Amount", "right")],
            [[LongThai, "1.00", "1,000.00"]],
            [Summary("Balance due", "1,000.00", emphasis: true)],
            [],
            [])),
        "center-column" => Serialize(Document(
            [],
            [],
            [Column("Item", width: 2), Column("Status", "center"), Column("Amount", "right")],
            [["Survey", "Done", "1,000.00"], ["Installation of the full system", "In progress", "20,000.00"]],
            [Summary("Balance due", "21,000.00")],
            [],
            [])),
        "short-row" => Serialize(Document([], [], LineColumns(), [["Item", "Service", "1.00", "1,000.00"]], [], [], [])),
        "one-column-summary" => Serialize(Document([], [], [Column("Amount", "right")], [["10.00"]], [Summary("Total", "10.00")], [], [])),
        "markup" => Serialize(Document(
            [new { label = MarkupText, value = MarkupText }],
            [Party(MarkupText, MarkupText)],
            LineColumns(),
            [[MarkupText, MarkupText, "1.00", "1.00", "1.00"]],
            [Summary(MarkupText, "1.00")],
            [new { heading = MarkupText, text = MarkupText }],
            [MarkupText])),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("typical", 1, "5ad1bc82c883ee50a211b7a034119697e9a1e87de79f3080df5140aab64bc9bc")]
    [InlineData("minimal", 1, "951e216fb297013c73b94a7cdcbca66a6cf00b4bc563d54776b516c2767d25dc")]
    [InlineData("header-only", 1, "f64d12754831384c1e15cd47c8c3ada889daac78a73f24235de4ce290adbe9ba")]
    [InlineData("long-thai-wrap", 1, "7ce858a91a18ec39b7148dfea1b78288a35e49ffcf09b4be38464be3b18201a6")]
    [InlineData("many-rows", 2, "d5b9e8afe42bcd4be71873de435e12334cc64bda6ea2cf517321bb25605d6373")]
    [InlineData("banner", 1, "4973b7c6156c89818ee6f9a74b8620bb95a574c24efc00c3cac016b362839d74")]
    [InlineData("narrow-thai", 1, "08446a4275646736b5d461650d745315ccc61165f627b20199f48692e2d0fa76")]
    [InlineData("center-column", 1, "183df75dbffe0112f82f8b99bf182abd2e463601e64c287937fc33d2f54ebdaa")]
    [InlineData("markup", 1, "9072ea21ca261dba44d6285c33e930d817335ca124f9db521731b06bf17a0357")]
    public async Task Quotation_ShouldRenderThePinnedPdf_WhenRenderedTwice(string name, int pages, string expectedSha256)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var document = new TypstDocument(Main, Case(name), Issued);

        var first = await renderer.RenderAsync(document);
        var second = await renderer.RenderAsync(document);

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(pages, PageCount(first.Pdf));
        Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant());
    }

    [Theory]
    [InlineData("short-row")]
    [InlineData("one-column-summary")]
    public async Task Quotation_ShouldFailTheRender_WhenTheShapeIsWrong(string name)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(new TypstDocument(Main, Case(name), Issued)));
    }

    private static int PageCount(byte[] pdf) => PagesCountRegex().Matches(Encoding.Latin1.GetString(pdf)).Max(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// contract/v1 takes final display strings and holds no legal text of its own.
/// The renders need TYPST_PATH (see <see cref="RealTypstTests"/>). Pinned hashes freeze the module:
/// a changed pixel is a new version (contract/v2).
/// </summary>
[Trait("Category", "Integration")]
public sealed partial class ContractV1RenderTests
{
    private static readonly DateTimeOffset Issued = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private const string Main = """
        #import "/themia/contract/v1/contract.typ": contract-document
        #contract-document(json("data.json"))
        """;

    private const string Clause = "ผู้เช่าต้องดูแลรักษาห้องชุดให้อยู่ในสภาพสะอาดและสภาพที่ดีเหมือน ณ วันที่เริ่มสัญญา";
    private const string MarkupText = "*bold* #let x = 1 $a$ _x_ `raw` <label> @ref";

    private static object[] Run(string text, bool fill = false) => [new { text, fill }];

    private static object Section(string heading, int items) => new
    {
        heading,
        paragraphs = new[] { new object[] { new { text = "ค่าเช่ารายเดือน ", fill = false }, new { text = "15,000.00", fill = true }, new { text = " บาท", fill = false } } },
        items = Enumerable.Range(0, items).Select(_ => Run(Clause)).ToArray(),
    };

    private static object Signature(string role, string name) => new { role, name };

    private static object Annex(int rows, bool shortRow = false) => new
    {
        heading = "รายการเฟอร์นิเจอร์และอุปกรณ์",
        note = "ห้องชุดเลขที่ 12A",
        columns = new[] { new { label = "#", align = "center", width = 1 }, new { label = "รายการ", align = "left", width = 5 }, new { label = "จำนวน", align = "right", width = 2 } },
        rows = Enumerable.Range(1, rows).Select(i => shortRow ? new[] { $"{i}" } : new[] { $"{i}", "เตียงนอน", "1" }).ToArray(),
        empty = "ไม่มีรายการ",
    };

    private static string Document(object[] sections, object? annex, string value = "นายสมชาย ใจดี", string? banner = null) =>
        JsonSerializer.Serialize(
            new
            {
                title = "สัญญาเช่าห้องชุด",
                banner,
                meta = new[] { new { label = "เลขที่เอกสาร", value = "EA-000042" } },
                preamble = new[] { Run("ผู้ให้เช่า "), Run(value, fill: true), Run("", fill: true) },
                sections,
                signatures = new[] { Signature("ผู้ให้เช่า", value), Signature("ผู้เช่า", "สมหญิง รักดี"), Signature("พยาน", "") },
                annex,
            },
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private static string Case(string name) => name switch
    {
        "short" => Document([Section("1. ค่าเช่า", 2)], annex: null),
        "long" => Document([.. Enumerable.Range(1, 8).Select(i => Section($"{i}. ข้อปฏิบัติของผู้เช่า", 6))], Annex(40)),
        "empty-annex" => Document([Section("1. ค่าเช่า", 1)], Annex(0), banner: "DRAFT"),
        "unbroken-value" => Document([Section("1. ค่าเช่า", 1)], annex: null, value: new string('9', 120)),
        "markup" => Document([Section(MarkupText, 1)], annex: null, value: MarkupText, banner: MarkupText),
        "short-row" => Document([], Annex(1, shortRow: true)),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("short", 1, "4ce3a05d5aa843a1d2aac7fbbc999f1d07c85d47790316f26749266062cdee35")]
    [InlineData("long", 3, "31ccab64aa3655909f63f753a8d2f756b9f4b9a762d3910350b1dc1922012e58")]
    [InlineData("empty-annex", 1, "aa981c95d4b29b8d283cb832bfcead5344f1ffcc8837242d1a9e555c7f0c7aab")]
    [InlineData("unbroken-value", 1, "4a8af18bb8b854c7e8f56ef56d739f80f8086c75e14e8169557576b4b9502852")]
    [InlineData("markup", 1, "3367b3ddd788badcaec0aae9f0fe5473aa34a6ae2671fa78e3da888bfbfb29f5")]
    public async Task Contract_ShouldRenderThePinnedPdf_WhenRenderedTwice(string name, int pages, string expectedSha256)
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

    [Fact]
    public async Task Contract_ShouldFailTheRender_WhenAnAnnexRowIsShort()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(new TypstDocument(Main, Case("short-row"), Issued)));
    }

    // Signers preview the contract alone; the sealed PDF appends pages. Pixels are compared because the PDF bytes
    // of the two documents differ by construction.
    [Theory]
    [InlineData("short")]
    [InlineData("long")]
    public async Task Contract_ShouldKeepItsPagesIdentical_WhenContentIsAppended(string name)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;

        var alone = await RenderPagesAsync(typst, Main, Case(name));
        var appended = await RenderPagesAsync(typst, Main + "\nAppendix\n#pagebreak()\nMore", Case(name));

        Assert.Equal(alone.Count + 2, appended.Count);
        Assert.Equal(alone, appended.Take(alone.Count));
    }

    // v1 is immutable and the text layer is what a reader copies or searches: wrapping must not add characters.
    [Theory]
    [InlineData(60)]
    [InlineData(200)]
    public async Task Contract_ShouldKeepAnUnbrokenTokenExactInTheTextLayer(int length)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var token = ("https://example.com/" + string.Concat(Enumerable.Range(0, length).Select(i => i % 10)))[..length];

        var result = await renderer.RenderAsync(new TypstDocument(Main, Document([], annex: null, value: token), Issued));

        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf);
        // Letters are the glyphs of the text layer in content order; a line wrap adds none.
        var text = string.Concat(pdf.GetPages().SelectMany(p => p.Letters).Select(l => l.Value));
        Assert.Contains(token, text, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", text, StringComparison.Ordinal);
    }

    private static async Task<List<string>> RenderPagesAsync(string typst, string main, string data)
    {
        var root = Directory.CreateTempSubdirectory("themia-contract-").FullName;
        try
        {
            var assets = TypstModules.All.Select(m => ($"themia/{m.Path}", m.Bytes))
                .Concat(TypstFonts.All.Select(f => ($"fonts/{f.Name}", f.Bytes)))
                .Append(("main.typ", Encoding.UTF8.GetBytes(main)))
                .Append(("data.json", Encoding.UTF8.GetBytes(data)));
            foreach (var (path, bytes) in assets)
            {
                var file = Path.Combine(root, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllBytesAsync(file, bytes);
            }

            var start = new ProcessStartInfo(typst) { WorkingDirectory = root };
            foreach (var argument in new[] { "compile", "main.typ", "page-{0p}.png", "--root", ".", "--font-path", "fonts", "--ignore-system-fonts", "--ppi", "72" })
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync();
            Assert.Equal(0, process.ExitCode);

            return [.. Directory.GetFiles(root, "page-*.png").Order(StringComparer.Ordinal)
                .Select(p => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))))];
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static int PageCount(byte[] pdf) => PagesCountRegex().Matches(Encoding.Latin1.GetString(pdf)).Max(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

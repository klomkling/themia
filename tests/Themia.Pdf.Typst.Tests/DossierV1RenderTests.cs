using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// dossier/v1 takes final display strings and photos supplied as files.
/// The renders need TYPST_PATH (see <see cref="RealTypstTests"/>). Pinned hashes freeze the module:
/// a changed pixel is a new version (dossier/v2).
/// </summary>
[Trait("Category", "Integration")]
public sealed partial class DossierV1RenderTests
{
    private static readonly DateTimeOffset Issued = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private const string Main = """
        #import "/themia/dossier/v1/dossier.typ": dossier-document
        #dossier-document(json("data.json"))
        """;

    private const string MarkupText = "*bold* #let x = 1 $a$ _x_ `raw` <label> @ref";

    // A 4x1 pixel PNG: wider than a photo cell, so it is limited by width.
    private static readonly byte[] Photo = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAQAAAABCAIAAAB2XpiaAAAADUlEQVR4nGOQk1sARwAUXQNxnXGSowAAAABJRU5ErkJggg==");

    // A 1x4 pixel PNG: taller than a photo cell allows, so it is limited by height.
    private static readonly byte[] Portrait = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAAECAIAAADAusJtAAAADklEQVR42mOQk1vAgIQBGYgDcR0I6+AAAAAASUVORK5CYII=");

    private static readonly string Digest = string.Concat(Enumerable.Repeat("a3f5", 16));

    private static object Column(string label, string align = "left", double? width = null) => new { label, align, width };

    private static object Section(string? heading, params object[] content) => new { heading, content };

    private static object Fields(params (string Label, string Value)[] items) =>
        new { type = "fields", items = items.Select(i => new { label = i.Label, value = i.Value }).ToArray() };

    private static object Table(object[] columns, params string[][] rows) => new { type = "table", columns, rows };

    private static object Text(string text) => new { type = "text", text };

    private static object Photos(params object[] photos) => new { type = "photos", photos };

    private static object Shot(string? image, string placeholder = "ไม่ได้พิมพ์ภาพ") =>
        new { image, placeholder, lines = new[] { "BEFORE / Contractor / 2026-11-30 08:00:00 UTC", $"SHA-256 {Digest}" } };

    private static string Document(object[] sections, string title = "รายงานหลักฐาน / J-0001", string? banner = "ฉบับเต็ม", string[]? footer = null) =>
        JsonSerializer.Serialize(
            new { title, subtitle = "สร้างเมื่อ 2026-12-01 00:00:00 UTC", banner, sections, footer = footer ?? [$"Manifest SHA-256: {Digest}"] },
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private static object[] FullSections(int events) =>
    [
        Section("ใบงาน", Fields(("สถานะ", "Completed"), ("ขอเมื่อ", "2026-11-01"), ("บริการ", "ล้างแอร์")), Text("รายละเอียด: แอร์ไม่เย็น\nชั้น 2")),
        Section("บันทึกเหตุการณ์", Table(
            [Column("เวลา", width: 2), Column("บันทึก", width: 3), Column("จำนวน", "right"), Column("SHA-256", width: 2)],
            [.. Enumerable.Range(1, events).Select(i => new[] { $"2026-11-{(i % 28) + 1:00} 08:00:00", $"เหตุการณ์ {i}\nหมายเหตุภายใน", "1,070.00", Digest })])),
        Section("ภาพถ่าย", Photos(Shot("photo.png"), Shot(null), Shot("photo.png"))),
    ];

    private static string Case(string name) => name switch
    {
        "full" => Document(FullSections(events: 3)),
        "long" => Document(FullSections(events: 60)),
        "empty" => Document([], banner: null, footer: []),
        "markup" => Document(
            [Section(MarkupText, Fields((MarkupText, MarkupText)), Table([Column(MarkupText)], [MarkupText]), Text(MarkupText), Photos(new { image = (string?)null, placeholder = MarkupText, lines = new[] { MarkupText } }))],
            MarkupText, MarkupText, [MarkupText]),
        "portrait" => Document([Section(null, Photos(Shot("portrait.png"), Shot("photo.png")))]),
        "missing-image" => Document([Section(null, Photos(Shot("absent.png")))]),
        "short-row" => Document([Section(null, Table([Column("a"), Column("b")], ["only one"]))]),
        "unknown-type" => Document([Section(null, new { type = "chart" })]),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static TypstDocument Typst(string name) =>
        new(Main, Case(name), Issued, new Dictionary<string, byte[]> { ["photo.png"] = Photo, ["portrait.png"] = Portrait });

    [Theory]
    [InlineData("full", 1, "dd19cd013543ece377919d81636f0b6ecee2f8fe507f8de5a1ca74ff4858cc33")]
    [InlineData("long", 5, "38c22d5db7960f4ae343f376d05c4c81770b752a8a0db7f36f5818fdf872a508")]
    [InlineData("empty", 1, "cc44b5165553b0a2044326876802c104b2f1d8564fd624e4e2c2041e079b445f")]
    [InlineData("markup", 1, "aeaaead9c32a3589b0ec85743ad7e62923a284db4065ac3c4c7b8b23de5215bd")]
    [InlineData("portrait", 1, "ed87f9f400a7d6c42b26357e0ff34452c6b5030cd3e14379085c95aeedc798fb")]
    public async Task Dossier_ShouldRenderThePinnedPdf_WhenRenderedTwice(string name, int pages, string expectedSha256)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        var first = await renderer.RenderAsync(Typst(name));
        var second = await renderer.RenderAsync(Typst(name));

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal((pages, expectedSha256), (PageCount(first.Pdf), Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant()));
    }

    [Theory]
    [InlineData("missing-image")]
    [InlineData("short-row")]
    [InlineData("unknown-type")]
    public async Task Dossier_ShouldFailTheRender_WhenTheDataBreaksTheContract(string name)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Typst(name)));
    }

    // v1 is immutable and the text layer is what a reader copies or searches: wrapping must not add characters.
    [Fact]
    public async Task Dossier_ShouldKeepADigestExactInTheTextLayer_WhenItWrapsInANarrowColumn()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var data = Document([Section(null, Table([Column("a", width: 6), Column("SHA-256")], ["x", Digest]))], banner: null, footer: []);

        var result = await renderer.RenderAsync(new TypstDocument(Main, data, Issued));

        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf);
        var letters = string.Concat(pdf.GetPages().SelectMany(p => p.Letters).Select(l => l.Value));
        Assert.Contains(Digest, letters, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", letters, StringComparison.Ordinal);
        Assert.All(pdf.GetPages().SelectMany(p => p.Letters), l => Assert.True(l.BoundingBox.Right <= pdf.GetPage(1).Width));
    }

    private static int PageCount(byte[] pdf) => PagesCountRegex().Matches(Encoding.Latin1.GetString(pdf)).Max(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// report/v1 takes final display strings. The renders need TYPST_PATH (see <see cref="RealTypstTests"/>).
/// Pinned hashes freeze the module: a changed pixel is a new version (report/v2).
/// </summary>
public sealed partial class ReportV1RenderTests
{
    private static readonly DateTimeOffset Issued = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private const string Main = """
        #import "/themia/report/v1/report.typ": report-document
        #report-document(json("data.json"))
        """;

    private static object Column(string label, string align = "left", double? width = null) => new { label, align, width };

    private static object Section(string? heading, int rows, bool total, string[]? notes = null) => new
    {
        heading,
        columns = new[] { Column("Deal"), Column("Role"), Column("Share %", "right"), Column("Base", "right", 1.4), Column("Amount", "right", 1.4) },
        rows = Enumerable.Range(0, rows).Select(i => new[] { $"#{i}", "Agent", "50.00", "100,000.00", "50,000.00" }),
        total = total ? new { label = "Total", value = "50,000.00" } : null,
        notes = notes ?? [],
    };

    private static string Json(string? subtitle, string? banner, params object[] sections) => JsonSerializer.Serialize(new
    {
        title = "Commission Payout Report #12",
        subtitle,
        issuer = "บริษัท ทดสอบ จำกัด",
        banner,
        meta = new[] { new { label = "Period", value = "2026-11-01 – 2026-11-30" } },
        sections,
    }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    // No issuer, no meta, a centred column, and a one-column table with a total (colspan would be 0).
    private static string EdgeBranches() => JsonSerializer.Serialize(new
    {
        title = "Edge branches",
        subtitle = (string?)null,
        issuer = (string?)null,
        banner = (string?)null,
        meta = Array.Empty<object>(),
        sections = new object[]
        {
            new
            {
                heading = (string?)null,
                columns = new[] { Column("Code", "center"), Column("Name") },
                rows = new[] { new[] { "A1", "Alpha" }, new[] { "B22", "Bravo" } },
                total = (object?)null,
                notes = Array.Empty<string>(),
            },
            new
            {
                heading = "One column",
                columns = new[] { Column("Amount", "right") },
                rows = new[] { new[] { "10.00" }, new[] { "20.00" } },
                total = new { label = "Total", value = "30.00" },
                notes = Array.Empty<string>(),
            },
        },
    }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    // Free text that Typst markup would act on if it were parsed: the module must print it literally.
    private const string MarkupNote = "Reference: *bold* #let x = 1 $a$ _x_ | Transfer date: 2026-12-01";

    private static string Case(string name) => name switch
    {
        "one-section" => Json(null, null, Section("สมชาย ใจดี", 3, total: true, [MarkupNote])),
        "void-supplement" => Json("Supplement to report #3", "VOID — ลูกค้ายกเลิก", Section("สมชาย ใจดี", 3, total: true), Section("Somying Rakdee", 2, total: true)),
        "sixty-rows" => Json(null, null, Section("สมชาย ใจดี", 60, total: true)),
        // 37 rows leave the first heading's table filling the page, so the second heading lands at the page bottom.
        "heading-at-page-bottom" => Json(null, null, Section("First", 37, total: false), Section("Second section heading", 3, total: true)),
        "edge-branches" => EdgeBranches(),
        "header-only" => Json(null, null, Section(null, 0, total: false)),
        "no-sections" => Json(null, null),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("one-section", 1, "324a357deaedc659c0b0d84a61888852e1e986bb7e8b9a1de510a444fd7efe76")]
    [InlineData("void-supplement", 1, "5915213898d0bfa7980f55525f1b2049da9c34ad673c9714aac1adb827909131")]
    [InlineData("sixty-rows", 2, "f2f24e9ebcc73c4cdac1634b1629d2353abc1f252403c5ce9629c6d3e54cd96d")]
    [InlineData("heading-at-page-bottom", 2, "a79728befae5da7d99a250c3d3fd1684075c42921e83c99a95eb257d48c311d9")]
    [InlineData("edge-branches", 1, "c54d4e69d0858298d256b07c3f78905db3c4da4d2778b612a9b122d4ccd97e6e")]
    [InlineData("header-only", 1, "1c9ac393cea417b1b67cf0e4d7b38d50218b001dae3329caf80c5a2c1a19c1c6")]
    [InlineData("no-sections", 1, "e6d92376b1c233ffa6b305a2863bd41d1a4a82785bf893162af2ad3b3697dc14")]
    public async Task Report_ShouldRenderThePinnedPdf_WhenRenderedTwice(string name, int pages, string expectedSha256)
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
    public async Task Report_ShouldRender_WhenTextHoldsTypstMarkup()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        var result = await renderer.RenderAsync(new TypstDocument(Main, Case("one-section"), Issued));

        Assert.NotEmpty(result.Pdf);
    }

    [Fact]
    public async Task Report_ShouldFailTheRender_WhenARowHasTooFewCells()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var shortRow = Json(null, null, new
        {
            heading = (string?)null,
            columns = new[] { Column("Deal"), Column("Amount", "right") },
            rows = new[] { new[] { "#1" } },
            total = (object?)null,
            notes = Array.Empty<string>(),
        });

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(new TypstDocument(Main, shortRow, Issued)));
    }

    private static int PageCount(byte[] pdf) => PagesCountRegex().Matches(Encoding.Latin1.GetString(pdf)).Max(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

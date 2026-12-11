using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// audit-appendix/v1 takes final display strings and signature images supplied as files.
/// The renders need TYPST_PATH (see <see cref="RealTypstTests"/>). Pinned hashes freeze the module:
/// a changed pixel is a new version (audit-appendix/v2).
/// </summary>
[Trait("Category", "Integration")]
public sealed partial class AuditAppendixV1RenderTests
{
    private static readonly DateTimeOffset Issued = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private const string Alone = """
        #import "/themia/audit-appendix/v1/audit-appendix.typ": audit-appendix
        #audit-appendix(json("data.json"))
        """;

    private const string AfterText = """
        #import "/themia/audit-appendix/v1/audit-appendix.typ": audit-appendix
        The signed document.
        #audit-appendix(json("data.json"))
        """;

    private const string MarkupText = "*bold* #let x = 1 $a$ _x_ `raw` <label> @ref";

    private const string UserAgent =
        "Mozilla/5.0(Macintosh;IntelMacOSX10_15_7)AppleWebKit/537.36(KHTML,likeGecko)Chrome/142.0.0.0Safari/537.36";

    // A 4x1 pixel PNG: wider than the 70x25 mm box, so it is limited by width.
    private static readonly byte[] Signature = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAQAAAABCAIAAAB2XpiaAAAADUlEQVR4nGOQk1sARwAUXQNxnXGSowAAAABJRU5ErkJggg==");

    private static object Signer(string title, string? image) => new
    {
        title,
        image,
        lines = new[] { "ชื่อ: นายสมชาย ใจดี", "วันที่ลงนาม: 1 ธันวาคม 2569", $"User agent: {UserAgent}" },
        documents = new[] { new { label = "สัญญาเช่า (SHA-256)", digest = string.Concat(Enumerable.Repeat("a3f5", 40)) } },
    };

    private static string Document(object[] signers, string heading = "หลักฐานการลงนาม", string footnote = "สร้างโดยระบบ") =>
        JsonSerializer.Serialize(new { heading, signers, footnote }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private static string Case(string name) => name switch
    {
        "image" => Document([Signer("ผู้ให้เช่า", "signature.png")]),
        "no-image" => Document([Signer("ผู้ให้เช่า", null)], footnote: ""),
        "many-signers" => Document([.. Enumerable.Range(1, 9).Select(i => Signer($"พยาน {i}", null))]),
        "empty" => Document([]),
        "markup" => Document([new { title = MarkupText, image = (string?)null, lines = new[] { MarkupText }, documents = new[] { new { label = MarkupText, digest = MarkupText } } }], MarkupText, MarkupText),
        "missing-image" => Document([Signer("ผู้ให้เช่า", "absent.png")]),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static TypstDocument Typst(string main, string name) =>
        new(main, Case(name), Issued, new Dictionary<string, byte[]> { ["signature.png"] = Signature });

    [Theory]
    [InlineData("image", 1, "946daa3c79fd515546a0c90926194290f5a8f102f5c4b1197f982a03f27cf3db")]
    [InlineData("no-image", 1, "7c06b62dcc140f5974d24be2aaf678972da1eaba6634e221eb7bcb4c5f02c0db")]
    [InlineData("many-signers", 2, "549830fed3abbbd2abed2a8a764de476a2ad437a838fbb03f08dcd2a8a2d0a7a")]
    [InlineData("empty", 1, "04fd8a7ae9d988acb4f2604fa67873ff6535ec4c81b336b32abc684919caa01a")]
    [InlineData("markup", 1, "e6b4e97c298bc57f4c86dd4cf56b2810a44beb716e3de068400ea090a4521a02")]
    public async Task Appendix_ShouldRenderThePinnedPdf_WhenRenderedTwice(string name, int pages, string expectedSha256)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        var first = await renderer.RenderAsync(Typst(Alone, name));
        var second = await renderer.RenderAsync(Typst(Alone, name));

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(pages, PageCount(first.Pdf));
        Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant());
    }

    [Fact]
    public async Task Appendix_ShouldStartOnANewPage_WithoutABlankOne_WhenContentPrecedesIt()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        var result = await renderer.RenderAsync(Typst(AfterText, "no-image"));

        Assert.Equal(2, PageCount(result.Pdf));
    }

    [Fact]
    public async Task Appendix_ShouldFailTheRender_WhenANamedImageIsNotSupplied()
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Typst(Alone, "missing-image")));
    }

    // v1 is immutable and the text layer is what a reader copies or searches: wrapping must not add characters.
    [Theory]
    [InlineData(60)]
    [InlineData(200)]
    public async Task Appendix_ShouldKeepAnUnbrokenDigestExactInTheTextLayer(int length)
    {
        if (!RealTypstTests.TryGetTypst(out var typst))
            return;
        using var renderer = TaxDocumentTypstDataRenderTests.CreateRenderer(typst);
        var digest = string.Concat(Enumerable.Range(0, length).Select(i => i % 10));
        var data = Document([new { title = "ผู้ให้เช่า", image = (string?)null, lines = Array.Empty<string>(), documents = new[] { new { label = "SHA-256", digest } } }]);

        var result = await renderer.RenderAsync(new TypstDocument(Alone, data, Issued));

        using var pdf = UglyToad.PdfPig.PdfDocument.Open(result.Pdf);
        // Letters are the glyphs of the text layer in content order; a line wrap adds none.
        var text = string.Concat(pdf.GetPages().SelectMany(p => p.Letters).Select(l => l.Value));
        Assert.Contains(digest, text, StringComparison.Ordinal);
        Assert.DoesNotContain("\u200B", text, StringComparison.Ordinal);
    }

    private static int PageCount(byte[] pdf) => PagesCountRegex().Matches(Encoding.Latin1.GetString(pdf)).Max(m => int.Parse(m.Groups[1].Value));

    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PagesCountRegex();
}

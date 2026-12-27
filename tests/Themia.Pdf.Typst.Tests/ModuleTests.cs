using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Themia.Pdf.Typst.Tests;

public sealed partial class ModuleTests
{
    private static readonly DateTimeOffset Issued = new(2026, 10, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RenderAsync_ShouldWriteEveryModuleIntoThePerRenderThemiaDirectory()
    {
        using var fake = FakeTypst.Writing(
            """
            (cd "$(dirname "$2")/themia" && find . -type f | sed 's/^\.\//mod=/' >> "$log")
            printf '%s' '%PDF-1.7' > "$out"
            """);
        using var renderer = FakeTypst.Renderer(fake.Options());

        await renderer.RenderAsync(new TypstDocument("#let x = 1", "{}", Issued));

        Assert.Equal(["audit-appendix/v1/audit-appendix.typ", "contract/v1/contract.typ", "dossier/v1/dossier.typ", "quotation/v1/quotation.typ", "report/v1/report.typ", "tax/v1/tax.typ", "tax/v2/tax.typ", "taxabb/v1/taxabb.typ", "taxnote/v2/taxnote.typ", "th/v1/th.typ", "wht/v1/wht.typ"], fake.Lines("mod=").Order());
    }

    [Fact]
    public void Manifest_ShouldListEveryEmbeddedModuleAndFontWithItsCurrentHash()
    {
        var actual = TypstModules.All.Select(m => ($"modules/{m.Path}", m.Bytes))
            .Concat(TypstFonts.All.Select(f => ($"fonts/{f.Name}", f.Bytes)))
            .ToDictionary(x => x.Item1, x => Convert.ToHexString(SHA256.HashData(x.Item2)).ToLowerInvariant());

        var manifest = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "typst-assets.manifest"))
            .Where(l => l.Length > 0)
            .Select(l => l.Split("  ", 2))
            .ToDictionary(p => p[1], p => p[0]);

        Assert.Equal(actual.OrderBy(k => k.Key), manifest.OrderBy(k => k.Key));
    }

    [Fact]
    public void Modules_ShouldNotDoArithmeticOnMoney()
    {
        // Typst parses JSON numbers as float. Money reaches the modules as final strings, so no module may convert one.
        foreach (var (path, bytes) in TypstModules.All)
        {
            var code = CommentRegex().Replace(System.Text.Encoding.UTF8.GetString(bytes), "");
            Assert.False(FloatCallRegex().IsMatch(code), $"{path} converts a value to a number");
        }
    }

    [Fact]
    public void Modules_ShouldNotImportPackagesOrEvalData()
    {
        foreach (var (path, bytes) in TypstModules.All)
        {
            var code = CommentRegex().Replace(System.Text.Encoding.UTF8.GetString(bytes), "");
            Assert.DoesNotContain("@preview", code);
            Assert.DoesNotContain("eval(", code);
            Assert.DoesNotContain("read(", code);
        }
    }

    [GeneratedRegex(@"//[^\r\n]*")]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"\b(float|decimal|int|calc\.\w+)\(")]
    private static partial Regex FloatCallRegex();
}

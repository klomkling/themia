using System.Security.Cryptography;
using Microsoft.Extensions.Logging.Abstractions;

namespace Themia.Pdf.Typst.Tests;

/// <summary>
/// Renders the shipped modules with the real pinned typst and pins the output bytes. A changed pin means an issued
/// document would no longer re-render byte-identical: add a new module version instead of editing a released one.
/// Set TYPST_PATH to the typst binary. CI sets THEMIA_REQUIRE_TYPST=1, which turns a missing binary into a failure.
/// </summary>
[Trait("Category", "Integration")]
public sealed class RealTypstTests
{
    private const string PinnedVersion = "typst 0.15.1 (9dfd3a08)";
    private static readonly DateTimeOffset Issued = new(2026, 10, 14, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("tax-one-line.json", "82e5340ae6243930c0d7da704495f1f3e3161669d82813b4a7fca8d75020a6f9")]
    [InlineData("tax-forty-lines.json", "666c19c5532ed3e5d375c0640d4eff0bb2569f0ad88fad8629b8b31fb6e18fb4")]
    public async Task TaxV1_ShouldRenderTheSameBytesEveryTime(string fixture, string expectedSha256)
    {
        if (!TryGetTypst(out var typst))
            return;
        using var renderer = new TypstPdfRenderer(
            Microsoft.Extensions.Options.Options.Create(new ThemiaTypstOptions { ExecutablePath = typst, ExpectedVersion = PinnedVersion }),
            NullLogger<TypstPdfRenderer>.Instance);
        var document = new TypstDocument(
            """
            #import "/themia/tax/v1/tax.typ": tax-document
            #tax-document(json("data.json"))
            """,
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture)),
            Issued);

        var first = await renderer.RenderAsync(document);
        var second = await renderer.RenderAsync(document);

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(first.Pdf)).ToLowerInvariant());
    }

    // The package exists on Typst Universe, so without the dead proxy a networked machine downloads it and compiles.
    [Theory]
    [InlineData("#import \"@preview/example:0.1.0\": *")]
    [InlineData("#let spec = \"@pre\" + \"view/example:0.1.0\"\n#import spec: *")]
    public async Task RenderAsync_ShouldNotDownloadAPackage(string source)
    {
        if (!TryGetTypst(out var typst))
            return;
        using var renderer = new TypstPdfRenderer(
            Microsoft.Extensions.Options.Options.Create(new ThemiaTypstOptions { ExecutablePath = typst, ExpectedVersion = PinnedVersion }),
            NullLogger<TypstPdfRenderer>.Instance);

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(new TypstDocument(source, "{}", Issued)));
    }

    internal static bool TryGetTypst(out string path)
    {
        path = Environment.GetEnvironmentVariable("TYPST_PATH") ?? "";
        if (File.Exists(path))
            return true;
        Assert.True(Environment.GetEnvironmentVariable("THEMIA_REQUIRE_TYPST") != "1",
            "THEMIA_REQUIRE_TYPST=1 but TYPST_PATH does not point at a typst binary.");
        return false;
    }
}

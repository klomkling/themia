using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Themia.Pdf;
using Themia.Pdf.Typst;
using Xunit;

namespace Themia.ETax.Withholding.Tests;

/// <summary>
/// Template version "wht/v1": the Typst certificate. The data tests need no binary; the render tests need TYPST_PATH
/// (CI sets THEMIA_REQUIRE_TYPST=1, which turns a missing binary into a failure).
/// </summary>
public sealed class WhtV1TypstTests
{
    private const string PinnedVersion = "typst 0.15.1 (9dfd3a08)";

    private sealed class CapturingTypst : ITypstPdfRenderer
    {
        public TypstDocument? Document { get; private set; }

        public Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default)
        {
            Document = document;
            return Task.FromResult(new TypstRenderResult(Encoding.ASCII.GetBytes("%PDF-fake"), "typst-fake"));
        }
    }

    private sealed class MutatingTypst(ITypstPdfRenderer inner, Func<string, string> mutate) : ITypstPdfRenderer
    {
        public Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default) =>
            inner.RenderAsync(document with { DataJson = mutate(document.DataJson) }, ct);
    }

    private sealed class ThrowingChromium : IVersionedPdfRenderer
    {
        public Task<byte[]> RenderHtmlAsync(string html, PdfRenderOptions? options = null, CancellationToken ct = default) => throw new InvalidOperationException("chromium");

        public Task<PdfRenderResult> RenderHtmlWithVersionAsync(string html, PdfRenderOptions? options = null, CancellationToken ct = default) =>
            throw new InvalidOperationException("chromium");
    }

    private static WithholdingCertificateSnapshot Full() => Samples.Valid() with
    {
        Rows =
        [
            Samples.Valid().Rows[0],
            Samples.Valid().Rows[0] with { FormRow = WithholdingFormRow.Royalty40_3, Section = "40(3)", LabelTh = "ค่าแห่งลิขสิทธิ์", AmountPaidSatang = 12_345_678, TaxWithheldSatang = 370_370 },
        ],
        Totals = new WithholdingTotals { PaidSatang = 13_345_678, WithheldSatang = 400_370 },
        Funds = new WithholdingFunds { SocialSecuritySatang = 75_000, ProvidentFundSatang = 120_000 },
    };

    private static ServiceProvider Real(string path) => new ServiceCollection()
        .AddLogging()
        .AddThemiaTypst(o => { o.ExecutablePath = path; o.ExpectedVersion = PinnedVersion; })
        .BuildServiceProvider();

    private static bool TryGetTypst(out string path)
    {
        path = Environment.GetEnvironmentVariable("TYPST_PATH") ?? "";
        if (File.Exists(path))
            return true;
        Assert.True(Environment.GetEnvironmentVariable("THEMIA_REQUIRE_TYPST") != "1", "THEMIA_REQUIRE_TYPST=1 but TYPST_PATH does not point at a typst binary.");
        return false;
    }

    private static async Task<TaxDocumentRender> RenderAsync(
        ITypstPdfRenderer typst, WithholdingCertificateSnapshot snapshot, WithholdingCopy copy = WithholdingCopy.Copy1,
        WithholdingRenderMode mode = WithholdingRenderMode.Issued, WithholdingSignatureImage? signature = null) =>
        await new WithholdingCertificateRenderer(typst, new ChromiumWithholdingPdfRenderer(new ThrowingChromium()))
            .RenderAsync(snapshot, WithholdingTemplates.TypstVersion, copy, mode, signature);

    // The message carries the full hash: xunit truncates long strings in a plain Assert.Equal diff.
    private static void AssertPinned(string name, byte[] pdf) =>
        Assert.True(Pins.GetValueOrDefault(name) == Sha(pdf), $"PIN {name} {Sha(pdf)}");

    private static string Sha(byte[] pdf) => Convert.ToHexString(SHA256.HashData(pdf)).ToLowerInvariant();

    // ---- data contract (no binary) ----

    private static WithholdingCertificateRecord Stored(WithholdingCertificateState state, string? signatureSha256 = null)
    {
        var snapshot = Samples.Valid();
        var json = WithholdingSnapshotSerializer.Serialize(snapshot);
        return new WithholdingCertificateRecord
        {
            Id = Guid.NewGuid(),
            SourceEventId = "pay_1",
            Revision = 1,
            PayerId = "payer-1",
            DocumentNumber = snapshot.DocumentNumber,
            IssueDate = snapshot.IssueDate,
            SnapshotJson = json,
            SnapshotSchemaVersion = snapshot.SchemaVersion,
            SnapshotSha256 = WithholdingSnapshotSerializer.ComputeHash(json),
            SignatureSha256 = signatureSha256,
            TemplateVersion = WithholdingTemplates.TypstVersion,
            State = state,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };
    }

    [Fact]
    public async Task RenderStoredAsync_ShouldForceCancelled_WhenStoredRecordUsesTypstVersion()
    {
        var typst = new CapturingTypst();

        var render = await new WithholdingCertificateRenderer(typst, new ChromiumWithholdingPdfRenderer(new ThrowingChromium()))
            .RenderStoredAsync(Stored(WithholdingCertificateState.Cancelled), WithholdingCopy.Copy1, WithholdingRenderMode.Issued);

        using var json = JsonDocument.Parse(typst.Document!.DataJson);
        Assert.True(json.RootElement.GetProperty("cancelled").GetBoolean());
        Assert.Equal("typst-fake", render.RendererVersion);
    }

    [Fact]
    public async Task RenderStoredAsync_ShouldRefuseAnotherSignatureBeforeTypstIsTouched_WhenStoredRecordUsesTypstVersion()
    {
        var typst = new CapturingTypst();
        var record = Stored(WithholdingCertificateState.Issued, new WithholdingSignatureImage(SignatureFixtures.Png).Sha256);

        var ex = await Assert.ThrowsAsync<WithholdingSignatureException>(() => new WithholdingCertificateRenderer(typst, new ChromiumWithholdingPdfRenderer(new ThrowingChromium()))
            .RenderStoredAsync(record, WithholdingCopy.Copy1, WithholdingRenderMode.Issued, new WithholdingSignatureImage(SignatureFixtures.Jpeg)));

        Assert.Equal(WithholdingSignatureFailure.DifferentImage, ex.Failure);
        Assert.Null(typst.Document);
    }

    [Fact]
    public async Task Render_ShouldHandTypstTheModelWithoutFontCssOrDataUri_WhenSigned()
    {
        var typst = new CapturingTypst();

        await RenderAsync(typst, Full(), signature: new WithholdingSignatureImage(SignatureFixtures.Png));

        var doc = typst.Document!;
        using var json = JsonDocument.Parse(doc.DataJson);
        Assert.False(json.RootElement.TryGetProperty("fontCss", out _));
        Assert.DoesNotContain("data:", doc.DataJson, StringComparison.Ordinal);
        Assert.Equal("signature.png", json.RootElement.GetProperty("signature").GetString());
        Assert.Equal(SignatureFixtures.Png, doc.Files!["signature.png"]);
        Assert.Equal(18, json.RootElement.GetProperty("lines").GetArrayLength());
    }

    [Fact]
    public async Task Render_ShouldNameTheJpegFile_WhenSignatureIsJpeg()
    {
        var typst = new CapturingTypst();

        await RenderAsync(typst, Samples.Valid(), signature: new WithholdingSignatureImage(SignatureFixtures.Jpeg));

        Assert.Equal(["signature.jpg"], typst.Document!.Files!.Keys);
    }

    [Fact]
    public async Task Render_ShouldCarryNoFilesAndNullSignature_WhenUnsigned()
    {
        var typst = new CapturingTypst();

        await RenderAsync(typst, Samples.Valid());

        Assert.Null(typst.Document!.Files);
        using var json = JsonDocument.Parse(typst.Document.DataJson);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("signature").ValueKind);
    }

    [Fact]
    public async Task Render_ShouldStampTheIssueDateAtMidnightUtc_WhenRendered()
    {
        var typst = new CapturingTypst();

        await RenderAsync(typst, Samples.Valid());

        Assert.Equal(new DateTimeOffset(2026, 10, 15, 0, 0, 0, TimeSpan.Zero), typst.Document!.CreationTimestampUtc);
    }

    [Fact]
    public async Task Render_ShouldReturnTheTypstVersionAndHash_WhenRendered()
    {
        var render = await RenderAsync(new CapturingTypst(), Samples.Valid());

        Assert.Equal("typst-fake", render.RendererVersion);
        Assert.Equal(Sha(render.Pdf), render.PdfSha256);
    }

    [Fact]
    public async Task Render_ShouldThrowNamingTheRegistration_WhenNoTypstRendererIsGiven()
    {
        var sut = new WithholdingCertificateRenderer(typst: null, new ChromiumWithholdingPdfRenderer(new ThrowingChromium()));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.RenderAsync(Samples.Valid(), WithholdingTemplates.TypstVersion, WithholdingCopy.Copy1, WithholdingRenderMode.Issued));

        Assert.Contains("AddThemiaTypst", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Render_ShouldNotTouchTypst_WhenTemplateIsAChromiumVersion()
    {
        var typst = new CapturingTypst();
        var sut = new WithholdingCertificateRenderer(typst, new ChromiumWithholdingPdfRenderer(new ThrowingChromium()));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.RenderAsync(Samples.Valid(), "2", WithholdingCopy.Copy1, WithholdingRenderMode.Issued));

        Assert.Null(typst.Document);
    }

    [Fact]
    public async Task Render_ShouldFailClosedOnLegacyVersions_WhenConstructedTypstOnly()
    {
        var typst = new CapturingTypst();
        var sut = new WithholdingCertificateRenderer(typst);

        Assert.True(sut.Supports(WithholdingTemplates.TypstVersion));
        Assert.False(sut.Supports("1"));
        Assert.False(sut.Supports("2"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.RenderAsync(Samples.Valid(), "2", WithholdingCopy.Copy1, WithholdingRenderMode.Issued));
        Assert.Contains("Themia.ETax.Chromium", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Supports_ShouldBeFalseForAllVersions_WhenBothBackendsAreNull()
    {
        var sut = new WithholdingCertificateRenderer(typst: null, legacy: null);

        Assert.False(sut.Supports(WithholdingTemplates.TypstVersion));
        Assert.False(sut.Supports("1"));
        Assert.False(sut.Supports("2"));
    }

    [Fact]
    public void Templates_ShouldSupportTypstButKeepChromiumAsCurrent_WhenInspected()
    {
        Assert.True(WithholdingTemplates.IsSupported("wht/v1"));
        Assert.Equal("2", WithholdingTemplates.CurrentVersion);
    }

    [Fact]
    public void Data_ShouldBeStable_WhenBuiltTwice()
    {
        var first = WithholdingTypstData.Build(Full(), WithholdingCopy.Copy2, WithholdingRenderMode.ReplacementCopy, null);
        var second = WithholdingTypstData.Build(Full(), WithholdingCopy.Copy2, WithholdingRenderMode.ReplacementCopy, null);

        Assert.Equal(first.DataJson, second.DataJson);
    }

    // ---- real typst ----

    public static TheoryData<string> Cases() => new() { "minimal", "full", "copy2", "replacement", "cancelled", "other-condition", "other-row", "long-address", "legacy-id", "forms" };

    private static WithholdingCertificateSnapshot CaseSnapshot(string name) => name switch
    {
        "minimal" or "copy2" or "replacement" or "cancelled" => Samples.Valid(),
        "full" => Full(),
        "other-condition" => Samples.Valid() with { Condition = WithholdingCondition.Other, ConditionOther = "จ่ายผ่านตัวแทน" },
        "other-row" => Samples.Valid() with
        {
            Rows = [Samples.Valid().Rows[0] with { FormRow = WithholdingFormRow.Other, Section = "40(8)", LabelTh = "อื่นๆ", Description = "ค่าบริการติดตั้งระบบ" }],
        },
        "long-address" => Samples.Valid() with
        {
            Payee = Samples.Valid().Payee with { Address = string.Concat(Enumerable.Repeat("123/45 หมู่บ้านตัวอย่างสุขสันต์ ซอยเพชรบุรี 39 ถนนเพชรบุรี แขวงมักกะสัน เขตราชเทวี กรุงเทพมหานคร ", 2)) },
        },
        "legacy-id" => Samples.Valid() with { PayeeLegacyTaxId = "1234567890123" },
        "forms" => Samples.Valid() with { FilingForm = WithholdingFilingForm.Pnd1ASpecial },
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static (WithholdingCopy Copy, WithholdingRenderMode Mode) CaseMode(string name) => name switch
    {
        "copy2" => (WithholdingCopy.Copy2, WithholdingRenderMode.Issued),
        "replacement" => (WithholdingCopy.Copy2, WithholdingRenderMode.ReplacementCopy),
        "cancelled" => (WithholdingCopy.Copy1, WithholdingRenderMode.Cancelled),
        _ => (WithholdingCopy.Copy1, WithholdingRenderMode.Issued),
    };

    private static readonly Dictionary<string, string> Pins = new()
    {
        ["cancelled"] = "b13cb2e97853b4beb82cdb589e0295478ffd50e1d028b0b317523696ddd30171",
        ["copy2"] = "f59a733c5f725b37da6e1bd58c963c7802992f357992caadd142bd2fa899785b",
        ["forms"] = "0726a1714ffadf8d19ba7f35cd9e44011e09c21c0a3abb4e98719c5cdef249cf",
        ["full"] = "47f6d92168a767eb44d86463c03d44eaa7cba43bae5dfd117be634819030b12a",
        ["legacy-id"] = "7f28bf669c8d903fbbb7a25fa4866024d18e12e72d52891efa7451324514a013",
        ["long-address"] = "986305b50947c04ce9b454cfd82af1149883f78108b2b24dc0576d561ed7282c",
        ["minimal"] = "d8e564615a0b9b3f0d388e7048dfeb4915bb6fd39360fbf60ec7b687a62db92c",
        ["other-row"] = "0f4c6bdd8e9684d8743409cc9ad3d824c2d58e62c642e4e1050d98e5f35919f1",
        ["other-condition"] = "51e223da06d99dfecbd42fa8527acfcebd32da213614ea2d735685b7cd4e164b",
        ["replacement"] = "5a50dc75b608f0dc0f58bc36b86eedb4ce89e59ce9caf38f38b533b38cb784a5",
        ["signed"] = "508c4748bb3a7dd81cdec25b4f7b64040c0663c24ade62ce0e4fb963ac9b50c3",
    };

    [Theory]
    [MemberData(nameof(Cases))]
    [Trait("Category", "Integration")]
    public async Task Render_ShouldGiveThePinnedSinglePagePdf_WhenRenderedTwice(string name)
    {
        if (!TryGetTypst(out var path))
            return;
        using var host = Real(path);
        var typst = host.GetRequiredService<ITypstPdfRenderer>();
        var (copy, mode) = CaseMode(name);

        var first = await RenderAsync(typst, CaseSnapshot(name), copy, mode);
        var second = await RenderAsync(typst, CaseSnapshot(name), copy, mode);

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(1, PageCount(first.Pdf));
        AssertPinned(name, first.Pdf);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Render_ShouldPinTheSignedPdf_WhenSignatureIsPng()
    {
        if (!TryGetTypst(out var path))
            return;
        using var host = Real(path);
        var typst = host.GetRequiredService<ITypstPdfRenderer>();

        var first = await RenderAsync(typst, Full(), signature: new WithholdingSignatureImage(SignatureFixtures.Png));
        var second = await RenderAsync(typst, Full(), signature: new WithholdingSignatureImage(SignatureFixtures.Png));

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(1, PageCount(first.Pdf));
        AssertPinned("signed", first.Pdf);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Render_ShouldKeepMarkupTextLiteral_WhenANameLooksLikeTypst()
    {
        if (!TryGetTypst(out var path))
            return;
        using var host = Real(path);
        var typst = host.GetRequiredService<ITypstPdfRenderer>();
        var hostile = Samples.Valid() with { Payee = Samples.Valid().Payee with { Name = "#panic(\"x\") *บริษัท* $x$ \\" } };

        var render = await RenderAsync(typst, hostile);

        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(render.Pdf, 0, 4), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("taxIdGroup")]
    [InlineData("lineCount")]
    [InlineData("missingAmounts")]
    [Trait("Category", "Integration")]
    public async Task Render_ShouldFailCompile_WhenTheDataShapeIsWrong(string breakage)
    {
        if (!TryGetTypst(out var path))
            return;
        using var host = Real(path);
        var real = host.GetRequiredService<ITypstPdfRenderer>();
        var broken = new MutatingTypst(real, json => Break(json, breakage));

        await Assert.ThrowsAsync<TypstCompileException>(() => RenderAsync(broken, Samples.Valid()));
    }

    private static string Break(string json, string breakage)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        switch (breakage)
        {
            case "taxIdGroup":
                node["payer"]!["taxId"]![1]!["cells"]!.AsArray().RemoveAt(0);
                break;
            case "lineCount":
                node["lines"]!.AsArray().RemoveAt(0);
                break;
            case "missingAmounts":
                foreach (var line in node["lines"]!.AsArray())
                    if (line!["hasAmount"]!.GetValue<bool>())
                        line["paid"] = null;
                break;
        }

        return node.ToJsonString();
    }

    private static int PageCount(byte[] pdf) =>
        System.Text.RegularExpressions.Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page[^s]").Count;
}

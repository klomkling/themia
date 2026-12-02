using System.Security.Cryptography;
using System.Text;
using Themia.ETax.Typst;
using Themia.Pdf.Typst;
using Xunit;

namespace Themia.ETax.Tests;

public sealed class TypstTaxDocumentRendererTests
{
    private const string SellerId = "seller-1";
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private sealed class CapturingTypst : ITypstPdfRenderer
    {
        public TypstDocument? Document { get; private set; }

        public Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default)
        {
            Document = document;
            return Task.FromResult(new TypstRenderResult([1, 2, 3, 4], "typst fake|fonts 000000000000|contract 1"));
        }
    }

    private sealed class FixedLogos(TaxDocumentLogo? logo) : ITaxDocumentLogoSource
    {
        public Task<TaxDocumentLogo?> GetCurrentAsync(string sellerId, CancellationToken ct = default) => Task.FromResult(logo);

        public Task<TaxDocumentLogo?> FindAsync(string sellerId, string sha256, CancellationToken ct = default) => Task.FromResult(logo);
    }

    private static (TypstTaxDocumentRenderer Renderer, CapturingTypst Typst) Create(TaxDocumentLogo? logo = null)
    {
        var typst = new CapturingTypst();
        return (new TypstTaxDocumentRenderer(typst, new FixedLogos(logo)), typst);
    }

    private static TaxDocumentSnapshot Receipt() => Samples.Receipt();
    private static TaxDocumentSnapshot Credit() => Samples.AdjustmentNote(TaxDocumentKind.CreditNote, 214_000, 107_000);
    private static TaxDocumentSnapshot WithLogo(TaxDocumentSnapshot s, TaxDocumentLogo logo) => s with { LogoSha256 = logo.Sha256 };

    [Theory]
    [InlineData("tax/v2", true)]
    [InlineData("taxnote/v2", true)]
    [InlineData("4", false)]
    [InlineData("tax/v1", false)]
    [InlineData("", false)]
    public void Supports_ShouldBeTrue_OnlyForTheTwoTypstModules(string version, bool expected) =>
        Assert.Equal(expected, Create().Renderer.Supports(version));

    [Fact]
    public void Ctor_ShouldThrow_WhenAnArgumentIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new TypstTaxDocumentRenderer(null!, new FixedLogos(null)));
        Assert.Throws<ArgumentNullException>(() => new TypstTaxDocumentRenderer(new CapturingTypst(), null!));
    }

    [Fact]
    public async Task Render_ShouldHandTheTaxModuleToTypst_ForTaxV2()
    {
        var (renderer, typst) = Create();

        var render = await renderer.RenderForSellerAsync(SellerId, Receipt(), "tax/v2", TaxDocumentMarker.Original);

        Assert.Equal(TypstTaxDocumentRenderer.TaxMainSource, typst.Document!.MainSource);
        Assert.Equal(TaxDocumentTypstData.ForTaxV2(Receipt()).DataJson, typst.Document.DataJson);
        Assert.Equal(new DateTimeOffset(2026, 10, 14, 0, 0, 0, TimeSpan.Zero), typst.Document.CreationTimestampUtc);
        Assert.Equal([1, 2, 3, 4], render.Pdf);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(render.Pdf)).ToLowerInvariant(), render.PdfSha256);
        Assert.Equal("typst fake|fonts 000000000000|contract 1", render.RendererVersion);
    }

    [Fact]
    public async Task Render_ShouldHandTheNoteModuleToTypst_ForTaxNoteV2()
    {
        var (renderer, typst) = Create();

        await renderer.RenderForSellerAsync(SellerId, Credit(), "taxnote/v2", TaxDocumentMarker.Copy);

        Assert.Equal(TypstTaxDocumentRenderer.NoteMainSource, typst.Document!.MainSource);
        Assert.Equal(TaxDocumentTypstData.ForTaxNoteV2(Credit(), TaxDocumentMarker.Copy).DataJson, typst.Document.DataJson);
    }

    [Fact]
    public async Task Render_ShouldPassTheBuilderFilesInstanceUnchanged_WhenTheSnapshotHasALogo()
    {
        var logo = new TaxDocumentLogo(PngBytes);
        var (renderer, typst) = Create(logo);

        await renderer.RenderForSellerAsync(SellerId, WithLogo(Receipt(), logo), "tax/v2", TaxDocumentMarker.Original);

        var file = Assert.Single(typst.Document!.Files!);
        Assert.Equal("logo.png", file.Key);
        Assert.Equal(PngBytes, file.Value);
    }

    [Fact]
    public async Task Render_ShouldPassNoFiles_WhenTheSnapshotHasNoLogo()
    {
        var (renderer, typst) = Create();

        await renderer.RenderForSellerAsync(SellerId, Receipt(), "tax/v2", TaxDocumentMarker.Original);

        Assert.Null(typst.Document!.Files);
    }

    [Fact]
    public async Task Render_ShouldThrowLogoException_WhenTheSourceHoldsNoLogo()
    {
        var logo = new TaxDocumentLogo(PngBytes);
        var (renderer, typst) = Create(logo: null);

        var ex = await Assert.ThrowsAsync<TaxDocumentLogoException>(() =>
            renderer.RenderForSellerAsync(SellerId, WithLogo(Receipt(), logo), "tax/v2", TaxDocumentMarker.Original));

        Assert.Null(typst.Document);
        Assert.NotNull(ex);
    }

    [Fact]
    public async Task Render_ShouldThrowLogoException_WhenTheSourceReturnsAnotherImage()
    {
        var recorded = new TaxDocumentLogo(PngBytes);
        var (renderer, typst) = Create(new TaxDocumentLogo(JpegBytes));

        await Assert.ThrowsAsync<TaxDocumentLogoException>(() =>
            renderer.RenderForSellerAsync(SellerId, WithLogo(Receipt(), recorded), "tax/v2", TaxDocumentMarker.Original));

        Assert.Null(typst.Document);
    }

    [Theory]
    [InlineData("4")]
    [InlineData("tax/v1")]
    public async Task Render_ShouldThrowArgumentException_ForAVersionItDoesNotPrint(string version) =>
        await Assert.ThrowsAsync<ArgumentException>(() => Create().Renderer.RenderForSellerAsync(SellerId, Receipt(), version, TaxDocumentMarker.Original));

    [Fact]
    public async Task Render_ShouldThrowArgumentException_WhenTheSellerIsBlank() =>
        await Assert.ThrowsAsync<ArgumentException>(() => Create().Renderer.RenderForSellerAsync(" ", Receipt(), "tax/v2", TaxDocumentMarker.Original));

    [Fact]
    public async Task Render_ShouldThrowNotSupported_WhenTheNoteModuleGetsAReceipt() =>
        await Assert.ThrowsAsync<NotSupportedException>(() => Create().Renderer.RenderForSellerAsync(SellerId, Receipt(), "taxnote/v2", TaxDocumentMarker.Original));

    // ---- whole-TypstDocument golden pins (MainSource + DataJson + timestamp + file names and byte digests) ----

    internal static string Fingerprint(TypstDocument d)
    {
        var text = new StringBuilder()
            .Append(d.MainSource).Append("\n--data--\n").Append(d.DataJson)
            .Append("\n--ts--\n").Append(d.CreationTimestampUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture)).Append("\n--files--\n");
        if (d.Files is null)
            text.Append("none");
        else
            foreach (var f in d.Files.OrderBy(f => f.Key, StringComparer.Ordinal))
                text.Append(f.Key).Append('=').Append(Convert.ToHexString(SHA256.HashData(f.Value)).ToLowerInvariant()).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).ToLowerInvariant();
    }

    private static TaxDocumentSnapshot Discounted() => Receipt() with
    {
        Lines = [new TaxDocumentLine { Description = "Boost package", AmountExVatSatang = 93_458 }],
        Discount = new TaxDocumentDiscount { Description = "Credit applied", AmountExVatSatang = 37_383 },
        Totals = new TaxDocumentTotals
        {
            ExVatSatang = 56_075, VatSatang = 3_925, InclVatSatang = 60_000, WithheldSatang = 0, NetReceivedSatang = 60_000, VatRateBasisPoints = 700,
        },
    };

    private static TaxDocumentSnapshot Replaced(TaxDocumentSnapshot s) => s with
    {
        Replacement = new TaxDocumentReplacement
        {
            ReplacesDocumentId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            OriginalDocumentNumber = "TAX-2026-000000",
            OriginalIssueDate = new DateOnly(2026, 10, 1),
            Reason = "typo",
        },
    };

    private static TaxDocumentSnapshot Paid(TaxDocumentSnapshot s) =>
        s with { Payment = new TaxPayment { Method = TaxPaymentMethod.Transfer, Date = new DateOnly(2026, 10, 14) } };

    public static TheoryData<string> FixtureNames => new(Fixtures.Keys);

    private static readonly TaxDocumentLogo Png = new(PngBytes);
    private static readonly TaxDocumentLogo Jpg = new(JpegBytes);

    private static readonly Dictionary<string, (string Version, TaxDocumentSnapshot Snapshot, TaxDocumentMarker Marker, TaxDocumentLogo? Logo)> Fixtures = new()
    {
        ["tax-plain-original"] = ("tax/v2", Receipt(), TaxDocumentMarker.Original, null),
        ["tax-plain-copy"] = ("tax/v2", Receipt(), TaxDocumentMarker.Copy, null),
        ["tax-cancelled-copy"] = ("tax/v2", Receipt(), TaxDocumentMarker.CancelledCopy, null),
        ["tax-payment-original"] = ("tax/v2", Paid(Receipt()), TaxDocumentMarker.Original, null),
        ["tax-discount-original"] = ("tax/v2", Discounted(), TaxDocumentMarker.Original, null),
        ["tax-replacement-original"] = ("tax/v2", Replaced(Receipt()), TaxDocumentMarker.Original, null),
        ["tax-logo-png-original"] = ("tax/v2", WithLogo(Receipt(), Png), TaxDocumentMarker.Original, Png),
        ["tax-logo-jpg-copy"] = ("tax/v2", WithLogo(Receipt(), Jpg), TaxDocumentMarker.Copy, Jpg),
        ["note-credit-original"] = ("taxnote/v2", Credit(), TaxDocumentMarker.Original, null),
        ["note-credit-copy"] = ("taxnote/v2", Credit(), TaxDocumentMarker.Copy, null),
        ["note-credit-cancelled-copy"] = ("taxnote/v2", Credit(), TaxDocumentMarker.CancelledCopy, null),
        ["note-debit-original"] = ("taxnote/v2", Samples.AdjustmentNote(TaxDocumentKind.DebitNote, 107_000, 214_000), TaxDocumentMarker.Original, null),
        ["note-full-cancellation-original"] = ("taxnote/v2", Samples.FullCancellationCreditNote(), TaxDocumentMarker.Original, null),
        ["note-replacement-original"] = ("taxnote/v2", Replaced(Credit()), TaxDocumentMarker.Original, null),
        ["note-logo-png-original"] = ("taxnote/v2", WithLogo(Credit(), Png), TaxDocumentMarker.Original, Png),
        ["note-logo-jpg-copy"] = ("taxnote/v2", WithLogo(Credit(), Jpg), TaxDocumentMarker.Copy, Jpg),
    };

    private static readonly Dictionary<string, string> Golden = new()
    {
        ["note-credit-cancelled-copy"] = "2d818e2b3fb609a71d4a23276c6e9f47df24de12cd22eb89bc065b8fe8a4bf48",
        ["note-credit-copy"] = "a66c02a58dbc823719aa21d1b222aa9c70f29afbe51cf2e5d4abfcb3b8068353",
        ["note-credit-original"] = "13860b7601544be04df193c6c1ec491e8f3b0a97d9c80aaddba17d821feae1bc",
        ["note-debit-original"] = "558cfe43ae3e0d039cfa423176ab4f9036e4213f19bcd10ec12ba2561ddbdaba",
        ["note-full-cancellation-original"] = "ed625867b2638b340a755c9053107b15cc15ca767ec3d505fad448191afdc3cb",
        ["note-logo-jpg-copy"] = "1a673f97525cf1953877d0a40dc6c4e9eb01aa0a5e3d9a26d44aef4bc52cfad3",
        ["note-logo-png-original"] = "fc970ee685391103058658a83c765aaf75dd6d06f94cdd9abbb28e5d74cba21b",
        ["note-replacement-original"] = "8bdd5fbd526e1d1924793d63a6b62c8ad91ced02aab891beb5f5e4620770ee36",
        ["tax-cancelled-copy"] = "acbd088fd5dccbedf53e27ae004a9aeb96bb679a93364965984e612b45c553a4",
        ["tax-discount-original"] = "4fc5a3eb4c021b226f630b53025a89202c5406e6106b99a5bf5c8dd808c99f96",
        ["tax-logo-jpg-copy"] = "4ba77f0aa53b486f2978e664daba08d02ea1cc5541bb8f899c72c31d890795dc",
        ["tax-logo-png-original"] = "029a0408a9168279535bf400f05bb0d695cbb348b54e2888f1533eb1fe3655ce",
        ["tax-payment-original"] = "f2d3001b50cc1b8cdc51655fb97350a8a0d76b2658525eb7306525184de19c59",
        ["tax-plain-copy"] = "409cb314192af4d283ca6fbdac9d256f702ed0d351d2cd7942b7ae628c177af8",
        ["tax-plain-original"] = "589d4abf9f20441c0e3ed61d8863e5b11d58747f0b127f1b78b7da43c6c3450a",
        ["tax-replacement-original"] = "39b45afb69a5187f111f41be429b4f8b4ff8d5307be384d8631c2eb76d03a66c",
    };

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public async Task Render_ShouldHandTypstTheSameDocumentAsAlways_ForEveryFixture(string name)
    {
        var (version, snapshot, marker, logo) = Fixtures[name];
        var (renderer, typst) = Create(logo);

        await renderer.RenderForSellerAsync(SellerId, snapshot, version, marker);

        Assert.True(Golden.TryGetValue(name, out var expected), $"no pin for {name}: {Fingerprint(typst.Document!)}");
        Assert.Equal(expected, Fingerprint(typst.Document!));
    }

    [Fact]
    public void Golden_ShouldHaveOnePinPerFixture() => Assert.Equal(Fixtures.Keys.Order(), Golden.Keys.Order());

    [Theory]
    [InlineData("tax-logo-png-original", "logo.png")]
    [InlineData("tax-logo-jpg-copy", "logo.jpg")]
    [InlineData("note-logo-png-original", "logo.png")]
    [InlineData("note-logo-jpg-copy", "logo.jpg")]
    public async Task Render_ShouldKeyTheFileByTheNameTheDataJsonReferences(string name, string fileName)
    {
        var (version, snapshot, marker, logo) = Fixtures[name];
        var (renderer, typst) = Create(logo);

        await renderer.RenderForSellerAsync(SellerId, snapshot, version, marker);

        using var json = System.Text.Json.JsonDocument.Parse(typst.Document!.DataJson);
        Assert.Equal(fileName, json.RootElement.GetProperty("logo").GetString());
        Assert.Equal(fileName, Assert.Single(typst.Document.Files!).Key);
    }
}

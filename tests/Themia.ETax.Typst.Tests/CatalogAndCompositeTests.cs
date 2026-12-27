using Xunit;

namespace Themia.ETax.Typst.Tests;

public sealed class CatalogAndCompositeTests
{
    private static readonly string[] LegacyIds = ["1", "2", "3", "4", "5", "6", "7"];
    private static readonly string[] TypstIds = [TypstTaxDocumentTemplateCatalog.ReceiptVersion, TypstTaxDocumentTemplateCatalog.AbbreviatedVersion, TypstTaxDocumentTemplateCatalog.NoteVersion];

    public static TheoryData<string> Legacy => new(LegacyIds);

    [Theory]
    [MemberData(nameof(Legacy))]
    public void LegacyIds_ShouldAnswerLikeTheLegacyCatalog_ForEveryQuestion(string id)
    {
        var typst = new TypstTaxDocumentTemplateCatalog();
        var legacy = new LegacyTaxDocumentTemplateCatalog();

        Assert.Equal(legacy.IsSupported(id), typst.IsSupported(id));
        Assert.Equal(legacy.PrintsDiscount(id), typst.PrintsDiscount(id));
        Assert.Equal(legacy.HasLogoSlot(id), typst.HasLogoSlot(id));
        Assert.All(Enum.GetValues<TaxDocumentKind>(), k => Assert.Equal(legacy.StoredVersionFor(id, k), typst.StoredVersionFor(id, k)));
        Assert.All(Enum.GetValues<TaxDocumentForm>(), f => Assert.Equal(legacy.PrintsForm(id, f), typst.PrintsForm(id, f)));
        Assert.All(Enum.GetValues<TaxPaymentMethod>(), m => Assert.Equal(legacy.PrintsPaymentMethod(id, m), typst.PrintsPaymentMethod(id, m)));
    }

    [Fact]
    public void StoredVersionFor_ShouldMapTheFamilyIdPerKind()
    {
        var catalog = new TypstTaxDocumentTemplateCatalog();

        Assert.Equal("tax/v2", catalog.StoredVersionFor("tax/v2", TaxDocumentKind.TaxInvoiceReceipt));
        Assert.Equal("tax/v2", catalog.StoredVersionFor("tax/v2", TaxDocumentKind.TaxInvoiceReceipt, TaxDocumentForm.Full));
        Assert.Equal("taxabb/v1", catalog.StoredVersionFor("tax/v2", TaxDocumentKind.TaxInvoiceReceipt, TaxDocumentForm.Abbreviated));
        Assert.Equal("taxnote/v2", catalog.StoredVersionFor("tax/v2", TaxDocumentKind.CreditNote));
        Assert.Equal("taxnote/v2", catalog.StoredVersionFor("tax/v2", TaxDocumentKind.CreditNote, TaxDocumentForm.Full));
        Assert.Equal("taxnote/v2", catalog.StoredVersionFor("tax/v2", TaxDocumentKind.DebitNote));
        Assert.Equal("taxnote/v2", catalog.StoredVersionFor("tax/v2", TaxDocumentKind.DebitNote, TaxDocumentForm.Full));
    }

    [Fact]
    public void StoredVersionFor_ShouldFailClosed_ForANoteIdAnUnknownIdAnUnknownKindAndAbbreviatedNotes()
    {
        var catalog = new TypstTaxDocumentTemplateCatalog();

        Assert.Throws<ArgumentException>(() => catalog.StoredVersionFor("taxnote/v2", TaxDocumentKind.CreditNote));
        Assert.Throws<ArgumentException>(() => catalog.StoredVersionFor("9", TaxDocumentKind.CreditNote));
        Assert.Throws<ArgumentException>(() => catalog.StoredVersionFor("tax/v2", (TaxDocumentKind)99));
        Assert.Throws<ArgumentException>(() => catalog.StoredVersionFor("tax/v2", TaxDocumentKind.CreditNote, TaxDocumentForm.Abbreviated));
        Assert.Throws<ArgumentException>(() => catalog.StoredVersionFor("tax/v2", TaxDocumentKind.DebitNote, TaxDocumentForm.Abbreviated));
    }

    [Fact]
    public void TypstIds_ShouldAnswerWhatTheModulePrints()
    {
        var catalog = new TypstTaxDocumentTemplateCatalog();

        Assert.All(TypstIds, id =>
        {
            Assert.True(catalog.IsSupported(id));
            Assert.True(id.Length <= 10);
        });
        Assert.True(catalog.HasLogoSlot("tax/v2"));
        Assert.True(catalog.HasLogoSlot("taxnote/v2"));
        Assert.False(catalog.HasLogoSlot("taxabb/v1"));
        Assert.True(catalog.PrintsForm("tax/v2", TaxDocumentForm.Full));
        Assert.False(catalog.PrintsForm("tax/v2", TaxDocumentForm.Abbreviated));
        Assert.True(catalog.PrintsForm("taxnote/v2", TaxDocumentForm.Full));
        Assert.False(catalog.PrintsForm("taxnote/v2", TaxDocumentForm.Abbreviated));
        Assert.True(catalog.PrintsForm("taxabb/v1", TaxDocumentForm.Abbreviated));
        Assert.False(catalog.PrintsForm("taxabb/v1", TaxDocumentForm.Full));
        Assert.All(Enum.GetValues<TaxPaymentMethod>(), m =>
        {
            Assert.True(catalog.PrintsPaymentMethod("tax/v2", m));
            Assert.True(catalog.PrintsPaymentMethod("taxabb/v1", m));
            Assert.False(catalog.PrintsPaymentMethod("taxnote/v2", m));
        });
        Assert.True(catalog.PrintsDiscount("tax/v2"));
        Assert.False(catalog.PrintsDiscount("taxabb/v1"));
        Assert.False(catalog.PrintsDiscount("taxnote/v2"));
    }

    [Fact]
    public void IsSupported_ShouldBeFalse_ForNullBlankAndUnknown()
    {
        var catalog = new TypstTaxDocumentTemplateCatalog();

        Assert.False(catalog.IsSupported(null));
        Assert.False(catalog.IsSupported(""));
        Assert.False(catalog.IsSupported("tax/v1"));
    }

    private sealed class Probe(Func<string, bool> supports) : ITaxDocumentPdfRenderer
    {
        public List<string> Rendered { get; } = [];

        public bool Supports(string templateVersion) => supports(templateVersion);

        public Task<TaxDocumentRender> RenderForSellerAsync(
            string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default)
        {
            Rendered.Add(templateVersion);
            return Task.FromResult(new TaxDocumentRender([1], new string('a', 64), "probe"));
        }
    }

    [Theory]
    [InlineData("tax/v2", true)]
    [InlineData("taxabb/v1", true)]
    [InlineData("taxnote/v2", true)]
    [InlineData("1", false)]
    [InlineData("7", false)]
    public async Task RenderForSellerAsync_ShouldRouteByTheStoredVersion(string version, bool typst)
    {
        var typstProbe = new Probe(v => v is "tax/v2" or "taxabb/v1" or "taxnote/v2");
        var legacyProbe = new Probe(v => LegacyIds.Contains(v));
        var composite = new CompositeTaxDocumentRenderer(typstProbe, legacyProbe);

        Assert.True(composite.Supports(version));
        await composite.RenderForSellerAsync("s", null!, version, TaxDocumentMarker.Original);

        Assert.Equal(typst ? [version] : [], typstProbe.Rendered);
        Assert.Equal(typst ? [] : [version], legacyProbe.Rendered);
    }

    [Fact]
    public void Supports_ShouldBeFalse_ForAnIdNeitherRendererPrints()
    {
        var composite = new CompositeTaxDocumentRenderer(new Probe(_ => false), new Probe(_ => false));

        Assert.False(composite.Supports("tax/v2"));
        Assert.False(composite.Supports("9"));
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenARendererIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new CompositeTaxDocumentRenderer(null!, new Probe(_ => true)));
        Assert.Throws<ArgumentNullException>(() => new CompositeTaxDocumentRenderer(new Probe(_ => true), null!));
    }
}

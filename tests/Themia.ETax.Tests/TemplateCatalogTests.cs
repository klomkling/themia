using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Themia.ETax.Tests;

public sealed class TemplateCatalogTests
{
    private const string Receipt = "tax/v2";
    private const string Note = "taxnote/v2";

    /// <summary>A Typst-style catalog: one configurable family id, a receipt module and a note module that prints no payment row and no discount rows.</summary>
    private sealed class FamilyCatalog : ITaxDocumentTemplateCatalog
    {
        public bool IsSupported(string? templateVersion) => templateVersion is Receipt or Note;

        public string StoredVersionFor(string configuredVersion, TaxDocumentKind kind)
        {
            if (configuredVersion != Receipt)
                throw new ArgumentException("not a family id", nameof(configuredVersion));
            return kind switch
            {
                TaxDocumentKind.TaxInvoiceReceipt => Receipt,
                TaxDocumentKind.CreditNote or TaxDocumentKind.DebitNote => Note,
                _ => throw new ArgumentException("kind", nameof(kind)),
            };
        }

        public bool PrintsForm(string storedVersion, TaxDocumentForm form) => form == TaxDocumentForm.Full;

        public bool PrintsPaymentMethod(string storedVersion, TaxPaymentMethod method) => storedVersion == Receipt;

        public bool PrintsDiscount(string storedVersion) => storedVersion == Receipt;

        public bool HasLogoSlot(string storedVersion) => true;
    }

    private sealed class SpyRenderer(Func<string, bool> supports) : ITaxDocumentPdfRenderer
    {
        public bool Supports(string templateVersion) => supports(templateVersion);

        public Task<TaxDocumentRender> RenderForSellerAsync(
            string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default) =>
            Task.FromResult(new TaxDocumentRender([1, 2, 3], new string('a', 64), "spy|1"));
    }

    private static TaxDocumentService ServiceFor(Flow flow, string configured, ITaxDocumentPdfRenderer? renderer = null, ITaxDocumentTemplateCatalog? catalog = null)
    {
        var templates = new TaxDocumentTemplateOptions { TemplateVersion = configured };
        return new TaxDocumentService(
            flow.Store, flow.Numbers, renderer ?? new SpyRenderer(v => v is Receipt or Note), new TaxDocumentValidationOptions(), templates,
            new OptionsTaxDocumentLogoSource(templates), catalog ?? new FamilyCatalog(), flow.Clock, new CapturingLogger<TaxDocumentService>(flow.Logs));
    }

    private static async Task<TaxDocumentIssueResult> IssueAsync(TaxDocumentService service, IssueTaxDocumentRequest request)
    {
        await using var tx = new InMemoryTaxDocumentStore.FakeTransaction();
        var result = await service.IssueAsync(tx, request);
        if (result.Outcome is TaxDocumentIssueOutcome.Issued)
            tx.Commit();
        else
            tx.Rollback();
        return result;
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("3")]
    [InlineData("4")]
    [InlineData("5")]
    [InlineData("6")]
    [InlineData("7")]
    public void LegacyCatalog_ShouldAnswerLikeTheStaticTemplates_ForEveryVersionAndMethod(string version)
    {
        var catalog = new LegacyTaxDocumentTemplateCatalog();

        Assert.True(catalog.IsSupported(version));
        Assert.Equal(version, catalog.StoredVersionFor(version, TaxDocumentKind.CreditNote));
        Assert.Equal(TaxDocumentTemplates.PrintsDiscount(version), catalog.PrintsDiscount(version));
        Assert.Equal(TaxDocumentTemplates.PageSizeOf(version) is not null, catalog.HasLogoSlot(version));
        Assert.All(Enum.GetValues<TaxPaymentMethod>(), m => Assert.Equal(TaxDocumentTemplates.PrintsPaymentMethod(version, m), catalog.PrintsPaymentMethod(version, m)));
        Assert.All(Enum.GetValues<TaxDocumentForm>(), f => Assert.True(catalog.PrintsForm(version, f)));
    }

    [Fact]
    public void LegacyCatalog_ShouldFailClosed_WhenTheVersionOrKindIsUnknown()
    {
        var catalog = new LegacyTaxDocumentTemplateCatalog();

        Assert.False(catalog.IsSupported("tax/v2"));
        Assert.Throws<ArgumentException>(() => catalog.StoredVersionFor("tax/v2", TaxDocumentKind.CreditNote));
        Assert.Throws<ArgumentException>(() => catalog.StoredVersionFor("1", (TaxDocumentKind)99));
    }

    [Theory]
    [InlineData(Receipt)]
    [InlineData(Note)]
    public void StoredIds_ShouldFitTheTemplateVersionColumn(string stored) => Assert.True(stored.Length <= 10);

    [Fact]
    public void Constructor_ShouldAcceptAFamilyId_WhenCatalogAndRendererSupportEveryStoredVersion() =>
        ServiceFor(new Flow(), Receipt);

    private sealed class LongIdCatalog : ITaxDocumentTemplateCatalog
    {
        public bool IsSupported(string? templateVersion) => true;
        public string StoredVersionFor(string configuredVersion, TaxDocumentKind kind) => kind == TaxDocumentKind.CreditNote ? "taxnote/v10" : "tax/v2";
        public bool PrintsForm(string storedVersion, TaxDocumentForm form) => true;
        public bool PrintsPaymentMethod(string storedVersion, TaxPaymentMethod method) => true;
        public bool PrintsDiscount(string storedVersion) => true;
        public bool HasLogoSlot(string storedVersion) => true;
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenAStoredIdExceedsTheColumn()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ServiceFor(new Flow(), Receipt, new SpyRenderer(_ => true), new LongIdCatalog()));

        Assert.Contains("taxnote/v10", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenTheConfiguredIdIsNotAFamily()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ServiceFor(new Flow(), Note));

        Assert.Contains("TemplateVersion", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenTheRendererCannotPrintTheNoteVersion()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ServiceFor(new Flow(), Receipt, new SpyRenderer(v => v == Receipt)));

        Assert.Contains(Note, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenTheConfiguredVersionIsUnknownToTheCatalog() =>
        Assert.Throws<InvalidOperationException>(() => ServiceFor(new Flow(), "9"));

    [Fact]
    public async Task IssueAsync_ShouldStampTheReceiptModule_WhenAReceiptIsIssuedUnderAFamilyId()
    {
        var flow = new Flow();

        var result = await IssueAsync(ServiceFor(flow, Receipt), Flow.Request());

        Assert.Equal(Receipt, (await flow.GetAsync(result.DocumentId!.Value)).TemplateVersion);
    }

    [Fact]
    public async Task IssueAsync_ShouldStampTheNoteModule_WhenACreditNoteIsIssuedUnderTheSameFamilyId()
    {
        var flow = new Flow();
        var service = ServiceFor(flow, Receipt);
        var original = await flow.GetAsync((await IssueAsync(service, Flow.Request())).DocumentId!.Value);
        await new TaxDocumentSender(flow.Store, flow.Mailer, flow.Failures, new SpyRenderer(_ => true), flow.Options, flow.Clock, new CapturingLogger<TaxDocumentSender>(flow.Logs)).RunOnceAsync();
        var note = Samples.FullCancellationCreditNote();
        var snapshot = note with { Note = note.Note! with { OriginalDocumentId = original.Id, OriginalDocumentNumber = original.DocumentNumber } };

        var result = await IssueAsync(service, Flow.Request("refund_1", snapshot));

        Assert.Equal(TaxDocumentIssueOutcome.Issued, result.Outcome);
        Assert.Equal(Note, (await flow.GetAsync(result.DocumentId!.Value)).TemplateVersion);
    }

    [Fact]
    public async Task IssueAsync_ShouldRefuseTheAbbreviatedFormBeforeANumberIsTaken_WhenTheVersionDoesNotPrintIt()
    {
        var flow = new Flow();
        var snapshot = Samples.Receipt() with { Form = TaxDocumentForm.Abbreviated };

        var result = await IssueAsync(ServiceFor(flow, Receipt), Flow.Request(snapshot: snapshot));

        Assert.Equal(TaxDocumentIssueOutcome.ValidationFailed, result.Outcome);
        Assert.Contains(result.Errors!, e => e.Field == "form" && e.Code == TaxDocumentValidationCode.NotAllowed);
        Assert.Equal(0, flow.Numbers.Calls);
    }

    [Fact]
    public async Task IssueAsync_ShouldAcceptCardAndADiscount_WhenTheReceiptModulePrintsThem()
    {
        var flow = new Flow();
        var snapshot = Samples.Receipt() with { Payment = new TaxPayment { Method = TaxPaymentMethod.Card } };

        var result = await IssueAsync(ServiceFor(flow, Receipt), Flow.Request(snapshot: snapshot));

        Assert.Equal(TaxDocumentIssueOutcome.Issued, result.Outcome);
    }

    [Fact]
    public async Task IssueAsync_ShouldRefuseAPaymentAndADiscount_WhenTheNoteModulePrintsNeither()
    {
        var flow = new Flow();
        var service = ServiceFor(flow, Receipt);
        var original = await flow.GetAsync((await IssueAsync(service, Flow.Request())).DocumentId!.Value);
        var note = Samples.FullCancellationCreditNote();
        var snapshot = note with
        {
            Note = note.Note! with { OriginalDocumentId = original.Id, OriginalDocumentNumber = original.DocumentNumber },
            Payment = new TaxPayment { Method = TaxPaymentMethod.Cash },
            Discount = new TaxDocumentDiscount { Description = "x", AmountExVatSatang = 1 },
        };

        var result = await IssueAsync(service, Flow.Request("refund_1", snapshot));

        Assert.Equal(TaxDocumentIssueOutcome.ValidationFailed, result.Outcome);
        Assert.Contains(result.Errors!, e => e.Field == "payment.method");
        Assert.Contains(result.Errors!, e => e.Field == "discount");
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenALogoIsConfiguredForAVersionWithoutASlot()
    {
        var templates = new TaxDocumentTemplateOptions { TemplateVersion = "1", Logo = new TaxDocumentLogo([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1]) };

        Assert.Throws<InvalidOperationException>(() => templates.Validate());
    }

    [Fact]
    public async Task RunOnceAsync_ShouldStillPrintALegacyRow_WhenTheCatalogOnlyKnowsTypstIds()
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();   // stored "1" by the legacy flow

        await new TaxDocumentSender(flow.Store, flow.Mailer, flow.Failures, new SpyRenderer(_ => true), flow.Options, flow.Clock, new CapturingLogger<TaxDocumentSender>(flow.Logs)).RunOnceAsync();

        Assert.NotEqual("template_unsupported", (await flow.GetAsync(doc.Id)).LastErrorCode);
    }

    [Fact]
    public void AddThemiaETaxRendering_ShouldRegisterTheLegacyCatalog_AndKeepACustomOne()
    {
        var plain = new ServiceCollection().AddThemiaETaxRendering().BuildServiceProvider();
        var custom = new ServiceCollection().AddSingleton<ITaxDocumentTemplateCatalog>(new FamilyCatalog()).AddThemiaETaxRendering().BuildServiceProvider();

        Assert.IsType<LegacyTaxDocumentTemplateCatalog>(plain.GetRequiredService<ITaxDocumentTemplateCatalog>());
        Assert.IsType<FamilyCatalog>(custom.GetRequiredService<ITaxDocumentTemplateCatalog>());
    }
}

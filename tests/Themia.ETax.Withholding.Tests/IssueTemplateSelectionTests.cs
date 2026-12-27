using Microsoft.Extensions.DependencyInjection;
using Themia.Pdf.Typst;
using Xunit;

namespace Themia.ETax.Withholding.Tests;

public sealed class IssueTemplateSelectionTests
{
    private sealed class FakeTypst : ITypstPdfRenderer
    {
        public Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default) =>
            throw new InvalidOperationException("issuing never renders");
    }

    private static ServiceCollection Services(InMemoryWithholdingCertificateStore store, Flow.CountingNumbers numbers)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IWithholdingCertificateStore>(store);
        services.AddSingleton<IWithholdingNumberSource>(numbers);
        return services;
    }

    private static async Task<(Guid Id, string TemplateVersion)> IssueAsync(
        IServiceProvider provider, InMemoryWithholdingCertificateStore store, IssueWithholdingCertificateRequest request)
    {
        using var scope = provider.CreateScope();
        await using var tx = new InMemoryWithholdingCertificateStore.FakeTransaction();
        var result = await scope.ServiceProvider.GetRequiredService<WithholdingCertificateService>().IssueAsync(tx, request);
        Assert.Equal(WithholdingIssueOutcome.Issued, result.Outcome);
        var record = await store.FindByKeyForIssueAsync(tx, request.Key, default);
        await tx.CommitAsync();
        return (result.DocumentId!.Value, record!.TemplateVersion);
    }

    [Fact]
    public async Task Issue_ShouldStampCurrentVersion_WhenNothingIsConfigured()
    {
        var store = new InMemoryWithholdingCertificateStore();
        var services = Services(store, new Flow.CountingNumbers());
        services.AddThemiaETaxWithholding(Samples.Catalogue());
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var issued = await IssueAsync(provider, store, Flow.Request("pay_1", Samples.Valid()));

        Assert.Equal(WithholdingTemplates.CurrentVersion, issued.TemplateVersion);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Issue_ShouldStampTypstVersion_WhenConfigured_InEitherOrder(bool configureFirst)
    {
        var store = new InMemoryWithholdingCertificateStore();
        var services = Services(store, new Flow.CountingNumbers());
        void Configure() => services.ConfigureThemiaETaxWithholdingTemplates(o => o.TemplateVersion = WithholdingTemplates.TypstVersion);
        if (configureFirst)
            Configure();
        services.AddThemiaETaxWithholding(Samples.Catalogue());
        if (!configureFirst)
            Configure();
        services.AddSingleton<ITypstPdfRenderer, FakeTypst>();
        services.AddThemiaETaxWithholdingRendering();
        using var provider = services.BuildServiceProvider(validateScopes: true);

        var issued = await IssueAsync(provider, store, Flow.Request("pay_1", Samples.Valid()));

        Assert.Equal(WithholdingTemplates.TypstVersion, issued.TemplateVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResolvingTheService_ShouldThrowBeforeAnyNumber_WhenTypstIsConfiguredWithoutATypstRenderer(bool withRendering)
    {
        var numbers = new Flow.CountingNumbers();
        var services = Services(new InMemoryWithholdingCertificateStore(), numbers);
        services.AddThemiaETaxWithholding(Samples.Catalogue());
        services.ConfigureThemiaETaxWithholdingTemplates(o => o.TemplateVersion = WithholdingTemplates.TypstVersion);
        if (withRendering)
            services.AddThemiaETaxWithholdingRendering();
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<WithholdingCertificateService>());

        Assert.Contains("AddThemiaTypst", error.Message);
        Assert.Equal(0, numbers.Calls);
    }

    [Fact]
    public void ResolvingTheService_ShouldThrowBeforeAnyNumber_WhenLegacyVersionConfiguredOnTypstOnlyHost()
    {
        var numbers = new Flow.CountingNumbers();
        var services = Services(new InMemoryWithholdingCertificateStore(), numbers);
        services.AddThemiaETaxWithholding(Samples.Catalogue());
        services.AddSingleton<ITypstPdfRenderer, FakeTypst>();
        services.AddThemiaETaxWithholdingRendering();
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<WithholdingCertificateService>());

        Assert.Contains("Themia.ETax.Chromium", error.Message);
        Assert.Equal(0, numbers.Calls);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("")]
    public void Configure_ShouldThrow_WhenTheVersionIsNotSupported(string version) =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().ConfigureThemiaETaxWithholdingTemplates(o => o.TemplateVersion = version));

    [Fact]
    public async Task Replacement_ShouldTakeTheNewVersion_AndTheReplacedCertificateKeepItsOwn()
    {
        var store = new InMemoryWithholdingCertificateStore();
        var numbers = new Flow.CountingNumbers();
        var before = Services(store, numbers);
        before.AddThemiaETaxWithholding(Samples.Catalogue());
        using var old = before.BuildServiceProvider(validateScopes: true);
        var first = Flow.Request("pay_1", Samples.Valid());
        var original = await IssueAsync(old, store, first);

        var after = Services(store, numbers);
        after.AddThemiaETaxWithholding(Samples.Catalogue());
        after.ConfigureThemiaETaxWithholdingTemplates(o => o.TemplateVersion = WithholdingTemplates.TypstVersion);
        after.AddSingleton<ITypstPdfRenderer, FakeTypst>();
        after.AddThemiaETaxWithholdingRendering();
        using var flipped = after.BuildServiceProvider(validateScopes: true);
        await using var read = new InMemoryWithholdingCertificateStore.FakeTransaction();
        var stored = await store.FindByKeyForIssueAsync(read, first.Key, default);
        await read.CommitAsync();
        var second = Flow.Request("pay_1", Samples.Valid() with
        {
            Replacement = new TaxDocumentReplacement { ReplacesDocumentId = original.Id, OriginalDocumentNumber = stored!.DocumentNumber, OriginalIssueDate = stored.IssueDate, Reason = "correction" },
        }, revision: 2);
        var replacement = await IssueAsync(flipped, store, second);

        Assert.Equal(WithholdingTemplates.TypstVersion, replacement.TemplateVersion);
        await using var tx = new InMemoryWithholdingCertificateStore.FakeTransaction();
        var replaced = await store.FindByKeyForIssueAsync(tx, first.Key, default);
        Assert.Equal(WithholdingCertificateState.Cancelled, replaced!.State);
        Assert.Equal(WithholdingTemplates.CurrentVersion, replaced.TemplateVersion);
    }
}

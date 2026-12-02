using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.ETax.Typst;
using Xunit;

namespace Themia.ETax.Tests;

public sealed class TypstRegistrationTests
{
    private sealed class FakeTypstRenderer : ITypstTaxDocumentRenderer
    {
        public bool Supports(string templateVersion) => templateVersion is "tax/v2" or "taxnote/v2";

        public Task<TaxDocumentRender> RenderForSellerAsync(
            string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default) =>
            Task.FromResult(new TaxDocumentRender([1], new string('a', 64), "fake typst"));
    }

    private static ServiceCollection Base()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITaxDocumentStore>(new InMemoryTaxDocumentStore());
        services.AddSingleton<ITaxDocumentNumberSource, FakeNumberSource>();
        services.AddSingleton<ITaxDocumentMailer, ScriptedMailer>();
        services.AddSingleton<ITypstTaxDocumentRenderer, FakeTypstRenderer>();
        return services;
    }

    private static void AssertTypstWired(ServiceCollection services)
    {
        services.ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "tax/v2");
        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        Assert.IsType<CompositeTaxDocumentRenderer>(sp.GetRequiredService<ITaxDocumentPdfRenderer>());
        Assert.IsType<TypstTaxDocumentTemplateCatalog>(sp.GetRequiredService<ITaxDocumentTemplateCatalog>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentSender>());
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldWire_WhenCalledBeforeAddThemiaETaxDocuments()
    {
        var services = Base();
        services.AddThemiaETaxTypst();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");

        AssertTypstWired(services);
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldWire_WhenCalledAfterAddThemiaETaxDocuments()
    {
        var services = Base();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxTypst();

        AssertTypstWired(services);
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldKeepThePdfOptions_OfAddThemiaETaxDocuments()
    {
        var services = Base();
        services.AddThemiaETaxTypst();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test", configurePdf: o => o.MaxConcurrency = 3);

        using var sp = services.BuildServiceProvider();

        Assert.Equal(3, sp.GetRequiredService<Themia.Pdf.ThemiaPdfOptions>().MaxConcurrency);
    }

    [Fact]
    public void ITaxDocumentPdfRenderer_ShouldFailNamingTheMissingCall_WhenTheChromiumRendererIsNotRegistered()
    {
        var services = Base();
        services.AddThemiaETaxTypst();
        using var sp = services.BuildServiceProvider();

        var ex = Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService<ITaxDocumentPdfRenderer>());

        Assert.Contains("AddThemiaETaxDocuments", ex.Message);
    }

    [Fact]
    public void ITaxDocumentPdfRenderer_ShouldFailNamingTheMissingTypstRenderer_WhenNoneIsRegistered()
    {
        var services = Base();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxTypst();
        services.RemoveAll<ITypstTaxDocumentRenderer>();
        using var sp = services.BuildServiceProvider();

        var ex = Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService<ITaxDocumentPdfRenderer>());

        Assert.Contains("ITypstTaxDocumentRenderer", ex.Message);
        Assert.Contains("register", ex.Message);
    }

    [Fact]
    public void TaxDocumentService_ShouldRefuseAConfiguredFamilyId_WhenTypstIsNotRegistered()
    {
        var services = Base();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "tax/v2");
        using var sp = services.BuildServiceProvider();

        Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService<TaxDocumentService>());
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldThrow_ForANullCollection() =>
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddThemiaETaxTypst());
}

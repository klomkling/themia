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

    private sealed class NoopTypst : Themia.Pdf.Typst.ITypstPdfRenderer
    {
        public Task<Themia.Pdf.Typst.TypstRenderResult> RenderAsync(Themia.Pdf.Typst.TypstDocument document, CancellationToken ct = default) =>
            Task.FromResult(new Themia.Pdf.Typst.TypstRenderResult([1], "noop"));
    }

    private static ServiceCollection BaseWithoutTypstRenderer()
    {
        var services = Base();
        services.RemoveAll<ITypstTaxDocumentRenderer>();
        return services;
    }

    [Fact]
    public void ITaxDocumentPdfRenderer_ShouldFailNamingAddThemiaTypst_WhenNoTypstRendererIsAvailable()
    {
        var services = BaseWithoutTypstRenderer();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxTypst();
        using var sp = services.BuildServiceProvider();

        var ex = Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService<ITaxDocumentPdfRenderer>());

        Assert.Contains("AddThemiaTypst", ex.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddThemiaETaxTypst_ShouldRegisterTheTypstRenderer_WhenTheAppRegisteredNone(bool typstFirst)
    {
        var services = BaseWithoutTypstRenderer();
        services.AddSingleton<Themia.Pdf.Typst.ITypstPdfRenderer, NoopTypst>();
        if (typstFirst)
            services.AddThemiaETaxTypst();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        if (!typstFirst)
            services.AddThemiaETaxTypst();
        services.ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "tax/v2");
        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        Assert.IsType<TypstTaxDocumentRenderer>(sp.GetRequiredService<ITypstTaxDocumentRenderer>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentService>());
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldKeepAnAppRegisteredTypstRenderer()
    {
        var services = Base();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxTypst();
        using var sp = services.BuildServiceProvider();

        Assert.IsType<FakeTypstRenderer>(sp.GetRequiredService<ITypstTaxDocumentRenderer>());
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

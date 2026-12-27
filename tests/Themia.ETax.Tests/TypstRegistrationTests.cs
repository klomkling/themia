using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.ETax.Typst;
using Xunit;

namespace Themia.ETax.Tests;

public sealed class TypstRegistrationTests
{
    private sealed class FakeTypstRenderer : ITypstTaxDocumentRenderer
    {
        public bool Supports(string templateVersion) => templateVersion is "tax/v2" or "taxabb/v1" or "taxnote/v2";

        public Task<TaxDocumentRender> RenderForSellerAsync(
            string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default) =>
            Task.FromResult(new TaxDocumentRender([1], new string('a', 64), "fake typst"));
    }

    private sealed class NoopTypst : Themia.Pdf.Typst.ITypstPdfRenderer
    {
        public Task<Themia.Pdf.Typst.TypstRenderResult> RenderAsync(Themia.Pdf.Typst.TypstDocument document, CancellationToken ct = default) =>
            Task.FromResult(new Themia.Pdf.Typst.TypstRenderResult([1], "noop"));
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

    private static ServiceCollection BaseWithoutTypstRenderer()
    {
        var services = Base();
        services.RemoveAll<ITypstTaxDocumentRenderer>();
        return services;
    }

    private static void AssertTypstWired(ServiceCollection services, bool expectLegacy)
    {
        services.ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "tax/v2");
        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        var renderer = sp.GetRequiredService<ITaxDocumentPdfRenderer>();
        Assert.IsType<CompositeTaxDocumentRenderer>(renderer);
        Assert.IsType<TypstTaxDocumentTemplateCatalog>(sp.GetRequiredService<ITaxDocumentTemplateCatalog>());
        Assert.True(renderer.Supports("tax/v2"));
        Assert.True(renderer.Supports("taxabb/v1"));
        Assert.True(renderer.Supports("taxnote/v2"));
        Assert.Equal(expectLegacy, renderer.Supports("1"));
        Assert.Equal(expectLegacy, renderer.Supports("6"));
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentSender>());
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldWireStandalone_WithoutChromiumOrDocuments()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Themia.Pdf.Typst.ITypstPdfRenderer, NoopTypst>();
        services.AddThemiaETaxTypst();
        using var sp = services.BuildServiceProvider();

        var renderer = sp.GetRequiredService<ITaxDocumentPdfRenderer>();
        Assert.IsType<CompositeTaxDocumentRenderer>(renderer);
        Assert.IsType<TypstTaxDocumentRenderer>(sp.GetRequiredService<ITypstTaxDocumentRenderer>());
        Assert.NotNull(sp.GetRequiredService<ITaxDocumentLogoSource>());
        Assert.Null(sp.GetService<Themia.Pdf.IVersionedPdfRenderer>());
        Assert.True(renderer.Supports("tax/v2"));
        Assert.True(renderer.Supports("taxabb/v1"));
        Assert.True(renderer.Supports("taxnote/v2"));
        foreach (var legacy in new[] { "1", "2", "3", "4", "5", "6", "7" })
            Assert.False(renderer.Supports(legacy));
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldWireTypstOnlyHost_AndFailClosedOnLegacyVersions()
    {
        var services = Base();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxTypst();

        AssertTypstWired(services, expectLegacy: false);

        services.ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "6");
        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();
        Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<TaxDocumentService>());
    }

    public static TheoryData<string, bool> SixPermutations() => new()
    {
        { "D,T,R", true },
        { "D,R,T", true },
        { "T,D,R", true },
        { "T,R,D", true },
        { "R,D,T", true },
        { "R,T,D", true },
        { "D,T,R", false },
        { "D,R,T", false },
        { "T,D,R", false },
        { "T,R,D", false },
        { "R,D,T", false },
        { "R,T,D", false },
    };

    [Theory]
    [MemberData(nameof(SixPermutations))]
    public async Task AllSixRegistrationPermutations_ShouldShareOneOptionsInstance_AndSupportTypstAndLegacy(string order, bool configureBefore)
    {
        var logo = new TaxDocumentLogo([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 9]);
        var services = Base();
        if (configureBefore)
            services.ConfigureThemiaETaxTemplates(o => { o.TemplateVersion = "tax/v2"; o.Logo = logo; });

        foreach (var step in order.Split(','))
        {
            switch (step)
            {
                case "D":
                    services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
                    break;
                case "T":
                    services.AddThemiaETaxTypst();
                    break;
                case "R":
                    services.AddThemiaETaxRendering(o => o.MaxConcurrency = 3);
                    break;
            }
        }

        if (!configureBefore)
            services.ConfigureThemiaETaxTemplates(o => { o.TemplateVersion = "tax/v2"; o.Logo = logo; });

        Assert.Single(services, d => d.ServiceType == typeof(TaxDocumentTemplateOptions));
        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        var renderer = sp.GetRequiredService<ITaxDocumentPdfRenderer>();
        Assert.IsType<CompositeTaxDocumentRenderer>(renderer);
        Assert.IsType<TypstTaxDocumentTemplateCatalog>(sp.GetRequiredService<ITaxDocumentTemplateCatalog>());
        Assert.Equal(3, sp.GetRequiredService<Themia.Pdf.ThemiaPdfOptions>().MaxConcurrency);
        Assert.Same(logo, await sp.GetRequiredService<ITaxDocumentLogoSource>().GetCurrentAsync("seller-1"));
        Assert.Equal("tax/v2", sp.GetRequiredService<TaxDocumentTemplateOptions>().TemplateVersion);
        Assert.True(renderer.Supports("tax/v2"));
        Assert.True(renderer.Supports("taxabb/v1"));
        Assert.True(renderer.Supports("taxnote/v2"));
        foreach (var legacy in new[] { "1", "2", "3", "4", "5", "6", "7" })
            Assert.True(renderer.Supports(legacy));
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentSender>());
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldWire_WhenCalledBeforeAddThemiaETaxDocuments()
    {
        var services = Base();
        services.AddThemiaETaxTypst();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");

        AssertTypstWired(services, expectLegacy: false);
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldWire_WhenCalledAfterAddThemiaETaxDocuments()
    {
        var services = Base();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxTypst();

        AssertTypstWired(services, expectLegacy: false);
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldKeepThePdfOptions_OfAddThemiaETaxRendering()
    {
        var services = Base();
        services.AddThemiaETaxTypst();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxRendering(o => o.MaxConcurrency = 3);

        using var sp = services.BuildServiceProvider();

        Assert.Equal(3, sp.GetRequiredService<Themia.Pdf.ThemiaPdfOptions>().MaxConcurrency);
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
        services.AddThemiaETaxRendering();
        services.ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "tax/v2");
        using var sp = services.BuildServiceProvider();

        Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService<TaxDocumentService>());
    }

    [Fact]
    public void AddThemiaETaxTypst_ShouldThrow_ForANullCollection() =>
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddThemiaETaxTypst());
}

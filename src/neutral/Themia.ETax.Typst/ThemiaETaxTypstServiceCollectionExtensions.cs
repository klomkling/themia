using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.Pdf.Typst;

namespace Themia.ETax.Typst;

/// <summary>Registration of the Typst tax document templates.</summary>
public static class ThemiaETaxTypstServiceCollectionExtensions
{
    /// <summary>
    /// Prints with the Typst modules (<c>tax/v2</c>, <c>taxabb/v1</c>, and <c>taxnote/v2</c>): ensures the shared template options and logo source are
    /// registered via <c>AddThemiaETaxCoreTemplateServices</c>, replaces <see cref="ITaxDocumentTemplateCatalog"/> with <see cref="TypstTaxDocumentTemplateCatalog"/>,
    /// and replaces <see cref="ITaxDocumentPdfRenderer"/> with <see cref="CompositeTaxDocumentRenderer"/>.
    /// Legacy template versions (<c>"1"</c> to <c>"7"</c>) are routed lazily to <see cref="ILegacyTaxDocumentPdfRenderer"/> when <c>Themia.ETax.Chromium</c>
    /// (<c>AddThemiaETaxRendering</c>) is registered; on Typst-only hosts without it, legacy versions fail closed (<c>Supports</c> returns <see langword="false"/>).
    /// Works in any order relative to <c>AddThemiaETaxDocuments</c>, <c>AddThemiaETaxRendering</c>, and <c>ConfigureThemiaETaxTemplates</c>.
    /// Select the modules with <c>ConfigureThemiaETaxTemplates(o =&gt; o.TemplateVersion = "tax/v2")</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddThemiaETaxTypst(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddThemiaETaxCoreTemplateServices();
        services.TryAddSingleton<ITypstTaxDocumentRenderer>(sp => new TypstTaxDocumentRenderer(
            sp.GetService<ITypstPdfRenderer>() ?? throw new InvalidOperationException(
                "AddThemiaETaxTypst needs the Typst CLI renderer to print tax/v2, taxabb/v1 and taxnote/v2: call AddThemiaTypst (set ExecutablePath there)."),
            sp.GetRequiredService<ITaxDocumentLogoSource>()));
        services.Replace(ServiceDescriptor.Singleton<ITaxDocumentTemplateCatalog>(_ => new TypstTaxDocumentTemplateCatalog()));
        services.Replace(ServiceDescriptor.Singleton<ITaxDocumentPdfRenderer>(sp => new CompositeTaxDocumentRenderer(
            sp.GetService<ITypstTaxDocumentRenderer>() ?? throw new InvalidOperationException(
                "AddThemiaETaxTypst needs an ITypstTaxDocumentRenderer to print tax/v2, taxabb/v1 and taxnote/v2: register one as a singleton."),
            (ITaxDocumentPdfRenderer?)sp.GetService<ILegacyTaxDocumentPdfRenderer>() ?? UnconfiguredTaxDocumentPdfRenderer.Instance)));
        return services;
    }
}

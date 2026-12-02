using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.Pdf.Typst;

namespace Themia.ETax.Typst;

/// <summary>Registration of the Typst tax document templates.</summary>
public static class ThemiaETaxTypstServiceCollectionExtensions
{
    /// <summary>
    /// Prints with the Typst modules next to the Chromium templates: replaces <see cref="ITaxDocumentTemplateCatalog"/> with
    /// <see cref="TypstTaxDocumentTemplateCatalog"/> and <see cref="ITaxDocumentPdfRenderer"/> with <see cref="CompositeTaxDocumentRenderer"/>,
    /// which sends <c>tax/v2</c> and <c>taxnote/v2</c> to the <see cref="ITypstTaxDocumentRenderer"/> and every other version to the Chromium
    /// <see cref="TaxDocumentRenderer"/>. Works in either order with <c>AddThemiaETaxDocuments</c> / <c>AddThemiaETaxRendering</c>, which must be called
    /// too: this method does not call them, so the PDF options passed to <c>AddThemiaETaxDocuments</c> are never dropped. Select the modules with
    /// <c>ConfigureThemiaETaxTemplates(o =&gt; o.TemplateVersion = "tax/v2")</c>. The last registration wins: a catalog or renderer the app registered
    /// earlier is replaced. The composite is a singleton, so the <see cref="ITypstTaxDocumentRenderer"/> must be a singleton too. When the app registered
    /// none, <see cref="TypstTaxDocumentRenderer"/> is added over the <see cref="Themia.Pdf.Typst.ITypstPdfRenderer"/> of <c>AddThemiaTypst</c>, which this
    /// method does not call (its options are registered with TryAdd, so a later call would be dropped). A missing <c>AddThemiaTypst</c> or
    /// <c>AddThemiaETaxDocuments</c> surfaces when <see cref="TaxDocumentService"/> is first resolved (its constructor asks the renderer what it supports), not at host start.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddThemiaETaxTypst(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ITypstTaxDocumentRenderer>(sp => new TypstTaxDocumentRenderer(
            sp.GetService<ITypstPdfRenderer>() ?? throw new InvalidOperationException(
                "AddThemiaETaxTypst needs the Typst CLI renderer to print tax/v2 and taxnote/v2: call AddThemiaTypst (set ExecutablePath there)."),
            sp.GetService<ITaxDocumentLogoSource>() ?? throw new InvalidOperationException(
                "AddThemiaETaxTypst needs an ITaxDocumentLogoSource: call AddThemiaETaxDocuments (or AddThemiaETaxRendering) as well.")));
        services.Replace(ServiceDescriptor.Singleton<ITaxDocumentTemplateCatalog>(_ => new TypstTaxDocumentTemplateCatalog()));
        services.Replace(ServiceDescriptor.Singleton<ITaxDocumentPdfRenderer>(sp => new CompositeTaxDocumentRenderer(
            sp.GetService<ITypstTaxDocumentRenderer>() ?? throw new InvalidOperationException(
                "AddThemiaETaxTypst needs an ITypstTaxDocumentRenderer to print tax/v2 and taxnote/v2: register one as a singleton."),
            sp.GetService<TaxDocumentRenderer>() ?? throw new InvalidOperationException(
                "AddThemiaETaxTypst needs the Chromium renderer for the legacy template versions: call AddThemiaETaxDocuments (or AddThemiaETaxRendering) as well."))));
        return services;
    }
}

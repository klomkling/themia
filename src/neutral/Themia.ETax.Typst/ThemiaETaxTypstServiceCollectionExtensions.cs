using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
    /// <c>ConfigureThemiaETaxTemplates(o =&gt; o.TemplateVersion = "tax/v2")</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddThemiaETaxTypst(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.Replace(ServiceDescriptor.Singleton<ITaxDocumentTemplateCatalog>(_ => new TypstTaxDocumentTemplateCatalog()));
        services.Replace(ServiceDescriptor.Singleton<ITaxDocumentPdfRenderer>(sp => new CompositeTaxDocumentRenderer(
            sp.GetRequiredService<ITypstTaxDocumentRenderer>(),
            sp.GetService<TaxDocumentRenderer>() ?? throw new InvalidOperationException(
                "AddThemiaETaxTypst needs the Chromium renderer for the legacy template versions: call AddThemiaETaxDocuments (or AddThemiaETaxRendering) as well."))));
        return services;
    }
}

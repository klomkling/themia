using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.ETax;
using Themia.Pdf;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>DI registration for legacy Chromium-backed Themia.ETax rendering.</summary>
public static class ThemiaETaxChromiumServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="TaxDocumentRenderer"/> (as <see cref="TaxDocumentRenderer"/>, <see cref="ILegacyTaxDocumentPdfRenderer"/>, and the default
    /// <see cref="ITaxDocumentPdfRenderer"/> unless an adopter or <c>AddThemiaETaxTypst</c> registered one) and the <c>Themia.Pdf</c> services it prints with
    /// (<see cref="IVersionedPdfRenderer"/>). Idempotent and order-independent with <c>AddThemiaETaxDocuments</c> and <c>AddThemiaETaxTypst</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configurePdf">Optional configuration of <see cref="ThemiaPdfOptions"/>, e.g. a Chromium path.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddThemiaETaxRendering(
        this IServiceCollection services, Action<ThemiaPdfOptions>? configurePdf = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddThemiaPdf(configurePdf);
        services.AddThemiaETaxCoreTemplateServices();
        services.TryAddSingleton<TaxDocumentRenderer>();
        services.TryAddSingleton<ILegacyTaxDocumentPdfRenderer>(sp => sp.GetRequiredService<TaxDocumentRenderer>());
        services.TryAddSingleton<ITaxDocumentPdfRenderer>(sp => sp.GetRequiredService<TaxDocumentRenderer>());
        return services;
    }
}

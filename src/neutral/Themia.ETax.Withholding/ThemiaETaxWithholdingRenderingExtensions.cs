using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.ETax.Withholding;
using Themia.Pdf.Typst;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the withholding certificate renderer.</summary>
public static class ThemiaETaxWithholdingRenderingExtensions
{
    /// <summary>
    /// Registers <see cref="WithholdingCertificateRenderer"/> over whichever backends are registered (<see cref="ITypstPdfRenderer"/> for <c>wht/v1</c>
    /// and/or <see cref="ILegacyWithholdingPdfRenderer"/> from <c>Themia.ETax.Chromium</c> for <c>"1"</c> and <c>"2"</c>). Does not register Chromium or <c>Themia.Pdf</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    public static IServiceCollection AddThemiaETaxWithholdingRendering(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(sp => new WithholdingCertificateRenderer(
            sp.GetService<ITypstPdfRenderer>(),
            sp.GetService<ILegacyWithholdingPdfRenderer>()));
        return services;
    }
}

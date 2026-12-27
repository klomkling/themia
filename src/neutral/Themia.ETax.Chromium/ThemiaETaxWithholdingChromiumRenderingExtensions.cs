using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.ETax.Withholding;
using Themia.Pdf;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers legacy Chromium-backed withholding certificate rendering.</summary>
public static class ThemiaETaxWithholdingChromiumRenderingExtensions
{
    /// <summary>
    /// Registers <see cref="ChromiumWithholdingPdfRenderer"/> (also as <see cref="ILegacyWithholdingPdfRenderer"/>), the Puppeteer PDF renderer it prints through
    /// (<see cref="IVersionedPdfRenderer"/>), and calls <c>AddThemiaETaxWithholdingRendering</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configurePdf">Optional PDF renderer configuration (Chromium path, concurrency).</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddThemiaETaxWithholdingChromiumRendering(
        this IServiceCollection services, Action<ThemiaPdfOptions>? configurePdf = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddThemiaPdf(configurePdf);
        services.TryAddSingleton<ChromiumWithholdingPdfRenderer>();
        services.TryAddSingleton<ILegacyWithholdingPdfRenderer>(sp => sp.GetRequiredService<ChromiumWithholdingPdfRenderer>());
        services.AddThemiaETaxWithholdingRendering();
        return services;
    }
}

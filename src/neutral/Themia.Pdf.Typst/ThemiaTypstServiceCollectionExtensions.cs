using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Themia.Pdf.Typst;

/// <summary>Registers <see cref="ITypstPdfRenderer"/>.</summary>
public static class ThemiaTypstServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Typst renderer. Call it only in an app whose image carries the typst binary:
    /// the options are validated at startup, so a missing binary stops the host at boot.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets <see cref="ThemiaTypstOptions"/>; may be omitted when they are bound from configuration.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddThemiaTypst(this IServiceCollection services, Action<ThemiaTypstOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var builder = services.AddOptions<ThemiaTypstOptions>();
        if (configure is not null)
            builder.Configure(configure);
        builder.ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<ThemiaTypstOptions>, ThemiaTypstOptionsValidator>());
        services.TryAddSingleton<ITypstPdfRenderer, TypstPdfRenderer>();
        return services;
    }
}

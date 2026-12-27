using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Themia.ETax.Withholding;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the withholding certificate service.</summary>
public static class ThemiaETaxWithholdingServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="WithholdingCertificateService"/> (scoped) with <paramref name="catalogue"/>. The app registers its own
    /// <see cref="IWithholdingCertificateStore"/> and <see cref="IWithholdingNumberSource"/>, typically scoped to the request's connection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="catalogue">The income-type catalogue new certificates are selected from.</param>
    /// <param name="configureValidation">Optional validation options for new input.</param>
    public static IServiceCollection AddThemiaETaxWithholding(
        this IServiceCollection services, IncomeTypeCatalogue catalogue, Action<WithholdingValidationOptions>? configureValidation = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(catalogue);

        var validation = new WithholdingValidationOptions();
        configureValidation?.Invoke(validation);

        services.TryAddSingleton(catalogue);
        services.TryAddSingleton(validation);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped(CreateService);
        return services;
    }

    /// <summary>
    /// Chooses the template version new certificates are issued under. Call in any order relative to <see cref="AddThemiaETaxWithholding"/>.
    /// <see cref="WithholdingTemplates.TypstVersion"/> also needs <c>AddThemiaTypst</c> and <c>AddThemiaETaxWithholdingRendering</c>: without a
    /// renderer that can print it, resolving <see cref="WithholdingCertificateService"/> throws, so no number is consumed.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Changes the <see cref="WithholdingIssueOptions"/>; it runs now.</param>
    /// <exception cref="InvalidOperationException">The template version is not supported.</exception>
    public static IServiceCollection ConfigureThemiaETaxWithholdingTemplates(
        this IServiceCollection services, Action<WithholdingIssueOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = IssueOptionsOf(services);
        configure(options);
        WithholdingCertificateService.ThrowIfUnsupported(options.TemplateVersion);
        return services;
    }

    // One shared options instance per collection.
    private static WithholdingIssueOptions IssueOptionsOf(IServiceCollection services)
    {
        var existing = services.LastOrDefault(d => d.ServiceType == typeof(WithholdingIssueOptions))?.ImplementationInstance as WithholdingIssueOptions;
        if (existing is not null)
            return existing;

        var created = new WithholdingIssueOptions();
        services.AddSingleton(created);
        return created;
    }

    // Checked here, when the service is resolved: IssueAsync would otherwise consume a number for a certificate nothing can print.
    private static WithholdingCertificateService CreateService(IServiceProvider provider)
    {
        var options = provider.GetService<WithholdingIssueOptions>() ?? new WithholdingIssueOptions();
        var version = options.TemplateVersion;
        var renderer = provider.GetService<WithholdingCertificateRenderer>();
        if (WithholdingTemplates.IsTypst(version) && renderer?.Supports(version) != true)
            throw new InvalidOperationException(
                $"Template version '{version}' cannot be printed: register AddThemiaTypst and AddThemiaETaxWithholdingRendering.");
        if (renderer is not null && !renderer.Supports(version))
            throw new InvalidOperationException(
                $"Template version '{version}' cannot be printed by the registered {nameof(WithholdingCertificateRenderer)}: reference Themia.ETax.Chromium and call AddThemiaETaxWithholdingChromiumRendering(), or configure '{WithholdingTemplates.TypstVersion}'.");

        return new WithholdingCertificateService(
            provider.GetRequiredService<IWithholdingCertificateStore>(),
            provider.GetRequiredService<IWithholdingNumberSource>(),
            provider.GetRequiredService<IncomeTypeCatalogue>(),
            provider.GetRequiredService<WithholdingValidationOptions>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<WithholdingCertificateService>>(),
            options);
    }
}

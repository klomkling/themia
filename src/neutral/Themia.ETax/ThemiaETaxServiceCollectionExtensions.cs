using Microsoft.Extensions.DependencyInjection.Extensions;
using Themia.ETax;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>DI registration for Themia.ETax issuing, sending, and shared template configuration.</summary>
public static class ThemiaETaxServiceCollectionExtensions
{
    /// <summary>
    /// Ensures the shared <see cref="TaxDocumentTemplateOptions"/>, <see cref="ITaxDocumentLogoSource"/>, and default <see cref="ITaxDocumentTemplateCatalog"/>
    /// are registered once per service collection regardless of whether <c>AddThemiaETaxDocuments</c>, <c>AddThemiaETaxTypst</c>, or <c>AddThemiaETaxRendering</c> runs first.
    /// </summary>
    internal static IServiceCollection AddThemiaETaxCoreTemplateServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var templates = TemplateOptionsOf(services);
        services.TryAddSingleton<ITaxDocumentLogoSource>(new OptionsTaxDocumentLogoSource(templates));
        services.TryAddSingleton<ITaxDocumentTemplateCatalog, LegacyTaxDocumentTemplateCatalog>();
        return services;
    }

    /// <summary>
    /// Chooses the template version new documents are issued under. Documents already issued keep the version they were issued under.
    /// Call in any order relative to <see cref="AddThemiaETaxDocuments"/>, <c>AddThemiaETaxTypst</c>, and <c>AddThemiaETaxRendering</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Changes the <see cref="TaxDocumentTemplateOptions"/>.</param>
    /// <exception cref="InvalidOperationException">The template version is not supported.</exception>
    public static IServiceCollection ConfigureThemiaETaxTemplates(
        this IServiceCollection services, Action<TaxDocumentTemplateOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = TemplateOptionsOf(services);
        configure(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.TemplateVersion);    // the catalog may be registered after this call: the service checks the rest when it is built
        return services;
    }

    // One shared options instance per collection, whichever method registers it first.
    private static TaxDocumentTemplateOptions TemplateOptionsOf(IServiceCollection services)
    {
        var existing = services.LastOrDefault(d => d.ServiceType == typeof(TaxDocumentTemplateOptions))?.ImplementationInstance as TaxDocumentTemplateOptions;
        if (existing is not null)
            return existing;

        var created = new TaxDocumentTemplateOptions();
        services.AddSingleton(created);
        return created;
    }

    /// <summary>
    /// Registers issuing and sending: <see cref="TaxDocumentService"/>, <see cref="TaxDocumentSender"/>, shared template options, and their defaults.
    /// Does not register Chromium or <c>Themia.Pdf</c>: pair with <c>AddThemiaETaxTypst()</c> for Typst templates, or reference <c>Themia.ETax.Chromium</c>
    /// and call <c>AddThemiaETaxRendering()</c> for legacy HTML templates (in any order).
    /// The app registers <see cref="ITaxDocumentStore"/>, <see cref="ITaxDocumentNumberSource"/> and <see cref="ITaxDocumentMailer"/>; an
    /// <see cref="ITaxDocumentFailureHandler"/> is optional (the default does nothing beyond the ERROR log). The host adds logging.
    /// The service and the sender are scoped, because the app's store and number source hang off a request or tenant scope: create a scope per run and call <see cref="TaxDocumentSender.RunOnceAsync"/> on a schedule.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures <see cref="TaxDocumentSendOptions"/>; <see cref="TaxDocumentSendOptions.RevenueDepartmentAddress"/> is required.</param>
    /// <param name="configureValidation">Optional validation options (e.g. turn the tax-id checksum off during a rollout).</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddThemiaETaxDocuments(
        this IServiceCollection services,
        Action<TaxDocumentSendOptions> configure,
        Action<TaxDocumentValidationOptions>? configureValidation = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var sendOptions = new TaxDocumentSendOptions();
        configure(sendOptions);
        sendOptions.Validate();
        var validation = new TaxDocumentValidationOptions();
        configureValidation?.Invoke(validation);

        services.AddThemiaETaxCoreTemplateServices();
        services.TryAddSingleton<ITaxDocumentPdfRenderer>(sp =>
            (ITaxDocumentPdfRenderer?)sp.GetService<ILegacyTaxDocumentPdfRenderer>() ?? UnconfiguredTaxDocumentPdfRenderer.Instance);
        services.TryAddSingleton(sendOptions);
        services.TryAddSingleton(validation);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ITaxDocumentFailureHandler, NullTaxDocumentFailureHandler>();
        services.TryAddScoped<TaxDocumentService>();
        services.TryAddScoped<TaxDocumentSender>();
        return services;
    }

    private sealed class NullTaxDocumentFailureHandler : ITaxDocumentFailureHandler
    {
        public Task OnFailedAsync(TaxDocumentFailure failure, CancellationToken ct = default) => Task.CompletedTask;
    }
}

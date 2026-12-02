namespace Themia.ETax;

/// <summary>The catalog of the Handlebars templates "1" to "7": the version configured is the version stored, for every kind.</summary>
public sealed class LegacyTaxDocumentTemplateCatalog : ITaxDocumentTemplateCatalog
{
    /// <inheritdoc />
    public bool IsSupported(string? templateVersion) => TaxDocumentTemplates.IsSupported(templateVersion);

    /// <inheritdoc />
    public string StoredVersionFor(string configuredVersion, TaxDocumentKind kind)
    {
        if (!TaxDocumentTemplates.IsSupported(configuredVersion))
            throw new ArgumentException($"'{configuredVersion}' is not a supported template version.", nameof(configuredVersion));
        if (!Enum.IsDefined(kind))
            throw new ArgumentException($"'{kind}' is not a defined document kind.", nameof(kind));
        return configuredVersion;
    }

    /// <inheritdoc />
    public bool PrintsForm(string storedVersion, TaxDocumentForm form) => true;

    /// <inheritdoc />
    public bool PrintsPaymentMethod(string storedVersion, TaxPaymentMethod method) => TaxDocumentTemplates.PrintsPaymentMethod(storedVersion, method);

    /// <inheritdoc />
    public bool PrintsDiscount(string storedVersion) => TaxDocumentTemplates.PrintsDiscount(storedVersion);

    /// <inheritdoc />
    public bool HasLogoSlot(string storedVersion) => TaxDocumentTemplates.PageSizeOf(storedVersion) is not null;
}

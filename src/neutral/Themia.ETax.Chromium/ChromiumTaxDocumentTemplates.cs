namespace Themia.ETax;

/// <summary>Loads the embedded legacy Handlebars tax-document templates stored in <c>Themia.ETax.Chromium</c>.</summary>
internal static class ChromiumTaxDocumentTemplates
{
    private static readonly Lazy<string> Version1 = new(() => ReadResource("Templates.tax-document.v1.hbs"));
    private static readonly Lazy<string> Version2 = new(() => ReadResource("Templates.tax-document.v2.hbs"));
    private static readonly Lazy<string> Version4 = new(() => ReadResource("Templates.tax-document.v4.hbs"));
    private static readonly Lazy<string> Version6 = new(() => ReadResource("Templates.tax-document.v6.hbs"));
    private static readonly Lazy<string> Abbreviated = new(() => ReadResource("Templates.tax-document.abbreviated.hbs"));

    internal static string GetAbbreviated() => Abbreviated.Value;

    internal static string Get(string templateVersion) => templateVersion switch
    {
        "1" => Version1.Value,
        "2" or "3" => Version2.Value,
        "4" or "5" => Version4.Value,
        "6" or "7" => Version6.Value,
        _ => throw new ArgumentException($"Unknown tax document template version '{templateVersion}'.", nameof(templateVersion)),
    };

    private static string ReadResource(string name)
    {
        using var stream = typeof(ChromiumTaxDocumentTemplates).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Themia.ETax.Chromium: missing embedded resource '{name}'.");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

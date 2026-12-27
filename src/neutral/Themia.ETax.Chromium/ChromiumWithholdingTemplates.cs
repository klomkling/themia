namespace Themia.ETax.Withholding;

/// <summary>Loads the embedded legacy Handlebars withholding-certificate templates stored in <c>Themia.ETax.Chromium</c>.</summary>
internal static class ChromiumWithholdingTemplates
{
    private static readonly Lazy<string> Version1 = new(() => ReadResource("Templates.withholding-certificate.v1.hbs"));
    private static readonly Lazy<string> Version2 = new(() => ReadResource("Templates.withholding-certificate.v2.hbs"));

    internal static string Get(string templateVersion) => templateVersion switch
    {
        "1" => Version1.Value,
        "2" => Version2.Value,
        _ => throw new ArgumentException($"Unknown withholding certificate template version '{templateVersion}'.", nameof(templateVersion)),
    };

    private static string ReadResource(string name)
    {
        using var stream = typeof(ChromiumWithholdingTemplates).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Themia.ETax.Chromium: missing embedded resource '{name}'.");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

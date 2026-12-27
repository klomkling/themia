namespace Themia.ETax.Withholding;

/// <summary>The certificate template versions. A template change ships as a NEW version, never an edit.</summary>
public static class WithholdingTemplates
{
    /// <summary>The default version new certificates are issued under (see <see cref="WithholdingIssueOptions"/>).</summary>
    public const string CurrentVersion = "2";

    /// <summary>The stored id of the Typst certificate (module <c>wht/v1</c>). Only a renderer built with an <c>ITypstPdfRenderer</c> prints it.</summary>
    public const string TypstVersion = "wht/v1";

    /// <summary>
    /// Whether <paramref name="templateVersion"/> is a version this release can still render. Static: <see cref="TypstVersion"/> and legacy versions
    /// answer true even when no corresponding renderer is registered (printing then throws <see cref="InvalidOperationException"/>).
    /// </summary>
    /// <param name="templateVersion">The version stored with a certificate.</param>
    public static bool IsSupported(string? templateVersion) => templateVersion is "1" or "2" or TypstVersion;

    internal static bool IsTypst(string templateVersion) => templateVersion == TypstVersion;
}

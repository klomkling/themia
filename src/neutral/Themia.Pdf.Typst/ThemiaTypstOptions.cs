namespace Themia.Pdf.Typst;

/// <summary>Settings for <see cref="ITypstPdfRenderer"/>. Validated when the host starts.</summary>
public sealed class ThemiaTypstOptions
{
    /// <summary>Path of the pinned typst binary. Must exist at startup.</summary>
    public string ExecutablePath { get; set; } = "";

    /// <summary>The whole <c>typst --version</c> line that must match, for example <c>typst 0.15.1 (9dfd3a08)</c>.</summary>
    public string ExpectedVersion { get; set; } = "";

    /// <summary>Longest a single typst run may take.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Typst is multi-threaded, so a burst of renders is capped.</summary>
    public int MaxConcurrency { get; set; } = 2;

    /// <summary>Largest PDF accepted from typst.</summary>
    public long MaxPdfBytes { get; set; } = 20 * 1024 * 1024;
}

namespace Themia.Pdf.Typst.Spike;

/// <summary>What one render needs: the Typst source, its JSON data and any extra files (a logo), plus the PDF creation time.</summary>
/// <param name="CreationTimestampUtc">Becomes <c>--creation-timestamp</c>; without it Typst stamps the wall clock and no two renders match.</param>
/// <param name="Files">Extra files written next to main.typ, by plain file name. Never a path.</param>
public sealed record TypstDocument(
    string MainSource,
    string DataJson,
    DateTimeOffset CreationTimestampUtc,
    IReadOnlyDictionary<string, byte[]>? Files = null);

/// <summary>The PDF, the exact <c>typst --version</c> line it came from, and how many warnings Typst printed.</summary>
public sealed record TypstRenderResult(byte[] Pdf, string TypstVersion, int WarningCount);

public sealed class TypstOptions
{
    /// <summary>Path of the pinned typst binary.</summary>
    public required string ExecutablePath { get; init; }

    /// <summary>The whole <c>typst --version</c> line that must match, for example <c>typst 0.15.1 (9dfd3a08)</c>.</summary>
    public required string ExpectedVersion { get; init; }

    /// <summary>The only font directory typst may use.</summary>
    public required string FontDirectory { get; init; }

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Typst is multi-threaded, so a burst of renders is capped like <c>PuppeteerPdfRenderer</c>.</summary>
    public int MaxConcurrency { get; init; } = 2;

    public long MaxPdfBytes { get; init; } = 20 * 1024 * 1024;

    /// <summary>How long to wait for the process to be gone after a kill.</summary>
    /// <summary>Harness only: append the raw stderr here. It quotes the document, so production leaves this null and it never reaches an exception or a log.</summary>
    public string? StderrFile { get; init; }

    public TimeSpan KillGrace { get; init; } = TimeSpan.FromSeconds(5);
}

/// <summary>Typst exited non-zero. Carries the exit code and the diagnostic kind only: stderr quotes document data.</summary>
public sealed class TypstCompileException(int exitCode, string kind)
    : Exception($"typst exited with code {exitCode} ({kind}).")
{
    public int ExitCode { get; } = exitCode;

    public string Kind { get; } = kind;
}

public interface ITypstPdfRenderer
{
    Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default);
}

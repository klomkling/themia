namespace Themia.Pdf.Typst;

/// <summary>What one render needs: the Typst source, its JSON data and any extra files (a logo), plus the PDF creation time.</summary>
/// <param name="MainSource">The app's main template.</param>
/// <param name="DataJson">Written as <c>data.json</c>. Dates must already be display strings (Typst has no time zone) and money must be strings, never JSON numbers: Typst parses those as float.</param>
/// <param name="CreationTimestampUtc">
/// Becomes <c>--creation-timestamp</c>; without it Typst stamps the wall clock and no two renders match.
/// On a re-render of an issued document pass its original issue instant, or the bytes differ.
/// </param>
/// <param name="Files">Extra files written next to main.typ, by plain file name. Never a path.</param>
public sealed record TypstDocument(
    string MainSource,
    string DataJson,
    DateTimeOffset CreationTimestampUtc,
    IReadOnlyDictionary<string, byte[]>? Files = null);

/// <summary>The PDF and the fingerprint of everything outside the document that shaped its bytes.</summary>
/// <param name="Pdf">The PDF bytes.</param>
/// <param name="RendererVersion">
/// <c>typst &lt;version line&gt;|fonts &lt;sha256 prefix&gt;|contract &lt;N&gt;</c>. Key stored hash evidence on this: the same value
/// with different bytes means the environment drifted, a changed value means a new evidence record.
/// </param>
public sealed record TypstRenderResult(byte[] Pdf, string RendererVersion);

/// <summary>Typst exited non-zero, or exited zero but printed a diagnostic. Carries the exit code and the diagnostic kind only: stderr quotes document data.</summary>
public sealed class TypstCompileException(int exitCode, string kind)
    : Exception($"typst exited with code {exitCode} ({kind}).")
{
    /// <summary>The typst exit code.</summary>
    public int ExitCode { get; } = exitCode;

    /// <summary><c>error</c>, <c>warning</c> or <c>unknown</c>.</summary>
    public string Kind { get; } = kind;
}

/// <summary>Renders a Typst document to PDF.</summary>
public interface ITypstPdfRenderer
{
    /// <summary>Renders <paramref name="document"/>. Throws <see cref="TypstCompileException"/> on any typst error or warning, <see cref="TimeoutException"/> on timeout.</summary>
    Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default);
}

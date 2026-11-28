using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Themia.Pdf.Typst.Spike;

/// <summary>Renders a Typst document to PDF by running the pinned typst CLI out of process.</summary>
public sealed partial class TypstPdfRenderer : ITypstPdfRenderer, IDisposable
{
    private const string MainFile = "main.typ";
    private const string DataFile = "data.json";
    private const string OutFile = "out.pdf";
    private const string PackageDir = "pkg";
    private const int StderrCapBytes = 16 * 1024;
    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();

    private readonly TypstOptions _options;
    private readonly SemaphoreSlim _gate;
    private readonly SemaphoreSlim _versionLock = new(1, 1);
    private string? _version;

    public TypstPdfRenderer(TypstOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxConcurrency, 1);
        _options = options;
        _gate = new SemaphoreSlim(options.MaxConcurrency, options.MaxConcurrency);
    }

    public void Dispose()
    {
        _gate.Dispose();
        _versionLock.Dispose();
    }

    public async Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ValidateFileNames(document.Files);
        var version = await EnsureVersionAsync(ct).ConfigureAwait(false);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var dir = Directory.CreateTempSubdirectory("themia-typst-");
            try
            {
                return await RenderInAsync(dir.FullName, document, version, ct).ConfigureAwait(false);
            }
            finally
            {
                dir.Delete(recursive: true);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<TypstRenderResult> RenderInAsync(string dir, TypstDocument document, string version, CancellationToken ct)
    {
        await File.WriteAllTextAsync(Path.Combine(dir, MainFile), document.MainSource, ct).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(dir, DataFile), document.DataJson, ct).ConfigureAwait(false);
        foreach (var (name, bytes) in document.Files ?? new Dictionary<string, byte[]>())
            await File.WriteAllBytesAsync(Path.Combine(dir, name), bytes, ct).ConfigureAwait(false);

        var empty = Directory.CreateDirectory(Path.Combine(dir, PackageDir)).FullName;
        var outPath = Path.Combine(dir, OutFile);
        string[] args =
        [
            "compile", Path.Combine(dir, MainFile), outPath,
            "--root", dir,
            "--font-path", _options.FontDirectory,
            "--ignore-system-fonts",
            "--ignore-embedded-fonts",
            "--package-path", empty,
            "--package-cache-path", empty,
            "--creation-timestamp", document.CreationTimestampUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            "--diagnostic-format", "short",
        ];

        var run = await RunAsync(args, dir, ct).ConfigureAwait(false);
        if (run.ExitCode != 0)
            throw new TypstCompileException(run.ExitCode, run.FirstDiagnosticKind);

        var pdf = ReadPdf(outPath);
        return new TypstRenderResult(pdf, version, run.WarningCount);
    }

    private byte[] ReadPdf(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
            throw new InvalidDataException("typst exited 0 but wrote no PDF.");
        if (info.Length > _options.MaxPdfBytes)
            throw new InvalidDataException($"typst wrote a PDF of {info.Length} bytes, over the {_options.MaxPdfBytes} cap.");
        var bytes = File.ReadAllBytes(path);
        if (!bytes.AsSpan().StartsWith(PdfMagic))
            throw new InvalidDataException("typst output does not start with %PDF-.");
        return bytes;
    }

    private async Task<string> EnsureVersionAsync(CancellationToken ct)
    {
        if (_version is { } known)
            return known;
        await _versionLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_version is { } again)
                return again;
            var home = Directory.CreateTempSubdirectory("themia-typst-");
            try
            {
                var run = await RunAsync(["--version"], home.FullName, ct).ConfigureAwait(false);
                var line = run.Stdout.Trim();
                if (run.ExitCode != 0 || !string.Equals(line, _options.ExpectedVersion, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        $"The typst binary is not the pinned build: expected '{_options.ExpectedVersion}', got exit {run.ExitCode} '{line}'.");
                return _version = line;
            }
            finally
            {
                home.Delete(recursive: true);
            }
        }
        finally
        {
            _versionLock.Release();
        }
    }

    private async Task<RunResult> RunAsync(IReadOnlyList<string> args, string dir, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(_options.ExecutablePath)
        {
            WorkingDirectory = dir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        // Nothing of the host's environment reaches typst: it would carry connection strings and API keys, and
        // TYPST_ROOT / TYPST_FONT_PATHS / SOURCE_DATE_EPOCH could undo the isolation flags.
        psi.Environment.Clear();
        psi.Environment["HOME"] = dir;
        psi.Environment["TMPDIR"] = dir;

        using var process = new Process { StartInfo = psi };
        process.Start();
        process.StandardInput.Close();
        var stdout = ReadCappedAsync(process.StandardOutput);
        var stderr = ReadCappedAsync(process.StandardError);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.Timeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await KillAndReapAsync(process, stdout, stderr).ConfigureAwait(false);
            if (ct.IsCancellationRequested)
                throw;
            throw new TimeoutException($"typst did not finish within {_options.Timeout}.");
        }

        var err = await stderr.ConfigureAwait(false);
        var output = await stdout.ConfigureAwait(false);
        if (_options.StderrFile is { } file && err.Length > 0)
            await File.AppendAllTextAsync(file, err, ct).ConfigureAwait(false);
        return new RunResult(process.ExitCode, output, FirstKind(err), CountWarnings(err));
    }

    private async Task KillAndReapAsync(Process process, Task<string> stdout, Task<string> stderr)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Already exited.
        }

        using var grace = new CancellationTokenSource(_options.KillGrace);
        try
        {
            await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
            await Task.WhenAll(stdout, stderr).WaitAsync(_options.KillGrace).ConfigureAwait(false);
        }
        catch (Exception e) when (e is OperationCanceledException or TimeoutException)
        {
            throw new TimeoutException("typst (or a child of it) was still running after the kill.", e);
        }
    }

    // Reads to the end but keeps only the first 16 KB, so a chatty child can neither fill the pipe nor memory.
    private static async Task<string> ReadCappedAsync(StreamReader reader)
    {
        var kept = new StringBuilder();
        var buffer = new char[4096];
        int read;
        while ((read = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            if (kept.Length < StderrCapBytes)
                kept.Append(buffer, 0, Math.Min(read, StderrCapBytes - kept.Length));
        }

        return kept.ToString();
    }

    // The short diagnostic format is "file:line:col: error: message". The message quotes the document, so only the kind is kept.
    private static string FirstKind(string stderr) =>
        DiagnosticRegex().Match(stderr) is { Success: true } m ? m.Groups[1].Value : "unknown";

    private static int CountWarnings(string stderr) =>
        DiagnosticRegex().Matches(stderr).Count(m => m.Groups[1].Value == "warning");

    [GeneratedRegex(@"^[^:\r\n]+:\d+:\d+: (error|warning)\b", RegexOptions.Multiline)]
    private static partial Regex DiagnosticRegex();

    private static void ValidateFileNames(IReadOnlyDictionary<string, byte[]>? files)
    {
        foreach (var name in (IEnumerable<string>?)files?.Keys ?? [])
        {
            if (name is MainFile or DataFile or OutFile
                || name.Length == 0
                || name != Path.GetFileName(name)
                || name.Contains(".."))
                throw new ArgumentException($"'{name}' is not a plain file name that may sit next to main.typ.", nameof(files));
        }
    }

    private sealed record RunResult(int ExitCode, string Stdout, string FirstDiagnosticKind, int WarningCount);
}

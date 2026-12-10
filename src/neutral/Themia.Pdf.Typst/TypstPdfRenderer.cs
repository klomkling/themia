using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Themia.Pdf.Typst;

/// <summary>Renders a Typst document to PDF by running the pinned typst CLI out of process.</summary>
internal sealed partial class TypstPdfRenderer : ITypstPdfRenderer, IDisposable
{
    private const string MainFile = "main.typ";
    private const string DataFile = "data.json";
    private const string OutFile = "out.pdf";
    private const string PackageDir = "pkg";
    private const string FontDir = "fonts";
    private const string ModuleDir = "themia";
    // Bump when the arguments or the root layout change: it is part of RendererVersion.
    private const int Contract = 1;
    private static readonly TimeSpan KillGrace = TimeSpan.FromSeconds(5);
    private const int StderrCapChars = 16 * 1024;
    // Typst's only network use is the package downloader, which a document can reach with a computed import that no
    // source scan sees. A proxy on the discard port refuses the connection at once. It must stay a valid URL:
    // a client may ignore a malformed one and connect directly.
    private const string DeadProxy = "http://127.0.0.1:1";
    private static readonly string[] ProxyVariables = ["HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy"];
    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();

    private readonly ThemiaTypstOptions _options;
    private readonly ILogger<TypstPdfRenderer> _logger;
    private readonly SemaphoreSlim _gate;
    private readonly SemaphoreSlim _versionLock = new(1, 1);
    private string? _version;

    public TypstPdfRenderer(IOptions<ThemiaTypstOptions> options, ILogger<TypstPdfRenderer> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _logger = logger;
        _gate = new SemaphoreSlim(_options.MaxConcurrency, _options.MaxConcurrency);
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
                DeleteQuietly(dir);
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
        var fonts = Directory.CreateDirectory(Path.Combine(dir, FontDir)).FullName;
        foreach (var (name, bytes) in TypstFonts.All)
            await File.WriteAllBytesAsync(Path.Combine(fonts, name), bytes, ct).ConfigureAwait(false);
        foreach (var (path, bytes) in TypstModules.All)
        {
            var target = Path.Combine(dir, ModuleDir, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await File.WriteAllBytesAsync(target, bytes, ct).ConfigureAwait(false);
        }
        var outPath = Path.Combine(dir, OutFile);
        string[] args =
        [
            "compile", Path.Combine(dir, MainFile), outPath,
            "--root", dir,
            "--font-path", fonts,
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

        // Templates are fixed, so a warning is environment drift (a missing font prints one and still writes a PDF
        // without the glyphs). Failing here keeps such a PDF from becoming stored hash evidence.
        // A clean run prints nothing, so any stderr at all counts: a warning without a source span has no
        // "file:line:col:" prefix and would slip past the diagnostic regex.
        if (run.HasStderr)
            throw new TypstCompileException(run.ExitCode, run.FirstDiagnosticKind == "unknown" ? "warning" : run.FirstDiagnosticKind);

        var pdf = ReadPdf(outPath);
        return new TypstRenderResult(pdf, $"{version}|fonts {TypstFonts.HashPrefix}|contract {Contract}");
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
                DeleteQuietly(home);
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
        foreach (var name in ProxyVariables)
            psi.Environment[name] = DeadProxy;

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
            var reaped = await KillAndReapAsync(process, stdout, stderr).ConfigureAwait(false);
            // The caller's cancellation wins over a stuck process: it must not be masked by a TimeoutException.
            if (ct.IsCancellationRequested)
                throw;
            throw new TimeoutException(reaped
                ? $"typst did not finish within {_options.Timeout}."
                : $"typst did not finish within {_options.Timeout} and was still running after the kill.");
        }

        // A grandchild holding a pipe open must not hang the call while it holds a concurrency slot.
        var err = await stderr.WaitAsync(KillGrace).ConfigureAwait(false);
        var output = await stdout.WaitAsync(KillGrace).ConfigureAwait(false);
        return new RunResult(process.ExitCode, output, FirstKind(err), !string.IsNullOrWhiteSpace(err));
    }

    // Returns false when typst, or a child of it, is still running after the grace period.
    private async Task<bool> KillAndReapAsync(Process process, Task<string> stdout, Task<string> stderr)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Already exited.
        }
        catch (Exception e) when (e is AggregateException or System.ComponentModel.Win32Exception)
        {
            // Part of the tree could not be killed: still try to reap, so the original cancel or timeout is reported.
            _logger.LogWarning(e, "Could not kill the whole typst process tree.");
        }

        using var grace = new CancellationTokenSource(KillGrace);
        try
        {
            await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
            await Task.WhenAll(stdout, stderr).WaitAsync(KillGrace).ConfigureAwait(false);
            return true;
        }
        catch (Exception e) when (e is OperationCanceledException or TimeoutException)
        {
            _logger.LogWarning("typst (or a child of it) was still running {Grace} after the kill.", KillGrace);
            return false;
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
            if (kept.Length < StderrCapChars)
                kept.Append(buffer, 0, Math.Min(read, StderrCapChars - kept.Length));
        }

        return kept.ToString();
    }

    // The short diagnostic format is "file:line:col: error: message". The message quotes the document, so only the kind is kept.
    private static string FirstKind(string stderr) =>
        DiagnosticRegex().Match(stderr) is { Success: true } m ? m.Groups[1].Value : "unknown";

    // A failed delete must not replace the render's own exception; a leaked temp dir is logged instead.
    private void DeleteQuietly(DirectoryInfo dir)
    {
        try
        {
            dir.Delete(recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(e, "Could not delete the typst temp directory {Directory}.", dir.FullName);
        }
    }

    [GeneratedRegex(@"^(?:[^:\r\n]+:\d+:\d+: )?(error|warning)\b", RegexOptions.Multiline)]
    private static partial Regex DiagnosticRegex();

    // Case-insensitive: on a case-insensitive file system MAIN.TYP would overwrite main.typ.
    private static bool IsReserved(string name) =>
        new[] { MainFile, DataFile, OutFile, PackageDir, FontDir, ModuleDir }
            .Any(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase));

    private static void ValidateFileNames(IReadOnlyDictionary<string, byte[]>? files)
    {
        foreach (var name in (IEnumerable<string>?)files?.Keys ?? [])
        {
            if (IsReserved(name)
                || name.Length == 0
                || name is "." or ".."
                || name != Path.GetFileName(name)
                || name.Contains(".."))
                throw new ArgumentException($"'{name}' is not a plain file name that may sit next to main.typ.", nameof(files));
        }
    }

    private sealed record RunResult(int ExitCode, string Stdout, string FirstDiagnosticKind, bool HasStderr);
}

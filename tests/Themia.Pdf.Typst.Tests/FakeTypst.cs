using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace Themia.Pdf.Typst.Tests;

/// <summary>A shell script standing in for typst, so the process handling is tested without the real binary.</summary>
internal sealed class FakeTypst : IDisposable
{
    public const string Version = "typst 0.15.1 (fake)";
    private const string MinimalPdf = "%PDF-1.7\n%fake\n";

    private readonly DirectoryInfo _home = Directory.CreateTempSubdirectory("fake-typst-");

    public string Script => Path.Combine(_home.FullName, "typst");

    /// <summary>Where the script records what it saw: argv, env, its own pid and its grandchild's pid.</summary>
    public string Log => Path.Combine(_home.FullName, "log");

    public static FakeTypst Writing(string body) => new FakeTypst().WithBody(body);

    public static FakeTypst Succeeding() => Writing($"printf '%s' '{MinimalPdf}' > \"$out\"");

    public FakeTypst WithBody(string compileBody)
    {
        // $1 = compile, $2 = main.typ, $3 = out.pdf. The log lives outside the render's own temp dir so it survives cleanup.
        File.WriteAllText(Script, $$"""
            #!/bin/sh
            if [ "$1" = "--version" ]; then echo "{{Version}}"; exit 0; fi
            out="$3"
            log="{{Log}}"
            echo "pid=$$" >> "$log"
            prev=""
            for a in "$@"; do
              echo "arg=$a" >> "$log"
              if [ "$prev" = "--font-path" ]; then ls "$a" | sed 's/^/font=/' >> "$log"; fi
              prev="$a"
            done
            /usr/bin/env | sed 's/^/env=/' >> "$log"
            {{compileBody}}
            """);
        File.SetUnixFileMode(Script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return this;
    }

    public ThemiaTypstOptions Options(TimeSpan? timeout = null, int concurrency = 2) => new()
    {
        ExecutablePath = Script,
        ExpectedVersion = Version,
        Timeout = timeout ?? TimeSpan.FromSeconds(10),
        MaxConcurrency = concurrency,
    };

    public static TypstPdfRenderer Renderer(ThemiaTypstOptions options) =>
        new(Microsoft.Extensions.Options.Options.Create(options), NullLogger<TypstPdfRenderer>.Instance);

    public IReadOnlyList<string> Lines(string prefix) =>
        File.Exists(Log)
            ? File.ReadAllLines(Log).Where(l => l.StartsWith(prefix, StringComparison.Ordinal)).Select(l => l[prefix.Length..]).ToList()
            : [];

    public static bool IsAlive(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public void Dispose() => _home.Delete(recursive: true);
}

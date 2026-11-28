using Themia.Pdf.Typst.Spike;

namespace Themia.Pdf.Typst.Spike.Tests;

public sealed class TypstPdfRendererTests
{
    private static readonly DateTimeOffset Issued = new(2026, 10, 14, 0, 0, 0, TimeSpan.Zero);

    private static TypstDocument Doc(IReadOnlyDictionary<string, byte[]>? files = null) =>
        new("#let x = 1", """{"name":"x"}""", Issued, files);

    private static string[] TempDirsWithPrefix() =>
        Directory.GetDirectories(Path.GetTempPath(), "themia-typst-*");

    [Fact]
    public async Task RenderAsync_ShouldReturnPdfAndPinnedVersion_WhenTypstSucceeds()
    {
        using var fake = FakeTypst.Succeeding();
        using var renderer = new TypstPdfRenderer(fake.Options());

        var result = await renderer.RenderAsync(Doc());

        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(result.Pdf));
        Assert.Equal(FakeTypst.Version, result.TypstVersion);
    }

    [Fact]
    public async Task RenderAsync_ShouldPassIsolationFlagsAndCreationTimestamp_AsSeparateArguments()
    {
        using var fake = FakeTypst.Succeeding();
        using var renderer = new TypstPdfRenderer(fake.Options());

        await renderer.RenderAsync(Doc());

        var args = fake.Lines("arg=");
        Assert.Contains("--ignore-system-fonts", args);
        Assert.Contains("--ignore-embedded-fonts", args);
        Assert.Equal(Issued.ToUnixTimeSeconds().ToString(), args[args.ToList().IndexOf("--creation-timestamp") + 1]);
        Assert.Equal("short", args[args.ToList().IndexOf("--diagnostic-format") + 1]);
        var root = args[args.ToList().IndexOf("--root") + 1];
        Assert.StartsWith(root, args[args.ToList().IndexOf("--package-path") + 1]);
        Assert.Equal(args[args.ToList().IndexOf("--package-path") + 1], args[args.ToList().IndexOf("--package-cache-path") + 1]);
    }

    [Fact]
    public async Task RenderAsync_ShouldNotPassTheHostEnvironment_ToTypst()
    {
        const string sentinel = "THEMIA_TYPST_SPIKE_SENTINEL";
        Environment.SetEnvironmentVariable(sentinel, "leak");
        try
        {
            using var fake = FakeTypst.Succeeding();
            using var renderer = new TypstPdfRenderer(fake.Options());

            await renderer.RenderAsync(Doc());

            var env = fake.Lines("env=");
            Assert.DoesNotContain(env, e => e.StartsWith(sentinel, StringComparison.Ordinal));
            Assert.Contains(env, e => e.StartsWith("HOME=", StringComparison.Ordinal));
            Assert.Contains(env, e => e.StartsWith("TMPDIR=", StringComparison.Ordinal));
        }
        finally
        {
            Environment.SetEnvironmentVariable(sentinel, null);
        }
    }

    [Fact]
    public async Task RenderAsync_ShouldThrowCompileExceptionWithKindOnly_WhenTypstFails()
    {
        using var fake = FakeTypst.Writing("echo 'main.typ:3:5: error: unknown variable: SECRET-BUYER-NAME' >&2; exit 1");
        using var renderer = new TypstPdfRenderer(fake.Options());

        var ex = await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Doc()));

        Assert.Equal(1, ex.ExitCode);
        Assert.Equal("error", ex.Kind);
        Assert.DoesNotContain("SECRET-BUYER-NAME", ex.Message);
        Assert.Empty(ex.Data);
    }

    [Fact]
    public async Task RenderAsync_ShouldCountWarnings_WhenTypstSucceedsWithWarnings()
    {
        using var fake = FakeTypst.Writing("echo 'main.typ:1:1: warning: unknown font family: x' >&2; printf '%%PDF-1.7\\n' > \"$out\"");
        using var renderer = new TypstPdfRenderer(fake.Options());

        var result = await renderer.RenderAsync(Doc());

        Assert.Equal(1, result.WarningCount);
    }

    [Theory]
    [InlineData("exit 0", "wrote no PDF")]
    [InlineData("printf 'not a pdf' > \"$out\"", "does not start with %PDF-")]
    public async Task RenderAsync_ShouldRejectOutput_WhenItIsNotAPdf(string body, string expected)
    {
        using var fake = FakeTypst.Writing(body);
        using var renderer = new TypstPdfRenderer(fake.Options());

        var ex = await Assert.ThrowsAsync<InvalidDataException>(() => renderer.RenderAsync(Doc()));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public async Task RenderAsync_ShouldKillWholeProcessTreeAndRemoveTempDir_WhenItTimesOut()
    {
        var before = TempDirsWithPrefix();
        using var fake = FakeTypst.Writing("/bin/sleep 60 &\necho \"child=$!\" >> \"$log\"\nwait");
        using var renderer = new TypstPdfRenderer(fake.Options(timeout: TimeSpan.FromSeconds(1)));

        await Assert.ThrowsAsync<TimeoutException>(() => renderer.RenderAsync(Doc()));

        AssertTreeGoneAndDirsRemoved(fake, before);
    }

    [Fact]
    public async Task RenderAsync_ShouldKillWholeProcessTreeAndRemoveTempDir_WhenCancelled()
    {
        var before = TempDirsWithPrefix();
        using var fake = FakeTypst.Writing("/bin/sleep 60 &\necho \"child=$!\" >> \"$log\"\nwait");
        using var renderer = new TypstPdfRenderer(fake.Options());
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => renderer.RenderAsync(Doc(), cts.Token));

        AssertTreeGoneAndDirsRemoved(fake, before);
    }

    [Fact]
    public async Task RenderAsync_ShouldRemoveTempDir_WhenTypstFails()
    {
        var before = TempDirsWithPrefix();
        using var fake = FakeTypst.Writing("exit 2");
        using var renderer = new TypstPdfRenderer(fake.Options());

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Doc()));

        Assert.Empty(TempDirsWithPrefix().Except(before));
    }

    [Fact]
    public async Task RenderAsync_ShouldFail_WhenTheBinaryIsNotThePinnedVersion()
    {
        using var fake = FakeTypst.Succeeding();
        var options = fake.Options();
        using var renderer = new TypstPdfRenderer(new TypstOptions
        {
            ExecutablePath = options.ExecutablePath,
            ExpectedVersion = "typst 0.15.2 (other)",
            FontDirectory = options.FontDirectory,
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderAsync(Doc()));
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("sub/dir.png")]
    [InlineData("main.typ")]
    [InlineData("data.json")]
    public async Task RenderAsync_ShouldRejectFileNames_ThatAreNotPlainNames(string name)
    {
        using var fake = FakeTypst.Succeeding();
        using var renderer = new TypstPdfRenderer(fake.Options());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            renderer.RenderAsync(Doc(new Dictionary<string, byte[]> { [name] = [1] })));
    }

    [Fact]
    public async Task RenderAsync_ShouldRunOneAtATime_WhenMaxConcurrencyIsOne()
    {
        using var fake = FakeTypst.Writing("echo \"start=$(date +%s%N)\" >> \"$log\"; /bin/sleep 1; echo \"end=$(date +%s%N)\" >> \"$log\"; printf '%%PDF-1.7\\n' > \"$out\"");
        using var renderer = new TypstPdfRenderer(fake.Options(concurrency: 1));

        await Task.WhenAll(renderer.RenderAsync(Doc()), renderer.RenderAsync(Doc()));

        var starts = fake.Lines("start=").Select(long.Parse).Order().ToArray();
        var ends = fake.Lines("end=").Select(long.Parse).Order().ToArray();
        Assert.True(starts[1] >= ends[0], "the second render started before the first one ended");
    }

    private static void AssertTreeGoneAndDirsRemoved(FakeTypst fake, string[] before)
    {
        var pid = int.Parse(fake.Lines("pid=").First());
        var child = int.Parse(fake.Lines("child=").First());
        Assert.False(FakeTypst.IsAlive(pid), "the typst process is still alive");
        Assert.False(FakeTypst.IsAlive(child), "the grandchild is still alive");
        Assert.Empty(TempDirsWithPrefix().Except(before));
    }
}

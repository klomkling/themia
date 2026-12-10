namespace Themia.Pdf.Typst.Tests;

public sealed class TypstPdfRendererTests
{
    private static readonly DateTimeOffset Issued = new(2026, 10, 14, 0, 0, 0, TimeSpan.Zero);

    private static TypstDocument Doc(IReadOnlyDictionary<string, byte[]>? files = null) =>
        new("#let x = 1", """{"name":"x"}""", Issued, files);

    // The render's own root, as the fake recorded it: checking this one path (not a scan of the shared temp
    // dir) keeps the test stable when both target frameworks run at once.
    private static void AssertRootRemoved(FakeTypst fake)
    {
        var args = fake.Lines("arg=");
        Assert.False(Directory.Exists(args[args.ToList().IndexOf("--root") + 1]), "the render's temp dir was left behind");
    }

    [Fact]
    public async Task RenderAsync_ShouldReturnPdfAndPinnedVersion_WhenTypstSucceeds()
    {
        using var fake = FakeTypst.Succeeding();
        using var renderer = FakeTypst.Renderer(fake.Options());

        var result = await renderer.RenderAsync(Doc());

        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(result.Pdf));
        Assert.StartsWith(FakeTypst.Version + "|fonts ", result.RendererVersion);
        Assert.EndsWith("|contract 1", result.RendererVersion);
    }

    [Fact]
    public async Task RenderAsync_ShouldPassIsolationFlagsAndCreationTimestamp_AsSeparateArguments()
    {
        using var fake = FakeTypst.Succeeding();
        using var renderer = FakeTypst.Renderer(fake.Options());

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
    public async Task RenderAsync_ShouldPointTypstAtADeadProxy_SoItCannotDownloadPackages()
    {
        var previous = Environment.GetEnvironmentVariable("NO_PROXY");
        Environment.SetEnvironmentVariable("NO_PROXY", "*");
        try
        {
            using var fake = FakeTypst.Succeeding();
            using var renderer = FakeTypst.Renderer(fake.Options());

            await renderer.RenderAsync(new TypstDocument("#let x = 1", "{}", DateTimeOffset.UnixEpoch));

            var env = fake.Lines("env=");
            foreach (var name in (string[])["HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy"])
                Assert.Contains($"{name}=http://127.0.0.1:1", env);
            Assert.DoesNotContain(env, e => e.StartsWith("NO_PROXY=", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Environment.SetEnvironmentVariable("NO_PROXY", previous);
        }
    }

    [Fact]
    public async Task RenderAsync_ShouldNotPassTheHostEnvironment_ToTypst()
    {
        const string sentinel = "THEMIA_TYPST_SENTINEL";
        Environment.SetEnvironmentVariable(sentinel, "leak");
        try
        {
            using var fake = FakeTypst.Succeeding();
            using var renderer = FakeTypst.Renderer(fake.Options());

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
        using var renderer = FakeTypst.Renderer(fake.Options());

        var ex = await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Doc()));

        Assert.Equal(1, ex.ExitCode);
        Assert.Equal("error", ex.Kind);
        Assert.DoesNotContain("SECRET-BUYER-NAME", ex.Message);
        Assert.Empty(ex.Data);
    }

    [Fact]
    public async Task RenderAsync_ShouldThrowWarningKind_WhenTypstSucceedsWithWarnings()
    {
        using var fake = FakeTypst.Writing("echo 'main.typ:1:1: warning: unknown font family: x' >&2; printf '%%PDF-1.7\\n' > \"$out\"");
        using var renderer = FakeTypst.Renderer(fake.Options());

        var ex = await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Doc()));

        Assert.Equal("warning", ex.Kind);
        Assert.DoesNotContain("unknown font family", ex.Message);
    }

    [Fact]
    public async Task RenderAsync_ShouldThrow_WhenTypstWarnsWithoutASourceSpan()
    {
        using var fake = FakeTypst.Writing("echo 'warning: something detached' >&2; printf '%%PDF-1.7\\n' > \"$out\"");
        using var renderer = FakeTypst.Renderer(fake.Options());

        var ex = await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Doc()));

        Assert.Equal("warning", ex.Kind);
    }

    [Theory]
    [InlineData("exit 0", "wrote no PDF")]
    [InlineData("printf 'not a pdf' > \"$out\"", "does not start with %PDF-")]
    public async Task RenderAsync_ShouldRejectOutput_WhenItIsNotAPdf(string body, string expected)
    {
        using var fake = FakeTypst.Writing(body);
        using var renderer = FakeTypst.Renderer(fake.Options());

        var ex = await Assert.ThrowsAsync<InvalidDataException>(() => renderer.RenderAsync(Doc()));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public async Task RenderAsync_ShouldKillWholeProcessTreeAndRemoveTempDir_WhenItTimesOut()
    {
        using var fake = FakeTypst.Writing("/bin/sleep 60 &\necho \"child=$!\" >> \"$log\"\nwait");
        using var renderer = FakeTypst.Renderer(fake.Options(timeout: TimeSpan.FromSeconds(5)));

        await Assert.ThrowsAsync<TimeoutException>(() => renderer.RenderAsync(Doc()));

        AssertTreeGoneAndDirRemoved(fake);
    }

    [Fact]
    public async Task RenderAsync_ShouldKillWholeProcessTreeAndRemoveTempDir_WhenCancelled()
    {
        using var fake = FakeTypst.Writing("/bin/sleep 60 &\necho \"child=$!\" >> \"$log\"\nwait");
        using var renderer = FakeTypst.Renderer(fake.Options());
        using var cts = new CancellationTokenSource();

        var render = renderer.RenderAsync(Doc(), cts.Token);
        // Cancel only once the script has started its grandchild, or the kill has nothing to assert on under load.
        await WaitForChildAsync(fake);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => render);

        AssertTreeGoneAndDirRemoved(fake);
    }

    [Fact]
    public async Task RenderAsync_ShouldRemoveTempDir_WhenTypstFails()
    {
        using var fake = FakeTypst.Writing("exit 2");
        using var renderer = FakeTypst.Renderer(fake.Options());

        await Assert.ThrowsAsync<TypstCompileException>(() => renderer.RenderAsync(Doc()));

        AssertRootRemoved(fake);
    }

    [Fact]
    public async Task RenderAsync_ShouldFail_WhenTheBinaryIsNotThePinnedVersion()
    {
        using var fake = FakeTypst.Succeeding();
        var options = fake.Options();
        options.ExpectedVersion = "typst 0.15.2 (other)";
        using var renderer = FakeTypst.Renderer(options);

        await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderAsync(Doc()));
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("sub/dir.png")]
    [InlineData("main.typ")]
    [InlineData("data.json")]
    [InlineData("pkg")]
    [InlineData("themia")]
    [InlineData("fonts")]
    [InlineData("MAIN.TYP")]
    [InlineData(".")]
    public async Task RenderAsync_ShouldRejectFileNames_ThatAreNotPlainNames(string name)
    {
        using var fake = FakeTypst.Succeeding();
        using var renderer = FakeTypst.Renderer(fake.Options());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            renderer.RenderAsync(Doc(new Dictionary<string, byte[]> { [name] = [1] })));
    }

    [Fact]
    public async Task RenderAsync_ShouldWriteTheBundledFontsIntoThePerRenderDirectory()
    {
        using var fake = FakeTypst.Succeeding();
        using var renderer = FakeTypst.Renderer(fake.Options());

        await renderer.RenderAsync(Doc());

        var args = fake.Lines("arg=");
        var root = args[args.ToList().IndexOf("--root") + 1];
        Assert.StartsWith(root, args[args.ToList().IndexOf("--font-path") + 1]);
        Assert.Equal(["Sarabun-Bold.ttf", "Sarabun-Regular.ttf"], fake.Lines("font=").Order());
    }

    [Fact]
    public async Task RenderAsync_ShouldRunOneAtATime_WhenMaxConcurrencyIsOne()
    {
        using var fake = FakeTypst.Writing("echo \"start=$(date +%s%N)\" >> \"$log\"; /bin/sleep 1; echo \"end=$(date +%s%N)\" >> \"$log\"; printf '%%PDF-1.7\\n' > \"$out\"");
        using var renderer = FakeTypst.Renderer(fake.Options(concurrency: 1));

        await Task.WhenAll(renderer.RenderAsync(Doc()), renderer.RenderAsync(Doc()));

        var starts = fake.Lines("start=").Select(long.Parse).Order().ToArray();
        var ends = fake.Lines("end=").Select(long.Parse).Order().ToArray();
        Assert.True(starts[1] >= ends[0], "the second render started before the first one ended");
    }

    private static async Task WaitForChildAsync(FakeTypst fake)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (fake.Lines("child=").Count == 0 && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        Assert.NotEmpty(fake.Lines("child="));
    }

    private static void AssertTreeGoneAndDirRemoved(FakeTypst fake)
    {
        var pid = int.Parse(fake.Lines("pid=").First());
        var child = int.Parse(fake.Lines("child=").First());
        Assert.False(FakeTypst.IsAlive(pid), "the typst process is still alive");
        Assert.False(FakeTypst.IsAlive(child), "the grandchild is still alive");
        AssertRootRemoved(fake);
    }
}

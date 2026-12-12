using PuppeteerSharp;
using Themia.Pdf;

namespace Themia.ETax.IntegrationTests;

/// <summary>
/// Resolves one Chromium for every test class in this assembly. Test classes run in parallel, and each one that
/// asked <see cref="BrowserFetcher"/> (directly, or through a renderer left without an executable path) for a
/// download wrote the same <c>chrome-*.zip</c> in the same directory: an <see cref="IOException"/> "being used by
/// another process". Here the download happens once, behind a lazy, and every caller gets the same path. The
/// nightly workflow installs Chromium itself (<c>eng/fetch-chrome.sh</c>) and exports the path, which wins; with
/// the variable unset a local run downloads on first use.
/// </summary>
internal static class ChromiumPath
{
    internal const string EnvironmentVariable = "PUPPETEER_EXECUTABLE_PATH";

    private static readonly Lazy<string> Shared = new(Download);

    /// <summary>The Chromium executable every test should launch.</summary>
    internal static string Resolve()
    {
        var path = Environment.GetEnvironmentVariable(EnvironmentVariable);
        return string.IsNullOrWhiteSpace(path) ? Shared.Value : path;
    }

    internal static void Apply(ThemiaPdfOptions options) => options.ExecutablePath = Resolve();

    private static string Download() =>
        new BrowserFetcher().DownloadAsync().GetAwaiter().GetResult().GetExecutablePath();
}

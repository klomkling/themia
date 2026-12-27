using System.Text.Json;
using Xunit;

namespace Themia.ETax.Tests;

/// <summary>
/// Walks the transitive dependency graph in the compiled <c>*.deps.json</c> for the current TFM and verifies that
/// none of the Typst-capable tax/PDF packages pull <c>Themia.Pdf</c>, <c>Themia.ETax.Chromium</c>, <c>PuppeteerSharp</c>,
/// or <c>Handlebars.Net</c>.
/// </summary>
public sealed class DependencyIsolationTests
{
    private static readonly string[] Forbidden =
    [
        "Themia.Pdf",
        "Themia.ETax.Chromium",
        "PuppeteerSharp",
        "Handlebars.Net",
    ];

    [Theory]
    [InlineData("Themia.ETax")]
    [InlineData("Themia.ETax.Typst")]
    [InlineData("Themia.ETax.Withholding")]
    [InlineData("Themia.Pdf.Typst")]
    public void TargetLibrary_ShouldHaveZeroLegacyPdfOrHandlebarsDependencies(string rootPackage)
    {
        var depsPath = Path.Combine(AppContext.BaseDirectory, "Themia.ETax.Tests.deps.json");
        Assert.True(File.Exists(depsPath), $"Missing {depsPath}");

        using var doc = JsonDocument.Parse(File.ReadAllText(depsPath));
        var targets = doc.RootElement.GetProperty("targets");
        var firstTarget = targets.EnumerateObject().Single().Value;

        var graph = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var lib in firstTarget.EnumerateObject())
        {
            var name = lib.Name.Split('/')[0];
            var deps = new List<string>();
            if (lib.Value.TryGetProperty("dependencies", out var d))
            {
                foreach (var dep in d.EnumerateObject())
                    deps.Add(dep.Name);
            }

            graph[name] = deps;
        }

        Assert.True(graph.ContainsKey(rootPackage), $"Package '{rootPackage}' not found in {depsPath}");

        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        queue.Enqueue(rootPackage);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!visited.Add(current) || !graph.TryGetValue(current, out var deps))
                continue;
            foreach (var dep in deps)
            {
                Assert.False(
                    Forbidden.Contains(dep, StringComparer.OrdinalIgnoreCase),
                    $"{rootPackage} transitively depends on forbidden package '{dep}' via '{current}'.");
                queue.Enqueue(dep);
            }
        }
    }
}

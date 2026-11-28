using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Themia.ETax;
using Themia.Pdf;

namespace Themia.Pdf.Typst.Spike;

/// <summary>Times one engine over N renders of a case. Boundary for both: TaxDocumentSnapshot in, final PDF bytes out.</summary>
internal static class Bench
{
    public static async Task<int> RunAsync(string engine, string caseName, int runs, int parallel, string outDir)
    {
        var snapshot = Cases.Get(caseName);
        Func<Task<byte[]>> render;
        IDisposable? owner = null;
        if (engine == "typst")
        {
            var typst = new TypstPdfRenderer(new TypstOptions
            {
                ExecutablePath = Env("TYPST_PATH"),
                ExpectedVersion = Env("TYPST_VERSION"),
                FontDirectory = Path.Combine(AppContext.BaseDirectory, "fonts"),
                MaxConcurrency = Math.Max(parallel, 1),
            });
            owner = typst;
            render = async () => (await typst.RenderAsync(TaxInvoiceTypst.Build(snapshot))).Pdf;
        }
        else
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddThemiaPdf(o =>
            {
                o.ExecutablePath = Env("CHROMIUM_PATH");
                o.DisableAutoDownload = true;
                o.MaxConcurrency = Math.Max(parallel, 1);
            });
            var provider = services.BuildServiceProvider();
            owner = provider;
            var documents = new TaxDocumentRenderer(provider.GetRequiredService<IVersionedPdfRenderer>());
            render = async () => (await documents.RenderAsync(snapshot, "6", TaxDocumentMarker.Original)).Pdf;
        }

        using (owner)
        {
            var sw = Stopwatch.StartNew();
            var first = await render();
            var coldMs = sw.Elapsed.TotalMilliseconds;
            var hashes = new HashSet<string> { Hex(first) };

            var samples = new double[runs];
            var wall = Stopwatch.StartNew();
            for (var i = 0; i < runs; i += parallel)
            {
                var batch = Enumerable.Range(i, Math.Min(parallel, runs - i)).Select(async n =>
                {
                    var t = Stopwatch.StartNew();
                    var pdf = await render();
                    samples[n] = t.Elapsed.TotalMilliseconds;
                    lock (hashes) hashes.Add(Hex(pdf));
                });
                await Task.WhenAll(batch);
            }

            var wallMs = wall.Elapsed.TotalMilliseconds;
            Directory.CreateDirectory(outDir);
            await File.WriteAllBytesAsync(Path.Combine(outDir, $"{engine}-{caseName}.pdf"), first);
            await File.WriteAllLinesAsync(Path.Combine(outDir, $"{engine}-{caseName}-p{parallel}.csv"), samples.Select(s => s.ToString("F1")));
            var sorted = samples.OrderBy(s => s).ToArray();
            Console.WriteLine($"{engine} {caseName} runs={runs} parallel={parallel} cold={coldMs:F0}ms p50={Pct(sorted, .5):F0} p95={Pct(sorted, .95):F0} max={sorted[^1]:F0} wall={wallMs:F0}ms distinctHashes={hashes.Count} bytes={first.Length} sha={Hex(first)[..16]} peakCgroup={CgroupPeakMb()}MB");
        }

        return 0;
    }

    private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Set {name}.");
    private static string Hex(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    private static double Pct(double[] sorted, double p) => sorted[Math.Min(sorted.Length - 1, (int)Math.Ceiling(p * sorted.Length) - 1)];

    private static string CgroupPeakMb() =>
        File.Exists("/sys/fs/cgroup/memory.peak") ? (long.Parse(File.ReadAllText("/sys/fs/cgroup/memory.peak").Trim()) / 1048576).ToString() : "n/a";
}

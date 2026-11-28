using Themia.ETax;
using Themia.Pdf.Typst.Spike;

// Spike harness. Usage:
//   typst <case|all> <outDir>        render with the pinned typst CLI (env: TYPST_PATH, TYPST_VERSION)
var command = args.ElementAtOrDefault(0);
var which = args.ElementAtOrDefault(1) ?? "all";
var outDir = args.ElementAtOrDefault(2) ?? ".";
Directory.CreateDirectory(outDir);
var cases = which == "all" ? Cases.Names : [which];

switch (command)
{
    case "typst":
        using (var renderer = new TypstPdfRenderer(new TypstOptions
        {
            ExecutablePath = Environment.GetEnvironmentVariable("TYPST_PATH") ?? throw new InvalidOperationException("Set TYPST_PATH."),
            ExpectedVersion = Environment.GetEnvironmentVariable("TYPST_VERSION") ?? throw new InvalidOperationException("Set TYPST_VERSION."),
            FontDirectory = Path.Combine(AppContext.BaseDirectory, "fonts"),
            StderrFile = Path.Combine(outDir, "typst-stderr.log"),
        }))
        {
            foreach (var name in cases)
            {
                var result = await renderer.RenderAsync(TaxInvoiceTypst.Build(Cases.Get(name)));
                var file = Path.Combine(outDir, $"typst-{name}.pdf");
                await File.WriteAllBytesAsync(file, result.Pdf);
                Console.WriteLine($"{name}: {result.Pdf.Length} bytes, {result.WarningCount} warning(s), {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(result.Pdf))[..16].ToLowerInvariant()}");
            }
        }

        return 0;
    case "bench":
        // bench <typst|chromium> <case> <outDir> [runs] [parallel]
        return await Bench.RunAsync(args[1], args[2], int.Parse(args.ElementAtOrDefault(4) ?? "200"), int.Parse(args.ElementAtOrDefault(5) ?? "1"), args[3]);
    case "dump":
        // main.typ + data.json for one case, so the template can be iterated on with the typst CLI by hand.
        var doc = TaxInvoiceTypst.Build(Cases.Get(which));
        await File.WriteAllTextAsync(Path.Combine(outDir, "main.typ"), doc.MainSource);
        await File.WriteAllTextAsync(Path.Combine(outDir, "data.json"), doc.DataJson);
        return 0;
    default:
        Console.Error.WriteLine("usage: typst <case|all> <outDir>");
        return 2;
}

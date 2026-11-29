namespace Themia.Pdf.Typst;

/// <summary>The embedded shared Typst modules, written into every render's root as <c>themia/&lt;name&gt;/v&lt;N&gt;/&lt;file&gt;</c>.</summary>
internal static class TypstModules
{
    private const string Prefix = "modules/";

    private static readonly Lazy<IReadOnlyList<(string Path, byte[] Bytes)>> Files = new(Load);

    /// <summary>Every module file with its path relative to the render's <c>themia</c> directory, ordered by path.</summary>
    public static IReadOnlyList<(string Path, byte[] Bytes)> All => Files.Value;

    private static List<(string, byte[])> Load()
    {
        var assembly = typeof(TypstModules).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                return (name[Prefix.Length..], memory.ToArray());
            }).ToList();
    }
}

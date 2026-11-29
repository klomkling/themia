using System.Security.Cryptography;

namespace Themia.Pdf.Typst;

/// <summary>The bundled Sarabun files. Their bytes shape every PDF, so a hash of them is part of the render fingerprint.</summary>
internal static class TypstFonts
{
    private static readonly string[] Names = ["Sarabun-Regular.ttf", "Sarabun-Bold.ttf"];

    private static readonly Lazy<IReadOnlyList<(string Name, byte[] Bytes)>> Files = new(Load);

    /// <summary>First 12 hex characters of SHA-256 over the font files in name order.</summary>
    public static string HashPrefix { get; } = ComputeHashPrefix();

    public static IReadOnlyList<(string Name, byte[] Bytes)> All => Files.Value;

    private static string ComputeHashPrefix()
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (_, bytes) in Files.Value)
            sha.AppendData(bytes);
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant()[..12];
    }

    private static List<(string, byte[])> Load()
    {
        var assembly = typeof(TypstFonts).Assembly;
        return Names.Select(name =>
        {
            using var stream = assembly.GetManifestResourceStream("fonts/" + name)
                ?? throw new InvalidOperationException($"Embedded font '{name}' is missing from {assembly.GetName().Name}.");
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return (name, memory.ToArray());
        }).ToList();
    }
}

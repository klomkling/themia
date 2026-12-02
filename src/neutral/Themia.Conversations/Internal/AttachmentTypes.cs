using System.IO.Compression;
using System.Text;

namespace Themia.Conversations.Internal;

/// <summary>
/// The one table of content types an attachment may be: how its bytes are checked, and the extension it is stored and served under. A type cannot be allowed
/// without both, so a host's allow-list can never name a type the package would store under the client's own extension or refuse at every upload.
/// </summary>
internal static class AttachmentTypes
{
    private const int MaxPackageEntries = 1000;
    private const string ContentTypesPart = "[Content_Types].xml";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] Riff = "RIFF"u8.ToArray();
    private static readonly byte[] Webp = "WEBP"u8.ToArray();
    private static readonly byte[] ZipLocalHeader = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private sealed record Entry(string Extension, Func<byte[], bool> Verify, bool IsImage = false);

    private static readonly Dictionary<string, Entry> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = new(".jpg", b => b.AsSpan().StartsWith(Jpeg), IsImage: true),
        ["image/png"] = new(".png", b => b.AsSpan().StartsWith(Png), IsImage: true),
        ["image/webp"] = new(".webp", b => b.Length >= 12 && b.AsSpan().StartsWith(Riff) && b.AsSpan(8, 4).SequenceEqual(Webp), IsImage: true),
        ["application/pdf"] = new(".pdf", b => b.AsSpan().StartsWith(Pdf)),
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = new(".docx", b => IsOfficePackage(b, "word/document.xml")),
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = new(".xlsx", b => IsOfficePackage(b, "xl/workbook.xml")),
        ["application/vnd.openxmlformats-officedocument.presentationml.presentation"] = new(".pptx", b => IsOfficePackage(b, "ppt/presentation.xml")),
        ["text/plain"] = new(".txt", IsUtf8Text),
        ["text/csv"] = new(".csv", IsUtf8Text),
    };

    /// <summary>Whether the package can verify and name <paramref name="contentType"/>; only such a type may be on the allow-list.</summary>
    public static bool IsSupported(string contentType) => Table.ContainsKey(contentType);

    public static bool IsImage(string contentType) => Table.TryGetValue(contentType, out var entry) && entry.IsImage;

    public static string? ExtensionOf(string contentType) => Table.TryGetValue(contentType, out var entry) ? entry.Extension : null;

    public static bool Matches(string contentType, byte[] bytes) => Table.TryGetValue(contentType, out var entry) && entry.Verify(bytes);

    /// <summary>
    /// A zip that starts with the zip signature (not an executable with a zip appended), has the package's content-types part and the main part of the declared kind by
    /// exact name, carries no macro or ActiveX part, and has a sane entry count. Only the central directory is read; nothing is decompressed.
    /// </summary>
    private static bool IsOfficePackage(byte[] bytes, string mainPart)
    {
        if (!bytes.AsSpan().StartsWith(ZipLocalHeader))
        {
            return false;
        }

        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
            if (zip.Entries.Count > MaxPackageEntries)
            {
                return false;
            }

            var hasContentTypes = false;
            var hasMainPart = false;
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName;
                if (name.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("activeX/", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("/activeX/", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                hasContentTypes |= name == ContentTypesPart;
                hasMainPart |= name == mainPart;
            }

            return hasContentTypes && hasMainPart;
        }
        catch (Exception ex) when (ex is InvalidDataException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Non-empty, valid UTF-8 (a BOM is allowed) with no control character but tab, line feed and carriage return.</summary>
    private static bool IsUtf8Text(byte[] bytes)
    {
        var body = bytes.AsSpan().StartsWith(Utf8Bom) ? bytes.AsSpan(Utf8Bom.Length) : bytes.AsSpan();
        if (body.IsEmpty)
        {
            return false;
        }

        foreach (var b in body)
        {
            if (b < 0x20 && b is not (0x09 or 0x0A or 0x0D))
            {
                return false;
            }
        }

        try
        {
            _ = StrictUtf8.GetCharCount(body);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}

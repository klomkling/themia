namespace Themia.Conversations.Internal;

/// <summary>Checks that the bytes of an upload look like the type they declare. The declared type is never trusted on its own.</summary>
internal static class AttachmentSniffer
{
    public static bool IsImage(string contentType) => AttachmentTypes.IsImage(contentType);

    /// <summary>Whether <paramref name="bytes"/> look like <paramref name="contentType"/>. A type the table does not know is refused.</summary>
    public static bool Matches(string contentType, byte[] bytes) => AttachmentTypes.Matches(contentType, bytes);

    /// <summary>The content type of an encoded image, from the extension <c>IImageProcessor</c> reports.</summary>
    public static string ImageTypeOf(string extension) => extension.TrimStart('.').ToLowerInvariant() switch
    {
        "jpg" or "jpeg" => "image/jpeg",
        "png" => "image/png",
        "webp" => "image/webp",
        _ => throw new InvalidOperationException($"The image processor produced an unsupported format '{extension}'."),
    };
}

namespace Themia.Storage.Urls;

/// <summary>Mints presigned URLs a client can open, whichever provider is registered.</summary>
/// <remarks>
/// Lives in the neutral package rather than the ASP.NET one on purpose: a background job composing a
/// notification has no HTTP request to take a host from, and still needs an absolute link.
/// </remarks>
public interface IStorageUrlService
{
    /// <summary>An absolute presigned download URL for <paramref name="key"/>.</summary>
    /// <param name="key">The storage key.</param>
    /// <param name="lifetime">How long the URL stays valid.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>
    /// The provider's URL untouched when it is already absolute (S3-compatible providers), otherwise the
    /// provider's relative URL joined onto <see cref="StorageUrlOptions.PresignedBaseUrl"/> (Local).
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The provider returned a relative URL and <see cref="StorageUrlOptions.PresignedBaseUrl"/> is not set —
    /// thrown rather than returning a relative URL, which would travel into an email and break there.
    /// </exception>
// RS0027: the overload with a disposition takes a required token on purpose, so no existing call can bind to it.
#pragma warning disable RS0027
    Task<Uri> GetDownloadUrlAsync(string key, TimeSpan lifetime, CancellationToken cancellationToken = default);
#pragma warning restore RS0027

    /// <summary>An absolute presigned download URL whose response carries <paramref name="contentDisposition"/>.</summary>
    /// <param name="key">The storage key.</param>
    /// <param name="lifetime">How long the URL stays valid.</param>
    /// <param name="contentDisposition">
    /// The <c>Content-Disposition</c> header value, printable ASCII. Use <c>inline</c> only for files the host generates itself,
    /// never for user uploads.
    /// </param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>As <see cref="GetDownloadUrlAsync(string, TimeSpan, CancellationToken)"/>.</returns>
    /// <exception cref="NotSupportedException">This implementation cannot sign a disposition.</exception>
    Task<Uri> GetDownloadUrlAsync(string key, TimeSpan lifetime, string contentDisposition, CancellationToken cancellationToken) =>
        throw new NotSupportedException($"{GetType().Name} cannot sign a Content-Disposition.");
}

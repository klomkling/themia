using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Themia.Storage;

namespace Themia.Storage.Local;

/// <summary>Signs and verifies Local presigned-URL tokens with HMAC-SHA256 over
/// <c>key|operation|expiryUnixSeconds</c>. The module's download/upload endpoint verifies the token
/// before serving, giving the Local backend the same time-limited, tamper-evident URLs as S3/R2.</summary>
public sealed class LocalUrlSigner
{
    // Valid unix-seconds bounds for DateTimeOffset (DateTimeOffset.MinValue/MaxValue as unix seconds).
    private const long UnixSecondsMin = -62135596800L;
    private const long UnixSecondsMax = 253402300799L;

    // Dispositions are signed under their own derived key, so no key string can make a token of one form verify as the other.
    private const string DispositionKeyLabel = "themia.local-url.disposition.v1";

    private readonly byte[] keyBytes;
    private readonly byte[] dispositionKeyBytes;

    /// <summary>Creates the signer.</summary>
    /// <param name="signingKey">The shared HMAC key (keep secret; never log it).</param>
    public LocalUrlSigner(string signingKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signingKey);
        keyBytes = Encoding.UTF8.GetBytes(signingKey);
        dispositionKeyBytes = HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(DispositionKeyLabel));
    }

    /// <summary>Produces a token authorizing <paramref name="operation"/> on <paramref name="key"/> until
    /// <paramref name="expiresAt"/>, formatted as <c>{expiryUnix}.{base64urlSignature}</c>.</summary>
    /// <param name="key">The physical object key.</param>
    /// <param name="operation">The operation the token authorizes.</param>
    /// <param name="expiresAt">When the token expires.</param>
    /// <returns>The signed token.</returns>
    public string Sign(string key, PresignedUrlOperation operation, DateTimeOffset expiresAt)
    {
        var expiry = expiresAt.ToUnixTimeSeconds();
        var signature = Compute(key, operation, expiry);
        return $"{expiry}.{signature}";
    }

    /// <summary>Verifies <paramref name="token"/> for <paramref name="key"/>/<paramref name="operation"/>
    /// at <paramref name="now"/> (constant-time compare; rejects malformed or expired tokens).</summary>
    /// <param name="key">The physical object key.</param>
    /// <param name="operation">The operation the token must authorize.</param>
    /// <param name="token">The token to verify.</param>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when valid and unexpired.</returns>
    public bool TryVerify(string key, PresignedUrlOperation operation, string token, DateTimeOffset now)
    {
        return TryReadToken(token, now, out var expiry, out var signature) &&
            Matches(signature, Compute(key, operation, expiry));
    }

    /// <summary>Signs a token that also covers the <c>Content-Disposition</c> the download is served with.</summary>
    /// <param name="key">The storage key.</param>
    /// <param name="operation">The operation the token allows.</param>
    /// <param name="expiresAt">When the token stops verifying.</param>
    /// <param name="contentDisposition">The exact header value. Verified only by the overload that takes it.</param>
    /// <returns>The token.</returns>
    public string Sign(string key, PresignedUrlOperation operation, DateTimeOffset expiresAt, string contentDisposition)
    {
        ArgumentException.ThrowIfNullOrEmpty(contentDisposition);
        var expiry = expiresAt.ToUnixTimeSeconds();
        return $"{expiry}.{Compute(key, operation, expiry, contentDisposition)}";
    }

    /// <summary>Verifies a token signed with a <c>Content-Disposition</c>.</summary>
    /// <param name="key">The storage key.</param>
    /// <param name="operation">The operation being attempted.</param>
    /// <param name="token">The presented token.</param>
    /// <param name="now">The current time.</param>
    /// <param name="contentDisposition">The presented header value.</param>
    /// <returns><see langword="true"/> when the token is unexpired and covers exactly these values.</returns>
    public bool TryVerify(string key, PresignedUrlOperation operation, string token, DateTimeOffset now, string contentDisposition) =>
        !string.IsNullOrEmpty(contentDisposition) &&
        TryReadToken(token, now, out var expiry, out var signature) &&
        Matches(signature, Compute(key, operation, expiry, contentDisposition));

    private static bool TryReadToken(string token, DateTimeOffset now, out long expiry, out string signature)
    {
        expiry = 0;
        signature = string.Empty;
        if (string.IsNullOrEmpty(token)) return false;
        var dot = token.IndexOf('.');
        if (dot <= 0 || !long.TryParse(token.AsSpan(0, dot), out expiry)) return false;
        // Guard the unix-seconds range before converting: a client-supplied out-of-range value would
        // make FromUnixTimeSeconds throw, which must verify as false, never escape as a 500.
        if (expiry < UnixSecondsMin || expiry > UnixSecondsMax) return false;
        if (DateTimeOffset.FromUnixTimeSeconds(expiry) < now) return false;

        signature = token[(dot + 1)..];
        return true;
    }

    private static bool Matches(string presented, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(presented), Encoding.UTF8.GetBytes(expected));

    // Maps the operation to a STABLE wire string so the signed payload format never changes.
    private static string OpToken(PresignedUrlOperation op) => op == PresignedUrlOperation.Put ? "put" : "get";

    private string Compute(string key, PresignedUrlOperation operation, long expiry)
    {
        return Hash(keyBytes, $"{key}|{OpToken(operation)}|{expiry}");
    }

    // Every part is length-prefixed, so no value can borrow characters from its neighbour.
    private string Compute(string key, PresignedUrlOperation operation, long expiry, string contentDisposition)
    {
        var op = OpToken(operation);
        var time = expiry.ToString(CultureInfo.InvariantCulture);
        return Hash(dispositionKeyBytes,
            $"{key.Length}:{key}{op.Length}:{op}{time.Length}:{time}{contentDisposition.Length}:{contentDisposition}");
    }

    private static string Hash(byte[] hashKey, string payload)
    {
        var hash = HMACSHA256.HashData(hashKey, Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(hash).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }
}

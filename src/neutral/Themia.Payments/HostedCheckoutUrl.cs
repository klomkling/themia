using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Themia.Payments;

/// <summary>
/// Strict HTTPS and ASCII DNS host allowlist validation for provider-hosted checkout redirect URLs.
/// </summary>
/// <remarks>
/// Defends against open-redirect and parser-differential bypasses (non-HTTPS schemes, credentials and empty-userinfo
/// <c>@</c> authorities, WHATWG backslash authority confusion, non-default or malformed ports, trailing/leading/double
/// dots, IP/hex/numeric-TLD literals, percent-encoded dots, subdomains/suffixes, wildcards, Unicode homographs,
/// fullwidth ASCII, ideographic dots, and control characters).
/// </remarks>
public static class HostedCheckoutUrl
{
    private const string HttpsPrefix = "https://";
    private const int MaxHostLength = 253;
    private const int MaxLabelLength = 63;

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="host"/> is a plain, multi-label ASCII DNS host name
    /// suitable for exact allowlist matching (no scheme, port, path, credentials, trailing dot, wildcard, or IP literal).
    /// </summary>
    /// <param name="host">The candidate host name.</param>
    /// <returns><see langword="true"/> if <paramref name="host"/> is a valid plain ASCII DNS host name; otherwise <see langword="false"/>.</returns>
    public static bool IsValidHost([NotNullWhen(true)] string? host)
    {
        if (string.IsNullOrEmpty(host)
            || host.Length > MaxHostLength
            || char.IsWhiteSpace(host[0])
            || char.IsWhiteSpace(host[^1])
            || !Ascii.IsValid(host))
        {
            return false;
        }

        var span = host.AsSpan();
        var labelCount = 0;
        var lastLabelHasAsciiLetter = false;
        var start = 0;

        while (true)
        {
            var dot = span[start..].IndexOf('.');
            var label = dot < 0 ? span[start..] : span.Slice(start, dot);

            if (label.IsEmpty || label.Length > MaxLabelLength)
                return false;
            if (label[0] == '-' || label[^1] == '-')
                return false;

            var hasAsciiLetter = false;
            for (var i = 0; i < label.Length; i++)
            {
                var c = label[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
                {
                    hasAsciiLetter = true;
                }
                else if (!((c >= '0' && c <= '9') || c == '-'))
                {
                    return false;
                }
            }

            labelCount++;
            lastLabelHasAsciiLetter = hasAsciiLetter;

            if (dot < 0)
                break;

            start += dot + 1;
        }

        if (labelCount < 2 || !lastLabelHasAsciiLetter)
            return false;

        return Uri.CheckHostName(host) == UriHostNameType.Dns;
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="url"/> is an absolute HTTPS URL on the default port
    /// whose raw authority and parsed DNS host match an entry in <paramref name="allowedHosts"/> exactly.
    /// </summary>
    /// <param name="url">The redirect URL to validate.</param>
    /// <param name="allowedHosts">Exact ASCII DNS host names permitted for hosted checkout redirects.</param>
    /// <returns><see langword="true"/> if <paramref name="url"/> is trusted; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="allowedHosts"/> is <see langword="null"/>.</exception>
    public static bool IsAllowed([NotNullWhen(true)] Uri? url, IEnumerable<string> allowedHosts)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);

        if (url is null || !url.IsAbsoluteUri)
            return false;

        var raw = url.OriginalString;
        if (string.IsNullOrEmpty(raw)
            || char.IsWhiteSpace(raw[0])
            || char.IsWhiteSpace(raw[^1])
            || ContainsControlOrBackslash(raw))
        {
            return false;
        }

        if (!raw.StartsWith(HttpsPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var authorityStart = HttpsPrefix.Length;
        var authorityEnd = raw.IndexOfAny(['/', '?', '#'], authorityStart);
        var rawAuthority = authorityEnd < 0
            ? raw.AsSpan(authorityStart)
            : raw.AsSpan(authorityStart, authorityEnd - authorityStart);

        if (rawAuthority.IsEmpty || !Ascii.IsValid(rawAuthority) || rawAuthority.Contains('@'))
            return false;

        ReadOnlySpan<char> rawHostSpan;
        var colonIndex = rawAuthority.IndexOf(':');
        if (colonIndex >= 0)
        {
            var portSpan = rawAuthority[(colonIndex + 1)..];
            if (!portSpan.Equals("443".AsSpan(), StringComparison.Ordinal))
                return false;
            rawHostSpan = rawAuthority[..colonIndex];
        }
        else
        {
            rawHostSpan = rawAuthority;
        }

        var rawHost = rawHostSpan.ToString();
        if (!IsValidHost(rawHost))
            return false;

        if (url.Scheme != Uri.UriSchemeHttps
            || !url.IsDefaultPort
            || url.UserInfo.Length != 0
            || url.HostNameType != UriHostNameType.Dns
            || !string.Equals(url.IdnHost, rawHost, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var candidate in allowedHosts)
        {
            if (IsValidHost(candidate) && string.Equals(rawHost, candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="rawUrl"/> parses as an absolute HTTPS URL on the default
    /// port whose host matches an entry in <paramref name="allowedHosts"/> exactly.
    /// </summary>
    /// <param name="rawUrl">The raw redirect URL text to validate.</param>
    /// <param name="allowedHosts">Exact ASCII DNS host names permitted for hosted checkout redirects.</param>
    /// <returns><see langword="true"/> if <paramref name="rawUrl"/> is trusted; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="allowedHosts"/> is <see langword="null"/>.</exception>
    public static bool IsAllowed([NotNullWhen(true)] string? rawUrl, IEnumerable<string> allowedHosts) =>
        TryValidate(rawUrl, allowedHosts, out _);

    /// <summary>
    /// Attempts to parse and validate <paramref name="rawUrl"/> against <paramref name="allowedHosts"/>.
    /// </summary>
    /// <param name="rawUrl">The raw redirect URL text to validate.</param>
    /// <param name="allowedHosts">Exact ASCII DNS host names permitted for hosted checkout redirects.</param>
    /// <param name="validatedUri">When this method returns <see langword="true"/>, the validated absolute <see cref="Uri"/>; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="rawUrl"/> is trusted; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="allowedHosts"/> is <see langword="null"/>.</exception>
    public static bool TryValidate(
        string? rawUrl,
        IEnumerable<string> allowedHosts,
        [NotNullWhen(true)] out Uri? validatedUri)
    {
        ArgumentNullException.ThrowIfNull(allowedHosts);
        validatedUri = null;

        if (string.IsNullOrEmpty(rawUrl)
            || char.IsWhiteSpace(rawUrl[0])
            || char.IsWhiteSpace(rawUrl[^1])
            || ContainsControlOrBackslash(rawUrl))
        {
            return false;
        }

        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var parsed) || !IsAllowed(parsed, allowedHosts))
            return false;

        validatedUri = parsed;
        return true;
    }

    private static bool ContainsControlOrBackslash(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsControl(c) || c == '\\')
                return true;
        }

        return false;
    }
}

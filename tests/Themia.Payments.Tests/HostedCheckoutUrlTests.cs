using Themia.Payments;
using Xunit;

namespace Themia.Payments.Tests;

public class HostedCheckoutUrlTests
{
    private static readonly string[] DefaultAllowed = ["playground-pay.beamcheckout.com", "pay.beamcheckout.com"];

    [Theory]
    [InlineData("playground-pay.beamcheckout.com")]
    [InlineData("pay.beamcheckout.com")]
    [InlineData("pay.beam.test")]
    [InlineData("xn--o3cw4h.beamcheckout.com")]
    [InlineData("pay.xn--o3cw4h")]
    [InlineData("PAY.BEAMCHECKOUT.COM")]
    [InlineData("a1.b2")]
    public void IsValidHost_accepts_plain_ascii_dns_hosts(string host)
    {
        Assert.True(HostedCheckoutUrl.IsValidHost(host));
    }

    [Fact]
    public void IsValidHost_accepts_max_length_label_and_host()
    {
        var label63 = new string('a', 63);
        Assert.True(HostedCheckoutUrl.IsValidHost($"{label63}.com"));

        // 63 + 1 + 63 + 1 + 63 + 1 + 57 + 1 + 3 = 253
        var host253 = $"{label63}.{label63}.{label63}.{new string('b', 57)}.com";
        Assert.Equal(253, host253.Length);
        Assert.True(HostedCheckoutUrl.IsValidHost(host253));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" pay.beamcheckout.com")]
    [InlineData("pay.beamcheckout.com ")]
    [InlineData("localhost")]
    [InlineData("pay.beamcheckout.com.")]
    [InlineData(".pay.beamcheckout.com")]
    [InlineData("pay..beamcheckout.com")]
    [InlineData("-pay.beamcheckout.com")]
    [InlineData("pay-.beamcheckout.com")]
    [InlineData("pay.-beamcheckout.com")]
    [InlineData("*.beamcheckout.com")]
    [InlineData("https://pay.beamcheckout.com")]
    [InlineData("pay.beamcheckout.com:443")]
    [InlineData("pay.beamcheckout.com/m")]
    [InlineData("user@pay.beamcheckout.com")]
    [InlineData("127.0.0.1")]
    [InlineData("999.999.999.999")]
    [InlineData("0x7f.0.0.1")]
    [InlineData("[::1]")]
    [InlineData("::1")]
    [InlineData("p\u0430y.beamcheckout.com")] // Cyrillic 'а'
    [InlineData("\uFF50\uFF41\uFF59.beamcheckout.com")] // Fullwidth ASCII
    [InlineData("pay\u3002beamcheckout.com")] // Ideographic dot
    [InlineData("pay%2ebeamcheckout.com")]
    [InlineData("pay.beamcheckout.com\n")]
    [InlineData("pay.beamcheckout.com\\evil")]
    public void IsValidHost_rejects_invalid_hosts(string? host)
    {
        Assert.False(HostedCheckoutUrl.IsValidHost(host));
    }

    [Fact]
    public void IsValidHost_rejects_overlong_label_and_host()
    {
        var label64 = new string('a', 64);
        Assert.False(HostedCheckoutUrl.IsValidHost($"{label64}.com"));

        var label63 = new string('a', 63);
        var host254 = $"{label63}.{label63}.{label63}.{new string('b', 58)}.com";
        Assert.Equal(254, host254.Length);
        Assert.False(HostedCheckoutUrl.IsValidHost(host254));
    }

    [Theory]
    [InlineData("https://playground-pay.beamcheckout.com/m/rGtqz6DafS?x=1")]
    [InlineData("HTTPS://PLAYGROUND-PAY.BEAMCHECKOUT.COM/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com:443/m/1")]
    [InlineData("https://pay.beamcheckout.com")]
    [InlineData("https://pay.beamcheckout.com?a=1")]
    [InlineData("https://pay.beamcheckout.com#done")]
    public void IsAllowed_and_TryValidate_accept_valid_https_urls_on_allowed_hosts(string rawUrl)
    {
        Assert.True(HostedCheckoutUrl.IsAllowed(rawUrl, DefaultAllowed));
        Assert.True(HostedCheckoutUrl.IsAllowed(new Uri(rawUrl), DefaultAllowed));
        Assert.True(HostedCheckoutUrl.TryValidate(rawUrl, DefaultAllowed, out var validated));
        Assert.NotNull(validated);
        Assert.Equal(Uri.UriSchemeHttps, validated.Scheme);
    }

    [Theory]
    // Non-HTTPS schemes
    [InlineData("http://playground-pay.beamcheckout.com/m/1")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://playground-pay.beamcheckout.com/m/1")]
    // Null, empty, whitespace, relative, protocol-relative, malformed
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/m/1")]
    [InlineData("//playground-pay.beamcheckout.com/m/1")]
    [InlineData("not a url")]
    // Credentials and empty-userinfo '@'
    [InlineData("https://user:pw@playground-pay.beamcheckout.com/m/1")]
    [InlineData("https://@playground-pay.beamcheckout.com/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com@evil.com/m/1")]
    // WHATWG backslash authority confusion
    [InlineData("https://playground-pay.beamcheckout.com\\@evil.com/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com/m\\1")]
    // Non-default, empty, zero-padded, and multiple ports
    [InlineData("https://playground-pay.beamcheckout.com:8443/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com:80/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com:/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com:0443/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com:443:443/m/1")]
    // Trailing, leading, double dots, percent-encoded dot
    [InlineData("https://playground-pay.beamcheckout.com./m/1")]
    [InlineData("https://.playground-pay.beamcheckout.com/m/1")]
    [InlineData("https://playground-pay..beamcheckout.com/m/1")]
    [InlineData("https://playground-pay%2ebeamcheckout.com/m/1")]
    // IP / hex / numeric-TLD
    [InlineData("https://127.0.0.1/m/1")]
    [InlineData("https://0x7f.0.0.1/m/1")]
    [InlineData("https://[::1]/m/1")]
    // Subdomain / suffix / prefix
    [InlineData("https://sub.playground-pay.beamcheckout.com/m/1")]
    [InlineData("https://evil-playground-pay.beamcheckout.com/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com.evil.com/m/1")]
    // IDN / Cyrillic homograph / fullwidth ASCII / ideographic dot / unconfigured punycode
    [InlineData("https://p\u0430y.beamcheckout.com/m/1")]
    [InlineData("https://\uFF50\uFF41\uFF59.beamcheckout.com/m/1")]
    [InlineData("https://pay\u3002beamcheckout.com/m/1")]
    [InlineData("https://xn--py-8fa.beamcheckout.com/m/1")]
    // Leading/trailing whitespace and control characters
    [InlineData(" https://playground-pay.beamcheckout.com/m/1")]
    [InlineData("https://playground-pay.beamcheckout.com/m/1 ")]
    [InlineData("https://playground-pay.beamcheckout.com/m/1\r\n")]
    [InlineData("https://playground-pay.beamcheckout.com/\tm/1")]
    [InlineData("https://playground-pay.beamcheckout.com/m/\0")]
    public void IsAllowed_and_TryValidate_reject_bypass_vectors(string? rawUrl)
    {
        Assert.False(HostedCheckoutUrl.IsAllowed(rawUrl, DefaultAllowed));
        Assert.False(HostedCheckoutUrl.TryValidate(rawUrl, DefaultAllowed, out var validated));
        Assert.Null(validated);

        if (rawUrl is not null && Uri.TryCreate(rawUrl, UriKind.RelativeOrAbsolute, out var uri))
        {
            Assert.False(HostedCheckoutUrl.IsAllowed(uri, DefaultAllowed));
        }
    }

    [Fact]
    public void IsAllowed_rejects_null_and_relative_uris()
    {
        Assert.False(HostedCheckoutUrl.IsAllowed((Uri?)null, DefaultAllowed));
        Assert.False(HostedCheckoutUrl.IsAllowed(new Uri("/m/1", UriKind.Relative), DefaultAllowed));
    }

    [Fact]
    public void IsAllowed_never_matches_unvalidated_allowlist_entries()
    {
        Assert.False(HostedCheckoutUrl.IsAllowed("https://playground-pay.beamcheckout.com/m/1", ["*"]));
        Assert.False(HostedCheckoutUrl.IsAllowed("https://playground-pay.beamcheckout.com/m/1", ["*.beamcheckout.com"]));
        Assert.False(HostedCheckoutUrl.IsAllowed("https://playground-pay.beamcheckout.com/m/1", ["playground-pay.beamcheckout.com."]));
        Assert.False(HostedCheckoutUrl.IsAllowed("https://127.0.0.1/m/1", ["127.0.0.1"]));
        Assert.False(HostedCheckoutUrl.IsAllowed("https://playground-pay.beamcheckout.com/m/1", Array.Empty<string>()));
    }

    [Fact]
    public void Null_allowedHosts_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => HostedCheckoutUrl.IsAllowed(new Uri("https://pay.beamcheckout.com/m/1"), null!));
        Assert.Throws<ArgumentNullException>(() => HostedCheckoutUrl.IsAllowed("https://pay.beamcheckout.com/m/1", null!));
        Assert.Throws<ArgumentNullException>(() => HostedCheckoutUrl.TryValidate("https://pay.beamcheckout.com/m/1", null!, out _));
    }
}

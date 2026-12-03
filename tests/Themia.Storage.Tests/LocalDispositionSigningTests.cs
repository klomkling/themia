using Themia.Storage.Local;
using Xunit;

namespace Themia.Storage.Tests;

/// <summary>The signed Content-Disposition of a Local presigned link (coord #0256).</summary>
public sealed class LocalDispositionSigningTests
{
    private const string SigningKey = "test-signing-key-that-is-long-enough-for-hmac";
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private static readonly DateTimeOffset Expiry = Now.AddMinutes(5);
    private readonly LocalUrlSigner signer = new(SigningKey);

    [Fact]
    public void A_token_without_a_disposition_keeps_its_format_so_links_in_flight_keep_working()
    {
        var token = signer.Sign("docs/a.pdf", PresignedUrlOperation.Get, Expiry);

        Assert.Equal("1800000300.b7FwfnPpoAP6KO5WB9UJLs9yyH058rEFIrIawCe5YFI", token);
    }

    [Fact]
    public void A_disposition_token_verifies_only_with_the_same_values()
    {
        var token = signer.Sign("docs/a.pdf", PresignedUrlOperation.Get, Expiry, "inline");

        Assert.True(signer.TryVerify("docs/a.pdf", PresignedUrlOperation.Get, token, Now, "inline"));
        Assert.False(signer.TryVerify("docs/a.pdf", PresignedUrlOperation.Get, token, Now, "attachment"));
        Assert.False(signer.TryVerify("docs/a.pdf", PresignedUrlOperation.Get, token, Now, string.Empty));
        Assert.False(signer.TryVerify("docs/b.pdf", PresignedUrlOperation.Get, token, Now, "inline"));
        Assert.False(signer.TryVerify("docs/a.pdf", PresignedUrlOperation.Put, token, Now, "inline"));
        Assert.False(signer.TryVerify("docs/a.pdf", PresignedUrlOperation.Get, token, Expiry.AddSeconds(1), "inline"));
        Assert.False(signer.TryVerify("docs/a.pdf", PresignedUrlOperation.Get, token, Now));
    }

    [Fact]
    public void A_token_signed_without_a_disposition_never_verifies_with_one()
    {
        var token = signer.Sign("docs/a.pdf", PresignedUrlOperation.Get, Expiry);

        Assert.False(signer.TryVerify("docs/a.pdf", PresignedUrlOperation.Get, token, Now, "inline"));
    }

    [Theory]
    [InlineData("inline\r\nSet-Cookie: x=1")]
    [InlineData("attachment; filename=\"\u0e01.pdf\"")]
    [InlineData("inline\t")]
    [InlineData("inline\u007f")]
    public async Task A_disposition_outside_printable_ascii_is_refused_at_signing(string disposition)
    {
        var provider = new LocalStorageProvider(new LocalStorageOptions { RootPath = Path.GetTempPath(), SigningKey = SigningKey });
        var request = new PresignedUrlRequest(PresignedUrlOperation.Get, TimeSpan.FromMinutes(5)) { ContentDisposition = disposition };

        await Assert.ThrowsAsync<ArgumentException>(() => provider.GetPresignedUrlAsync("docs/a.pdf", request));
    }

    [Fact]
    public async Task An_upload_link_ignores_the_disposition()
    {
        var provider = new LocalStorageProvider(new LocalStorageOptions { RootPath = Path.GetTempPath(), SigningKey = SigningKey });
        var request = new PresignedUrlRequest(PresignedUrlOperation.Put, TimeSpan.FromMinutes(5)) { ContentDisposition = "inline" };

        var url = await provider.GetPresignedUrlAsync("docs/a.pdf", request);

        Assert.DoesNotContain("cd=", url.OriginalString, StringComparison.Ordinal);
    }
}

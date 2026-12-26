using System.Diagnostics.CodeAnalysis;

namespace Themia.Payments.Beam;

/// <summary>Credentials and environment for the Beam adapter.</summary>
public sealed class BeamOptions
{
    /// <summary>The configuration section these bind from.</summary>
    public const string SectionName = "Payments:Beam";

    /// <summary>Default hosted checkout host for <see cref="BeamEnvironment.Playground"/>.</summary>
    public const string PlaygroundCheckoutHost = "playground-pay.beamcheckout.com";

    /// <summary>Default hosted checkout host for <see cref="BeamEnvironment.Production"/>.</summary>
    public const string ProductionCheckoutHost = "pay.beamcheckout.com";

    /// <summary>The merchant id, used as the Basic-auth user.</summary>
    public string MerchantId { get; set; } = "";

    /// <summary>The merchant API key, used as the Basic-auth password. Never logged.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Which environment to call.</summary>
    public BeamEnvironment Environment { get; set; } = BeamEnvironment.Playground;

    /// <summary>
    /// Overrides the address derived from <see cref="Environment"/>, so a test stack can point the client at a fake
    /// Beam server. Optional; leave unset for real traffic. Refused at startup unless <see cref="Environment"/> is
    /// <see cref="BeamEnvironment.Playground"/>, so a production configuration can never be repointed. It must be an
    /// absolute origin (no user info, query, fragment or path); <c>http</c> is allowed only for a loopback host
    /// (<c>localhost</c>, <c>127.0.0.0/8</c>, <c>::1</c>), any other host needs <c>https</c>. The merchant id and API
    /// key are sent to this address, so only set it for an environment you control.
    /// </summary>
    public Uri? BaseAddress { get; set; }

    /// <summary>
    /// Optional replacement allowlist of exact ASCII DNS host names permitted for Beam hosted checkout redirects.
    /// When empty, <see cref="EffectiveCheckoutHosts"/> returns only the single default host for
    /// <see cref="Environment"/> (<see cref="PlaygroundCheckoutHost"/> or <see cref="ProductionCheckoutHost"/>).
    /// When non-empty, these hosts replace (rather than extend) the environment default.
    /// </summary>
    public List<string> CheckoutHosts { get; set; } = [];

    /// <summary>
    /// The base64 HMAC key from Lighthouse, used to verify webhooks. Never logged. Optional, but when set it
    /// must decode to at least 16 bytes — validated at startup.
    /// </summary>
    public string? WebhookHmacKey { get; set; }

    /// <summary>The partner id, for a partner acting for a merchant. Sent as <c>X-Beam-Partner-ID</c>.</summary>
    public string? PartnerId { get; set; }

    /// <summary>Per-request timeout. Default 30 seconds.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The base address for an environment.</summary>
    /// <param name="environment">The environment.</param>
    /// <returns>Its base address.</returns>
    public static Uri BaseAddressFor(BeamEnvironment environment) => environment switch
    {
        BeamEnvironment.Playground => new Uri("https://playground.api.beamcheckout.com"),
        BeamEnvironment.Production => new Uri("https://api.beamcheckout.com"),
        _ => throw new ArgumentOutOfRangeException(nameof(environment)),
    };

    /// <summary>The default hosted checkout host for an environment.</summary>
    /// <param name="environment">The environment.</param>
    /// <returns>Its hosted checkout host name.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="environment"/> is not a defined <see cref="BeamEnvironment"/>.</exception>
    public static string CheckoutHostFor(BeamEnvironment environment) => environment switch
    {
        BeamEnvironment.Playground => PlaygroundCheckoutHost,
        BeamEnvironment.Production => ProductionCheckoutHost,
        _ => throw new ArgumentOutOfRangeException(nameof(environment)),
    };

    /// <summary>
    /// Returns the effective hosted checkout host allowlist: <see cref="CheckoutHosts"/> when non-empty,
    /// otherwise a single-element list containing <see cref="CheckoutHostFor(BeamEnvironment)"/> for <see cref="Environment"/>.
    /// </summary>
    /// <returns>The effective hosted checkout hosts.</returns>
    public IReadOnlyList<string> EffectiveCheckoutHosts() =>
        CheckoutHosts is { Count: > 0 } ? CheckoutHosts : [CheckoutHostFor(Environment)];

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="url"/> is a valid HTTPS hosted checkout URL whose host
    /// matches <see cref="EffectiveCheckoutHosts"/>.
    /// </summary>
    /// <param name="url">The redirect URL to validate.</param>
    /// <returns><see langword="true"/> if <paramref name="url"/> is trusted; otherwise <see langword="false"/>.</returns>
    public bool IsAllowedCheckoutUrl([NotNullWhen(true)] Uri? url) =>
        (CheckoutHosts is { Count: > 0 } || Enum.IsDefined(Environment))
        && HostedCheckoutUrl.IsAllowed(url, EffectiveCheckoutHosts());

    /// <summary>
    /// Attempts to parse and validate <paramref name="rawUrl"/> against <see cref="EffectiveCheckoutHosts"/>.
    /// </summary>
    /// <param name="rawUrl">The raw redirect URL text to validate.</param>
    /// <param name="validatedUri">When this method returns <see langword="true"/>, the validated absolute <see cref="Uri"/>; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="rawUrl"/> is trusted; otherwise <see langword="false"/>.</returns>
    public bool TryValidateCheckoutUrl(string? rawUrl, [NotNullWhen(true)] out Uri? validatedUri)
    {
        if (CheckoutHosts is not { Count: > 0 } && !Enum.IsDefined(Environment))
        {
            validatedUri = null;
            return false;
        }

        return HostedCheckoutUrl.TryValidate(rawUrl, EffectiveCheckoutHosts(), out validatedUri);
    }
}

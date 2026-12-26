using Microsoft.Extensions.Options;

namespace Themia.Payments.Beam.Internal;

/// <summary>
/// Validates <see cref="BeamOptions.Environment"/> and any configured <see cref="BeamOptions.CheckoutHosts"/> entries
/// at startup without echoing raw configuration values.
/// </summary>
internal sealed class BeamCheckoutHostsValidator : IValidateOptions<BeamOptions>
{
    public ValidateOptionsResult Validate(string? name, BeamOptions options)
    {
        List<string>? failures = null;

        if (!Enum.IsDefined(options.Environment))
            (failures ??= []).Add("BeamOptions.Environment must be Playground or Production.");

        if (options.CheckoutHosts is null)
        {
            (failures ??= []).Add("BeamOptions.CheckoutHosts must not be null.");
        }
        else
        {
            for (var i = 0; i < options.CheckoutHosts.Count; i++)
            {
                if (!HostedCheckoutUrl.IsValidHost(options.CheckoutHosts[i]))
                {
                    (failures ??= []).Add(
                        $"BeamOptions.CheckoutHosts entry {i} must be a plain ASCII DNS host name (no scheme, port, path, trailing dot or wildcard).");
                }
            }
        }

        return failures is null ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}

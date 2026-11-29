using Microsoft.Extensions.Options;

namespace Themia.Pdf.Typst;

internal sealed class ThemiaTypstOptionsValidator : IValidateOptions<ThemiaTypstOptions>
{
    public ValidateOptionsResult Validate(string? name, ThemiaTypstOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.ExecutablePath) || !File.Exists(options.ExecutablePath))
            return ValidateOptionsResult.Fail("ThemiaTypstOptions.ExecutablePath must point at an existing typst binary.");
        if (string.IsNullOrWhiteSpace(options.ExpectedVersion))
            return ValidateOptionsResult.Fail("ThemiaTypstOptions.ExpectedVersion must be the pinned 'typst --version' line.");
        if (options.Timeout <= TimeSpan.Zero)
            return ValidateOptionsResult.Fail("ThemiaTypstOptions.Timeout must be positive.");
        if (options.MaxConcurrency < 1)
            return ValidateOptionsResult.Fail("ThemiaTypstOptions.MaxConcurrency must be at least 1.");
        if (options.MaxPdfBytes < 1)
            return ValidateOptionsResult.Fail("ThemiaTypstOptions.MaxPdfBytes must be positive.");
        return ValidateOptionsResult.Success;
    }
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Themia.Pdf.Typst.Tests;

public sealed class OptionsAndFontTests
{
    // Changing the bundled font files changes every PDF, so this pin makes that a deliberate edit.
    // typst-assets.manifest pins the same bytes; CI keeps that file append-only against the base branch.
    private const string PinnedFontHashPrefix = "9c1ced58e04c";

    private static ValidateOptionsResult Validate(Action<ThemiaTypstOptions> change)
    {
        using var fake = FakeTypst.Succeeding();
        var options = fake.Options();
        change(options);
        return new ThemiaTypstOptionsValidator().Validate(null, options);
    }

    [Fact]
    public void Validate_ShouldSucceed_WhenOptionsAreUsable() => Assert.True(Validate(_ => { }).Succeeded);

    [Fact]
    public void Validate_ShouldFail_WhenTheBinaryDoesNotExist() =>
        Assert.True(Validate(o => o.ExecutablePath = "/nonexistent/typst").Failed);

    [Fact]
    public void Validate_ShouldFail_WhenExpectedVersionIsEmpty() =>
        Assert.True(Validate(o => o.ExpectedVersion = " ").Failed);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_ShouldFail_WhenMaxConcurrencyIsBelowOne(int value) =>
        Assert.True(Validate(o => o.MaxConcurrency = value).Failed);

    [Fact]
    public void Validate_ShouldFail_WhenTimeoutIsNotPositive() =>
        Assert.True(Validate(o => o.Timeout = TimeSpan.Zero).Failed);

    [Fact]
    public void AddThemiaTypst_ShouldFailOptionsResolution_WhenTheBinaryIsMissing()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddThemiaTypst(o =>
        {
            o.ExecutablePath = "/nonexistent/typst";
            o.ExpectedVersion = FakeTypst.Version;
        });
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ThemiaTypstOptions>>().Value);
    }

    [Fact]
    public void AddThemiaTypst_ShouldResolveTheRenderer_WhenOptionsAreValid()
    {
        using var fake = FakeTypst.Succeeding();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddThemiaTypst(o =>
        {
            o.ExecutablePath = fake.Script;
            o.ExpectedVersion = FakeTypst.Version;
        });
        using var provider = services.BuildServiceProvider();

        Assert.IsType<TypstPdfRenderer>(provider.GetRequiredService<ITypstPdfRenderer>());
    }

    [Fact]
    public void TypstFonts_ShouldHashToThePinnedValue() => Assert.Equal(PinnedFontHashPrefix, TypstFonts.HashPrefix);
}

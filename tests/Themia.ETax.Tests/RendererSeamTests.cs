using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Themia.ETax.Tests;

public sealed class RendererSeamTests
{
    private sealed class SpyRenderer(Func<string, bool> supports) : ITaxDocumentPdfRenderer
    {
        public List<(string Version, TaxDocumentMarker Marker)> Calls { get; } = [];

        public Exception? Throw { get; set; }

        public bool Supports(string templateVersion) => supports(templateVersion);

        public Task<TaxDocumentRender> RenderForSellerAsync(
            string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default)
        {
            Calls.Add((templateVersion, marker));
            return Throw is null
                ? Task.FromResult(new TaxDocumentRender([1, 2, 3], new string('a', 64), "spy|1"))
                : Task.FromException<TaxDocumentRender>(Throw);
        }
    }

    private static TaxDocumentSender SenderWith(Flow flow, ITaxDocumentPdfRenderer renderer) =>
        new(flow.Store, flow.Mailer, flow.Failures, renderer, flow.Options, flow.Clock, new CapturingLogger<TaxDocumentSender>(flow.Logs));

    private static TaxDocumentService ServiceWith(Flow flow, ITaxDocumentPdfRenderer renderer) =>
        new(flow.Store, flow.Numbers, renderer, new TaxDocumentValidationOptions(), new TaxDocumentTemplateOptions(),
            new OptionsTaxDocumentLogoSource(new TaxDocumentTemplateOptions()), flow.Clock, new CapturingLogger<TaxDocumentService>(flow.Logs));

    [Fact]
    public async Task RunOnceAsync_ShouldRenderTheOriginalThroughTheSeam_WhenAnotherRendererIsGiven()
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();
        var spy = new SpyRenderer(_ => true);

        await SenderWith(flow, spy).RunOnceAsync();

        Assert.Equal([(doc.TemplateVersion, TaxDocumentMarker.Original)], spy.Calls);
        Assert.Empty(flow.Pdf.Htmls);
        Assert.Equal("spy|1", (await flow.InMemory.GetEvidenceAsync(doc.Id)).Single().RendererVersion);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldRetryAsRenderError_WhenTheSeamThrows()
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();
        var spy = new SpyRenderer(_ => true) { Throw = new TimeoutException("typst timed out") };

        await SenderWith(flow, spy).RunOnceAsync();

        var row = await flow.GetAsync(doc.Id);
        Assert.Equal(TaxDocumentState.Issued, row.State);
        Assert.Equal("render_error", row.LastErrorCode);
        Assert.Empty(flow.Mailer.Sent);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldFailAtOnce_WhenTheRendererDoesNotSupportTheVersion()
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();
        var spy = new SpyRenderer(_ => false);

        await SenderWith(flow, spy).RunOnceAsync();

        Assert.Equal("template_unsupported", (await flow.GetAsync(doc.Id)).LastErrorCode);
        Assert.Empty(spy.Calls);
    }

    [Theory]
    [InlineData(false, TaxDocumentMarker.Copy)]
    [InlineData(true, TaxDocumentMarker.CancelledCopy)]
    public async Task RenderCopyAsync_ShouldRenderThroughTheSeam_WithTheMarkerOfTheState(bool cancelled, TaxDocumentMarker marker)
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();
        if (cancelled)
            flow.InMemory.Replace(doc.Id, r => r with { State = TaxDocumentState.Cancelled });
        var spy = new SpyRenderer(_ => true);

        var render = await ServiceWith(flow, spy).RenderCopyAsync(doc.Id, Flow.Seller);

        Assert.NotNull(render);
        Assert.Equal([(doc.TemplateVersion, marker)], spy.Calls);
    }

    [Fact]
    public async Task RenderCopyAsync_ShouldLetTheFailurePropagate_WhenTheSeamThrows()
    {
        var flow = new Flow();
        var doc = await flow.IssuedAsync();
        var spy = new SpyRenderer(_ => true) { Throw = new InvalidOperationException("typst failed") };

        await Assert.ThrowsAsync<InvalidOperationException>(() => ServiceWith(flow, spy).RenderCopyAsync(doc.Id, Flow.Seller));
    }

    [Fact]
    public void Service_ShouldThrowAtConstruction_WhenTheRendererCannotPrintTheConfiguredVersion()
    {
        var flow = new Flow();

        var ex = Assert.Throws<InvalidOperationException>(() => ServiceWith(flow, new SpyRenderer(_ => false)));

        Assert.Contains(TaxDocumentTemplates.CurrentVersion, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddThemiaETaxRendering_ShouldRegisterTheChromiumRendererAsTheDefaultSeam()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddThemiaETaxRendering();
        using var sp = services.BuildServiceProvider();

        Assert.Same(sp.GetRequiredService<TaxDocumentRenderer>(), sp.GetRequiredService<ITaxDocumentPdfRenderer>());
    }

    [Fact]
    public void AddThemiaETaxRendering_ShouldKeepTheAdoptersRenderer_WhenItIsRegisteredFirst()
    {
        var spy = new SpyRenderer(_ => true);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITaxDocumentPdfRenderer>(spy);
        services.AddThemiaETaxRendering();
        using var sp = services.BuildServiceProvider();

        Assert.Same(spy, sp.GetRequiredService<ITaxDocumentPdfRenderer>());
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("7", true)]
    [InlineData("typst/v2", false)]
    [InlineData("999", false)]
    public void Supports_ShouldMatchTheChromiumVersions_WhenTheDefaultRendererIsAsked(string version, bool expected) =>
        Assert.Equal(expected, new Flow().Renderer.Supports(version));
}

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Themia.ETax.Typst;
using Themia.Pdf.Typst;
using Xunit;

namespace Themia.ETax.Tests;

/// <summary>
/// Runs the shipped modules with the real pinned typst. Needs TYPST_PATH; CI sets THEMIA_REQUIRE_TYPST=1, which turns a missing binary into a failure.
/// </summary>
[Trait("Category", "Integration")]
public sealed class TypstRealRenderTests
{
    private const string PinnedVersion = "typst 0.15.1 (9dfd3a08)";
    private const string RendererVersionColumnWidth = "200";   // propertiezy "RendererVersion" varchar(200)

    // A 1x1 PNG: a real image, so typst decodes it.
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed class Logos(TaxDocumentLogo logo) : ITaxDocumentLogoSource
    {
        public Task<TaxDocumentLogo?> GetCurrentAsync(string sellerId, CancellationToken ct = default) => Task.FromResult<TaxDocumentLogo?>(logo);
        public Task<TaxDocumentLogo?> FindAsync(string sellerId, string sha256, CancellationToken ct = default) => Task.FromResult<TaxDocumentLogo?>(logo);
    }

    /// <summary>The numbered calls fail like a timed-out typst process; the others reach the real renderer.</summary>
    private sealed class FlakyTypst(ITypstPdfRenderer inner, params int[] failOnCalls) : ITypstPdfRenderer
    {
        private int _calls;

        public Task<TypstRenderResult> RenderAsync(TypstDocument document, CancellationToken ct = default) =>
            failOnCalls.Contains(Interlocked.Increment(ref _calls)) ? throw new TimeoutException("typst timed out") : inner.RenderAsync(document, ct);
    }

    private sealed class TypstFlow
    {
        public TypstFlow(ITaxDocumentPdfRenderer renderer, ITaxDocumentLogoSource logos)
        {
            var templates = new TaxDocumentTemplateOptions { TemplateVersion = "tax/v2" };
            var catalog = new TypstTaxDocumentTemplateCatalog();
            Service = new TaxDocumentService(Store, Numbers, renderer, new TaxDocumentValidationOptions(), templates, logos, catalog, Clock,
                NullLogger<TaxDocumentService>.Instance);
            Sender = new TaxDocumentSender(Store, Mailer, new RecordingFailureHandler(), renderer, Options, Clock, NullLogger<TaxDocumentSender>.Instance);
        }

        public TaxDocumentSendOptions Options { get; } = new() { RevenueDepartmentAddress = "rd@example.test" };
        public ManualTimeProvider Clock { get; } = new(Flow.Start);
        public InMemoryTaxDocumentStore Store { get; } = new();
        public FakeNumberSource Numbers { get; } = new();
        public ScriptedMailer Mailer { get; } = new();
        public TaxDocumentService Service { get; }
        public TaxDocumentSender Sender { get; }

        public async Task<TaxDocumentRecord> IssuedAsync(string source, TaxDocumentSnapshot snapshot)
        {
            await using var tx = new InMemoryTaxDocumentStore.FakeTransaction();
            var result = await Service.IssueAsync(tx, new IssueTaxDocumentRequest
            {
                Key = new TaxDocumentKey(snapshot.Kind, source),
                SellerId = Flow.Seller,
                Snapshot = snapshot,
                BuyerEmail = "buyer@example.test",
            });
            Assert.Equal(TaxDocumentIssueOutcome.Issued, result.Outcome);
            tx.Commit();
            return (await Store.GetAsync(null, result.DocumentId!.Value, Flow.Seller))!;
        }

        public async Task<TaxDocumentRecord> GetAsync(Guid id) => (await Store.GetAsync(null, id, Flow.Seller))!;

        public async Task RunDueAsync()
        {
            Clock.Advance(Options.MaxBackoff);
            await Sender.RunOnceAsync();
        }
    }

    private static bool TryGetTypst(out string path)
    {
        path = Environment.GetEnvironmentVariable("TYPST_PATH") ?? "";
        if (File.Exists(path))
            return true;
        Assert.True(Environment.GetEnvironmentVariable("THEMIA_REQUIRE_TYPST") != "1",
            "THEMIA_REQUIRE_TYPST=1 but TYPST_PATH does not point at a typst binary.");
        return false;
    }

    private static ServiceProvider RealTypst(string path) => new ServiceCollection()
        .AddLogging()
        .AddThemiaTypst(o => { o.ExecutablePath = path; o.ExpectedVersion = PinnedVersion; })
        .BuildServiceProvider();

    private static TaxDocumentSnapshot Credit() => Samples.AdjustmentNote(TaxDocumentKind.CreditNote, 214_000, 107_000);

    [Fact]
    public async Task RendererVersion_ShouldFitTheStoredColumn()
    {
        if (!TryGetTypst(out var path))
            return;
        using var host = RealTypst(path);
        var typst = host.GetRequiredService<ITypstPdfRenderer>();
        var renderer = new TypstTaxDocumentRenderer(typst, new Logos(new TaxDocumentLogo(PngBytes)));

        var render = await renderer.RenderForSellerAsync("seller-1", Samples.Receipt(), "tax/v2", TaxDocumentMarker.Original);

        Assert.StartsWith(PinnedVersion, render.RendererVersion, StringComparison.Ordinal);
        Assert.True(render.RendererVersion.Length <= int.Parse(RendererVersionColumnWidth, System.Globalization.CultureInfo.InvariantCulture), render.RendererVersion);
    }

    [Theory]
    [InlineData("tax/v2", TaxDocumentMarker.Copy)]
    [InlineData("tax/v2", TaxDocumentMarker.CancelledCopy)]
    [InlineData("taxnote/v2", TaxDocumentMarker.Copy)]
    [InlineData("taxnote/v2", TaxDocumentMarker.CancelledCopy)]
    public async Task Render_ShouldGiveTheSameBytesTwice_WithALogo(string version, TaxDocumentMarker marker)
    {
        if (!TryGetTypst(out var path))
            return;
        var logo = new TaxDocumentLogo(PngBytes);
        using var host = RealTypst(path);
        var typst = host.GetRequiredService<ITypstPdfRenderer>();
        var renderer = new TypstTaxDocumentRenderer(typst, new Logos(logo));
        var snapshot = (version == "tax/v2" ? Samples.Receipt() : Credit()) with { LogoSha256 = logo.Sha256 };

        var first = await renderer.RenderForSellerAsync("seller-1", snapshot, version, marker);
        var second = await renderer.RenderForSellerAsync("seller-1", snapshot, version, marker);

        Assert.Equal(first.Pdf, second.Pdf);
        Assert.Equal(first.PdfSha256, second.PdfSha256);
        Assert.Equal(first.RendererVersion, second.RendererVersion);
    }

    [Fact]
    public async Task Render_ShouldPrintEveryPaymentMethodDifferently_AsTheCatalogClaims()
    {
        if (!TryGetTypst(out var path))
            return;
        using var host = RealTypst(path);
        var typst = host.GetRequiredService<ITypstPdfRenderer>();
        var renderer = new TypstTaxDocumentRenderer(typst, new Logos(new TaxDocumentLogo(PngBytes)));

        var hashes = new List<string>();
        foreach (var method in Enum.GetValues<TaxPaymentMethod>())
        {
            var snapshot = Samples.Receipt() with { Payment = new TaxPayment { Method = method, Date = new DateOnly(2026, 10, 14) } };
            hashes.Add((await renderer.RenderForSellerAsync("seller-1", snapshot, "tax/v2", TaxDocumentMarker.Original)).PdfSha256);
        }

        Assert.Equal(hashes.Count, hashes.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Render_ShouldPrintTheDiscount_AsTheCatalogClaims()
    {
        if (!TryGetTypst(out var path))
            return;
        using var host = RealTypst(path);
        var typst = host.GetRequiredService<ITypstPdfRenderer>();
        var renderer = new TypstTaxDocumentRenderer(typst, new Logos(new TaxDocumentLogo(PngBytes)));
        var discounted = Samples.Receipt() with { Discount = new TaxDocumentDiscount { Description = "Credit applied", AmountExVatSatang = 1_000 } };

        var plain = await renderer.RenderForSellerAsync("seller-1", Samples.Receipt(), "tax/v2", TaxDocumentMarker.Original);
        var withDiscount = await renderer.RenderForSellerAsync("seller-1", discounted, "tax/v2", TaxDocumentMarker.Original);

        Assert.NotEqual(plain.PdfSha256, withDiscount.PdfSha256);
    }

    [Fact]
    public async Task Sender_ShouldResendIdenticalReceiptBytes_AfterATransientRenderFailureAndAMailFailure_WithALogo()
    {
        if (!TryGetTypst(out var path))
            return;
        var logo = new TaxDocumentLogo(PngBytes);
        using var host = RealTypst(path);
        var real = host.GetRequiredService<ITypstPdfRenderer>();
        var flow = NewFlow(new FlakyTypst(real, 1), logo);
        var doc = await flow.IssuedAsync("pay_1", Samples.Receipt());
        flow.Mailer.Then(() => TaxDocumentSendResult.Transient("smtp_4xx"));

        await flow.RunDueAsync();    // typst times out: a retried render_error, nothing mailed
        Assert.Equal("render_error", (await flow.GetAsync(doc.Id)).LastErrorCode);
        Assert.Empty(flow.Mailer.Sent);
        await flow.RunDueAsync();    // renders, the mail fails
        await flow.RunDueAsync();    // renders again: the evidence check must see the same bytes

        AssertResentIdentically(flow, await flow.GetAsync(doc.Id));
        Assert.Contains(logo.Sha256, (await flow.GetAsync(doc.Id)).SnapshotJson, StringComparison.Ordinal);
        Assert.Equal(2, (await flow.Store.GetEvidenceAsync(doc.Id)).Count);
    }

    [Fact]
    public async Task Sender_ShouldResendIdenticalNoteBytes_AfterATransientRenderFailureAndAMailFailure_WithALogo()
    {
        if (!TryGetTypst(out var path))
            return;
        var logo = new TaxDocumentLogo(PngBytes);
        using var host = RealTypst(path);
        var real = host.GetRequiredService<ITypstPdfRenderer>();
        var flow = NewFlow(new FlakyTypst(real, 2), logo);    // call 1 sends the receipt the note refers to; call 2 is the note's first render
        var receipt = await flow.IssuedAsync("pay_1", Samples.Receipt());
        await flow.RunDueAsync();
        Assert.Equal(TaxDocumentState.Sent, (await flow.GetAsync(receipt.Id)).State);
        flow.Mailer.Sent.Clear();
        var note = await flow.IssuedAsync("refund_1", NoteOf(receipt));
        flow.Mailer.Then(() => TaxDocumentSendResult.Transient("smtp_4xx"));

        await flow.RunDueAsync();    // typst times out
        await flow.RunDueAsync();    // renders, the mail fails
        await flow.RunDueAsync();    // renders again

        AssertResentIdentically(flow, await flow.GetAsync(note.Id));
        Assert.Equal(2, (await flow.Store.GetEvidenceAsync(note.Id)).Count);
    }

    private static TypstFlow NewFlow(ITypstPdfRenderer typst, TaxDocumentLogo logo)
    {
        var logos = new Logos(logo);
        return new TypstFlow(
            new CompositeTaxDocumentRenderer(new TypstTaxDocumentRenderer(typst, logos), new TaxDocumentRenderer(new FakePdfRenderer(), logos)), logos);
    }

    private static void AssertResentIdentically(TypstFlow flow, TaxDocumentRecord row)
    {
        Assert.Equal(TaxDocumentState.Sent, row.State);
        Assert.Equal(2, flow.Mailer.Sent.Count);
        Assert.Equal(flow.Mailer.Sent[0].Pdf, flow.Mailer.Sent[1].Pdf);
    }

    private static TaxDocumentSnapshot NoteOf(TaxDocumentRecord receipt) => Credit() with
    {
        Note = Credit().Note! with
        {
            OriginalDocumentId = receipt.Id,
            OriginalDocumentNumber = receipt.DocumentNumber,
            OriginalIssueDate = receipt.IssueDate,
        },
    };
}

using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Themia.ETax.Typst;
using Xunit;

namespace Themia.ETax.Tests;

public sealed class TaxDocumentTypstDataAbbreviatedV1Tests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private static TaxDocumentSnapshot AbbreviatedReceipt(bool withPayment = true)
    {
        var baseReceipt = Samples.Receipt();
        return baseReceipt with
        {
            Form = TaxDocumentForm.Abbreviated,
            Buyer = new TaxParty
            {
                Name = "สมชาย ใจดี",
                TaxId = Samples.BuyerTaxId,
                Address = "99 สุขุมวิท กรุงเทพฯ",
            },
            Totals = baseReceipt.Totals with
            {
                WithheldSatang = 0,
                NetReceivedSatang = baseReceipt.Totals.InclVatSatang,
            },
            Payment = withPayment ? new TaxPayment { Method = TaxPaymentMethod.Card, Date = new DateOnly(2026, 10, 14) } : null,
        };
    }

    private sealed class SelectiveRenderer(Func<string, bool> supports) : ITaxDocumentPdfRenderer
    {
        public bool Supports(string templateVersion) => supports(templateVersion);

        public Task<TaxDocumentRender> RenderForSellerAsync(
            string sellerId, TaxDocumentSnapshot snapshot, string templateVersion, TaxDocumentMarker marker, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    [Fact]
    public void ForTaxAbbreviatedV1_ShouldStripBuyerPii_AndOverrideTitleToAbbreviated()
    {
        var data = TaxDocumentTypstData.ForTaxAbbreviatedV1(AbbreviatedReceipt());

        using var doc = JsonDocument.Parse(data.DataJson);
        var root = doc.RootElement;
        Assert.False(root.TryGetProperty("buyer", out _));
        Assert.DoesNotContain("สมชาย", data.DataJson, StringComparison.Ordinal);
        Assert.DoesNotContain(Samples.BuyerTaxId, data.DataJson, StringComparison.Ordinal);
        Assert.DoesNotContain("สุขุมวิท", data.DataJson, StringComparison.Ordinal);
        Assert.Equal("ใบกำกับภาษีอย่างย่อ/ใบเสร็จรับเงิน", root.GetProperty("titleTh").GetString());
        Assert.Equal("Abbreviated Tax Invoice / Receipt", root.GetProperty("titleEn").GetString());
        Assert.False(root.GetProperty("cancelled").GetBoolean());
        Assert.True(root.GetProperty("payment").GetProperty("card").GetBoolean());
        Assert.Equal(new DateTimeOffset(2026, 10, 14, 0, 0, 0, TimeSpan.Zero), data.CreationTimestampUtc);
        Assert.DoesNotContain("สมชาย", data.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ForTaxAbbreviatedV1_ShouldApplyEmptyPayment_WhenPaymentIsNull()
    {
        var data = TaxDocumentTypstData.ForTaxAbbreviatedV1(AbbreviatedReceipt(withPayment: false));

        using var doc = JsonDocument.Parse(data.DataJson);
        var payment = doc.RootElement.GetProperty("payment");
        Assert.False(payment.GetProperty("cash").GetBoolean());
        Assert.False(payment.GetProperty("transfer").GetBoolean());
        Assert.False(payment.GetProperty("card").GetBoolean());
        Assert.False(payment.GetProperty("mobileBanking").GetBoolean());
        Assert.False(payment.GetProperty("wallet").GetBoolean());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("date").ValueKind);
    }

    [Fact]
    public void ForTaxAbbreviatedV1_ShouldSetCancelled_AndPreserveReplacement()
    {
        var snapshot = AbbreviatedReceipt() with
        {
            Replacement = new TaxDocumentReplacement
            {
                ReplacesDocumentId = Guid.NewGuid(),
                OriginalDocumentNumber = "RTA-2026-000001",
                OriginalIssueDate = new DateOnly(2026, 10, 13),
                Reason = "correction",
            },
        };

        var data = TaxDocumentTypstData.ForTaxAbbreviatedV1(snapshot, TaxDocumentMarker.CancelledCopy);

        using var doc = JsonDocument.Parse(data.DataJson);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("cancelled").GetBoolean());
        Assert.Equal("RTA-2026-000001", root.GetProperty("replacement").GetProperty("number").GetString());
    }

    [Fact]
    public void ForTaxAbbreviatedV1_ShouldRefuseNotes_FullForm_Discount_Logo_AndWithholding()
    {
        var logo = new TaxDocumentLogo(PngBytes);
        Assert.Throws<ArgumentNullException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(null!));
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(Samples.Receipt()));
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(Samples.AdjustmentNote(TaxDocumentKind.CreditNote, 200_000, 100_000) with { Form = TaxDocumentForm.Abbreviated }));
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(Samples.AdjustmentNote(TaxDocumentKind.DebitNote, 100_000, 200_000) with { Form = TaxDocumentForm.Abbreviated }));
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(AbbreviatedReceipt() with { Discount = new TaxDocumentDiscount { Description = "Promo", AmountExVatSatang = 1_000 } }));
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(AbbreviatedReceipt() with { LogoSha256 = logo.Sha256 }));
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(AbbreviatedReceipt() with { Totals = AbbreviatedReceipt().Totals with { WithheldSatang = 1_000, NetReceivedSatang = AbbreviatedReceipt().Totals.InclVatSatang - 1_000 } }));
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxAbbreviatedV1(AbbreviatedReceipt(), (TaxDocumentMarker)99));
    }

    [Fact]
    public void TaxDocumentService_Ctor_ShouldFailWhenRendererDoesNotSupportTaxAbbV1_AndAllowLogoOnTaxV2()
    {
        var logo = new TaxDocumentLogo(PngBytes);
        var templates = new TaxDocumentTemplateOptions { TemplateVersion = "tax/v2", Logo = logo };
        var catalog = new TypstTaxDocumentTemplateCatalog();
        var missingAbb = new SelectiveRenderer(v => v is "tax/v2" or "taxnote/v2");
        var allTypst = new SelectiveRenderer(v => v is "tax/v2" or "taxabb/v1" or "taxnote/v2");

        var ex = Assert.Throws<InvalidOperationException>(() => new TaxDocumentService(
            new InMemoryTaxDocumentStore(),
            new FakeNumberSource(),
            missingAbb,
            new TaxDocumentValidationOptions(),
            templates,
            new OptionsTaxDocumentLogoSource(templates),
            catalog,
            TimeProvider.System,
            NullLogger<TaxDocumentService>.Instance));
        Assert.Contains("taxabb/v1", ex.Message, StringComparison.Ordinal);

        var service = new TaxDocumentService(
            new InMemoryTaxDocumentStore(),
            new FakeNumberSource(),
            allTypst,
            new TaxDocumentValidationOptions(),
            templates,
            new OptionsTaxDocumentLogoSource(templates),
            catalog,
            TimeProvider.System,
            NullLogger<TaxDocumentService>.Instance);
        Assert.NotNull(service);
    }

    [Fact]
    public async Task TaxDocumentService_IssueAsync_ShouldStampTaxAbbV1_ForAbbreviatedReceipt()
    {
        var store = new InMemoryTaxDocumentStore();
        var templates = new TaxDocumentTemplateOptions { TemplateVersion = "tax/v2", Logo = new TaxDocumentLogo(PngBytes) };
        var service = new TaxDocumentService(
            store,
            new FakeNumberSource(),
            new SelectiveRenderer(v => v is "tax/v2" or "taxabb/v1" or "taxnote/v2"),
            new TaxDocumentValidationOptions(),
            templates,
            new OptionsTaxDocumentLogoSource(templates),
            new TypstTaxDocumentTemplateCatalog(),
            TimeProvider.System,
            NullLogger<TaxDocumentService>.Instance);

        await using var tx = new InMemoryTaxDocumentStore.FakeTransaction();
        var result = await service.IssueAsync(tx, new IssueTaxDocumentRequest
        {
            Key = new TaxDocumentKey(TaxDocumentKind.TaxInvoiceReceipt, "abb_1"),
            SellerId = "seller-1",
            Snapshot = AbbreviatedReceipt(),
        });
        Assert.Equal(TaxDocumentIssueOutcome.Issued, result.Outcome);
        var stored = await store.GetAsync(tx, result.DocumentId!.Value, "seller-1");
        Assert.Equal(TypstTaxDocumentTemplateCatalog.AbbreviatedVersion, stored!.TemplateVersion);
        Assert.DoesNotContain("logoSha256", stored.SnapshotJson, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TaxDocumentKind.CreditNote)]
    [InlineData(TaxDocumentKind.DebitNote)]
    public async Task TaxDocumentService_IssueAsync_ShouldReturnValidationFailed_ForAbbreviatedNotesUnderTaxV2(TaxDocumentKind kind)
    {
        var store = new InMemoryTaxDocumentStore();
        var numbers = new FakeNumberSource();
        var templates = new TaxDocumentTemplateOptions { TemplateVersion = "tax/v2" };
        var service = new TaxDocumentService(
            store,
            numbers,
            new SelectiveRenderer(v => v is "tax/v2" or "taxabb/v1" or "taxnote/v2"),
            new TaxDocumentValidationOptions(),
            templates,
            new OptionsTaxDocumentLogoSource(templates),
            new TypstTaxDocumentTemplateCatalog(),
            TimeProvider.System,
            NullLogger<TaxDocumentService>.Instance);

        var note = Samples.AdjustmentNote(kind, kind == TaxDocumentKind.CreditNote ? 200_000 : 100_000, kind == TaxDocumentKind.CreditNote ? 100_000 : 200_000) with
        {
            Form = TaxDocumentForm.Abbreviated,
        };

        await using var tx = new InMemoryTaxDocumentStore.FakeTransaction();
        var result = await service.IssueAsync(tx, new IssueTaxDocumentRequest
        {
            Key = new TaxDocumentKey(kind, $"abb_note_{kind}"),
            SellerId = "seller-1",
            Snapshot = note,
        });

        Assert.Equal(TaxDocumentIssueOutcome.ValidationFailed, result.Outcome);
        Assert.Contains(result.Errors, e => e.Code == TaxDocumentValidationCode.NotAllowed && e.Field == "form");
        Assert.Equal(0, numbers.Calls);
    }
}

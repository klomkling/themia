using System.Text.Json;
using Xunit;

namespace Themia.ETax.Tests;

public class TaxDocumentTypstDataTests
{
    private static TaxDocumentSnapshot Receipt() => Samples.Receipt() with
    {
        Payment = new TaxPayment { Method = TaxPaymentMethod.Transfer, Date = new DateOnly(2026, 10, 14) },
    };

    private static JsonElement Parse(TaxDocumentTypstData data) => JsonDocument.Parse(data.DataJson).RootElement;

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenSnapshotIsNull() =>
        Assert.Throws<ArgumentNullException>(() => TaxDocumentTypstData.ForTaxV1(null!));

    [Fact]
    public void ForTaxV1_ShouldCarryDisplayStrings_WhenReceipt()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxV1(Receipt()));

        Assert.Equal("TAX-2026-000001", root.GetProperty("documentNumber").GetString());
        Assert.Equal("14/10/2569", root.GetProperty("issueDate").GetString());
        Assert.Equal("ต้นฉบับ", root.GetProperty("markerTh").GetString());
        Assert.Equal("1,070.00", root.GetProperty("totals").GetProperty("total").GetString());
        Assert.True(root.GetProperty("payment").GetProperty("transfer").GetBoolean());
        Assert.Single(root.GetProperty("pages").EnumerateArray());
    }

    [Fact]
    public void ForTaxV1_ShouldBeDeterministic_WhenCalledTwice()
    {
        var first = TaxDocumentTypstData.ForTaxV1(Receipt());
        var second = TaxDocumentTypstData.ForTaxV1(Receipt());

        Assert.Equal(first, second);
    }

    [Fact]
    public void ForTaxV1_ShouldUseIssueDateAtMidnightUtc_WhenBuilt()
    {
        var data = TaxDocumentTypstData.ForTaxV1(Receipt());

        Assert.Equal(new DateTimeOffset(2026, 10, 14, 0, 0, 0, TimeSpan.Zero), data.CreationTimestampUtc);
    }

    [Fact]
    public void ForTaxV1_ShouldPrintCopyMarker_WhenMarkerIsCopy()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxV1(Receipt(), TaxDocumentMarker.Copy));

        Assert.Equal("สำเนา", root.GetProperty("markerTh").GetString());
    }

    [Fact]
    public void ForTaxV1_ShouldWriteAllFalsePayment_WhenReceiptHasNoPayment()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxV1(Receipt() with { Payment = null }));

        var payment = root.GetProperty("payment");
        Assert.Equal(JsonValueKind.Object, payment.ValueKind);
        Assert.False(payment.GetProperty("cash").GetBoolean());
        Assert.False(payment.GetProperty("transfer").GetBoolean());
        Assert.False(payment.GetProperty("card").GetBoolean());
        Assert.False(payment.GetProperty("mobileBanking").GetBoolean());
        Assert.False(payment.GetProperty("wallet").GetBoolean());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("date").ValueKind);
    }

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenCreditNote() =>
        AssertUnsupported(Samples.FullCancellationCreditNote(), "credit");

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenDebitNote() =>
        AssertUnsupported(Samples.AdjustmentNote(TaxDocumentKind.DebitNote, 100_000, 120_000), "debit");

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenAbbreviatedForm() =>
        AssertUnsupported(Receipt() with { Form = TaxDocumentForm.Abbreviated }, "abbreviated");

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenSnapshotHasLogo() =>
        AssertUnsupported(Receipt() with { LogoSha256 = new string('a', 64) }, "logo");

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenSnapshotIsReplacement() =>
        AssertUnsupported(
            Receipt() with
            {
                Replacement = new TaxDocumentReplacement
                {
                    ReplacesDocumentId = Guid.NewGuid(),
                    OriginalDocumentNumber = "TAX-2026-000000",
                    OriginalIssueDate = new DateOnly(2026, 10, 1),
                    Reason = "typo",
                },
            },
            "replacement");

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenMarkerIsCancelledCopy()
    {
        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV1(Receipt(), TaxDocumentMarker.CancelledCopy));

        Assert.Contains("cancelled", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenKindIsNotDefined() =>
        AssertUnsupported(Receipt() with { Kind = (TaxDocumentKind)99 }, "kind, form or marker");

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenFormIsNotDefined() =>
        AssertUnsupported(Receipt() with { Form = (TaxDocumentForm)99 }, "kind, form or marker");

    [Fact]
    public void ForTaxV1_ShouldThrow_WhenMarkerIsNotDefined()
    {
        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV1(Receipt(), (TaxDocumentMarker)99));

        Assert.Contains("kind, form or marker", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToString_ShouldNotPrintBuyerData_WhenFormatted()
    {
        var data = TaxDocumentTypstData.ForTaxV1(Receipt());

        Assert.DoesNotContain(Receipt().Buyer.Name, data.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("DataJson", data.ToString(), StringComparison.Ordinal);
    }

    private static void AssertUnsupported(TaxDocumentSnapshot snapshot, string keyword)
    {
        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV1(snapshot));

        Assert.Contains(keyword, ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}

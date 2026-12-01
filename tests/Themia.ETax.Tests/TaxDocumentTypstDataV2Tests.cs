using System.Text.Json;
using Xunit;

namespace Themia.ETax.Tests;

public class TaxDocumentTypstDataV2Tests
{
    private static TaxDocumentSnapshot Receipt() => Samples.Receipt() with
    {
        Payment = new TaxPayment { Method = TaxPaymentMethod.Transfer, Date = new DateOnly(2026, 10, 14) },
    };

    private static TaxDocumentReplacement Replacement() => new()
    {
        ReplacesDocumentId = Guid.NewGuid(),
        OriginalDocumentNumber = "TAX-2026-000000",
        OriginalIssueDate = new DateOnly(2026, 10, 1),
        Reason = "typo",
    };

    private static JsonElement Parse(TaxDocumentTypstData data) => JsonDocument.Parse(data.DataJson).RootElement;

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenSnapshotIsNull() =>
        Assert.Throws<ArgumentNullException>(() => TaxDocumentTypstData.ForTaxV2(null!));

    [Theory]
    [InlineData(TaxDocumentMarker.Original)]
    [InlineData(TaxDocumentMarker.Copy)]
    public void ForTaxV2_ShouldEqualForTaxV1_WhenSnapshotHasNoReplacement(TaxDocumentMarker marker) =>
        Assert.Equal(TaxDocumentTypstData.ForTaxV1(Receipt(), marker), TaxDocumentTypstData.ForTaxV2(Receipt(), marker));

    [Fact]
    public void ForTaxV2_ShouldCarryReplacementReference_WhenSnapshotIsReplacement()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxV2(Receipt() with { Replacement = Replacement() }));

        var replacement = root.GetProperty("replacement");
        Assert.Equal("TAX-2026-000000", replacement.GetProperty("number").GetString());
        Assert.Equal("01/10/2569", replacement.GetProperty("date").GetString());
    }

    [Fact]
    public void ForTaxV2_ShouldFlagCancelled_WhenMarkerIsCancelledCopy()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxV2(Receipt(), TaxDocumentMarker.CancelledCopy));

        Assert.True(root.GetProperty("cancelled").GetBoolean());
    }

    [Fact]
    public void ForTaxV2_ShouldWriteAllFalsePayment_WhenReceiptHasNoPayment()
    {
        var payment = Parse(TaxDocumentTypstData.ForTaxV2(Receipt() with { Payment = null })).GetProperty("payment");

        Assert.False(payment.GetProperty("cash").GetBoolean());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("date").ValueKind);
    }

    [Fact]
    public void ForTaxV2_ShouldUseIssueDateAtMidnightUtc_WhenBuilt() =>
        Assert.Equal(new DateTimeOffset(2026, 10, 14, 0, 0, 0, TimeSpan.Zero), TaxDocumentTypstData.ForTaxV2(Receipt()).CreationTimestampUtc);

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenCreditNote() =>
        AssertUnsupported(Samples.FullCancellationCreditNote(), "credit note");

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenDebitNote() =>
        AssertUnsupported(Samples.AdjustmentNote(TaxDocumentKind.DebitNote, 100_000, 120_000), "debit note");

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenAbbreviatedForm() =>
        AssertUnsupported(Receipt() with { Form = TaxDocumentForm.Abbreviated }, "abbreviated");

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenSnapshotHasLogo() =>
        AssertUnsupported(Receipt() with { LogoSha256 = new string('a', 64) }, "logo");

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenKindIsNotDefined() =>
        AssertUnsupported(Receipt() with { Kind = (TaxDocumentKind)99 }, "kind, form or marker");

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenFormIsNotDefined() =>
        AssertUnsupported(Receipt() with { Form = (TaxDocumentForm)99 }, "kind, form or marker");

    [Fact]
    public void ForTaxV2_ShouldThrow_WhenMarkerIsNotDefined()
    {
        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV2(Receipt(), (TaxDocumentMarker)99));

        Assert.Contains("kind, form or marker", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ForTaxV1_ShouldStillThrow_WhenSnapshotIsReplacement() =>
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV1(Receipt() with { Replacement = Replacement() }));

    private static void AssertUnsupported(TaxDocumentSnapshot snapshot, string keyword)
    {
        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV2(snapshot));

        Assert.Contains("tax/v2", ex.Message, StringComparison.Ordinal);
        Assert.Contains(keyword, ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}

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
    public void ForTaxV2_ShouldPaginateByTheSpacedBudget_WhereTaxV1FitsOnePage()
    {
        var snapshot = Receipt() with { Lines = [.. Enumerable.Range(1, 20).Select(i => new TaxDocumentLine { Description = $"Item {i}", AmountExVatSatang = 100 })] };

        Assert.Single(Parse(TaxDocumentTypstData.ForTaxV1(snapshot)).GetProperty("pages").EnumerateArray());
        Assert.Equal(3, Parse(TaxDocumentTypstData.ForTaxV2(snapshot)).GetProperty("pages").GetArrayLength());
    }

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

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private static TaxDocumentSnapshot WithLogo(TaxDocumentLogo logo) => Receipt() with { LogoSha256 = logo.Sha256 };

    [Theory]
    [InlineData(true, "logo.png")]
    [InlineData(false, "logo.jpg")]
    public void ForTaxV2_ShouldReferenceTheLogoFile_WhenSnapshotRecordsALogo(bool png, string fileName)
    {
        var logo = new TaxDocumentLogo(png ? PngBytes : JpegBytes);

        var data = TaxDocumentTypstData.ForTaxV2(WithLogo(logo), logo: logo);

        Assert.Equal(fileName, Parse(data).GetProperty("logo").GetString());
        var file = Assert.Single(data.Files!);
        Assert.Equal(fileName, file.Key);
        Assert.Equal(png ? PngBytes : JpegBytes, file.Value);
        Assert.DoesNotContain("Files", data.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ForTaxV2_ShouldCarryNoLogoAndNoFiles_WhenSnapshotHasNoLogo()
    {
        var data = TaxDocumentTypstData.ForTaxV2(Receipt());

        Assert.Equal(JsonValueKind.Null, Parse(data).GetProperty("logo").ValueKind);
        Assert.Null(data.Files);
    }

    [Fact]
    public void ForTaxV2_ShouldThrowLogoException_WhenLogoHashDiffersFromTheSnapshot()
    {
        var recorded = new TaxDocumentLogo(PngBytes);
        var other = new TaxDocumentLogo(JpegBytes);

        var ex = Assert.Throws<TaxDocumentLogoException>(() => TaxDocumentTypstData.ForTaxV2(WithLogo(recorded), logo: other));

        Assert.Equal(recorded.Sha256, ex.LogoSha256);
    }

    [Fact]
    public void ForTaxV2_ShouldThrowLogoException_WhenSnapshotRecordsALogoButNoneIsSupplied()
    {
        var recorded = new TaxDocumentLogo(PngBytes);

        Assert.Throws<TaxDocumentLogoException>(() => TaxDocumentTypstData.ForTaxV2(WithLogo(recorded)));
    }

    [Fact]
    public void ForTaxV2_ShouldThrowArgumentException_WhenALogoIsSuppliedForASnapshotWithoutOne() =>
        Assert.Throws<ArgumentException>(() => TaxDocumentTypstData.ForTaxV2(Receipt(), logo: new TaxDocumentLogo(PngBytes)));

    [Fact]
    public void ForTaxV1_ShouldStillThrow_WhenSnapshotHasLogoAndOneIsSupplied()
    {
        var logo = new TaxDocumentLogo(PngBytes);

        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV1(WithLogo(logo)));
    }

    private static void AssertUnsupported(TaxDocumentSnapshot snapshot, string keyword)
    {
        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxV2(snapshot));

        Assert.Contains("tax/v2", ex.Message, StringComparison.Ordinal);
        Assert.Contains(keyword, ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}

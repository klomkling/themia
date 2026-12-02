using System.Text.Json;
using Xunit;

namespace Themia.ETax.Tests;

public class TaxDocumentTypstDataNoteV2Tests
{
    private static JsonElement Parse(TaxDocumentTypstData data) => JsonDocument.Parse(data.DataJson).RootElement;

    private static TaxDocumentSnapshot Credit() => Samples.AdjustmentNote(TaxDocumentKind.CreditNote, 214_000, 107_000);

    private static TaxDocumentSnapshot WithNote(TaxDocumentSnapshot snapshot, Func<TaxNoteReference, TaxNoteReference> change) =>
        snapshot with { Note = change(snapshot.Note!) };

    [Fact]
    public void ForTaxNoteV2_ShouldThrow_WhenSnapshotIsNull() =>
        Assert.Throws<ArgumentNullException>(() => TaxDocumentTypstData.ForTaxNoteV2(null!));

    [Fact]
    public void ForTaxNoteV2_ShouldDeriveValues_WhenFullCancellation()
    {
        var values = Parse(TaxDocumentTypstData.ForTaxNoteV2(Samples.FullCancellationCreditNote())).GetProperty("noteValues");

        Assert.Equal("fullCancellation", values.GetProperty("mode").GetString());
        Assert.Equal("1,070.00", values.GetProperty("originalValue").GetString());
        Assert.Equal("0.00", values.GetProperty("correctedValue").GetString());
        Assert.Equal("1,040.00", values.GetProperty("refundedNet").GetString());
    }

    [Fact]
    public void ForTaxNoteV2_ShouldCarryIssuerValues_WhenAdjustment()
    {
        var values = Parse(TaxDocumentTypstData.ForTaxNoteV2(Credit())).GetProperty("noteValues");

        Assert.Equal("adjustment", values.GetProperty("mode").GetString());
        Assert.Equal("2,140.00", values.GetProperty("originalValue").GetString());
        Assert.Equal("1,070.00", values.GetProperty("correctedValue").GetString());
        Assert.Equal(JsonValueKind.Null, values.GetProperty("refundedNet").ValueKind);
    }

    [Fact]
    public void ForTaxNoteV2_ShouldWriteNullValues_WhenAdjustmentCarriesNone()
    {
        var snapshot = WithNote(Credit(), n => n with { OriginalValueSatang = null, CorrectedValueSatang = null });

        var values = Parse(TaxDocumentTypstData.ForTaxNoteV2(snapshot)).GetProperty("noteValues");

        Assert.Equal(JsonValueKind.Null, values.GetProperty("originalValue").ValueKind);
        Assert.Equal(JsonValueKind.Null, values.GetProperty("correctedValue").ValueKind);
    }

    [Fact]
    public void ForTaxNoteV2_ShouldCarryOriginalReferenceAndReasons_WhenCreditNote()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxNoteV2(Credit()));

        Assert.Equal("TAX-2026-000001", root.GetProperty("original").GetProperty("number").GetString());
        Assert.True(root.GetProperty("credit").GetBoolean());
        Assert.Single(root.GetProperty("reasons").EnumerateArray(), r => r.GetProperty("on").GetBoolean());
        Assert.Equal(5, root.GetProperty("reasons").GetArrayLength());
    }

    [Fact]
    public void ForTaxNoteV2_ShouldLeaveEveryReasonUnticked_WhenCreditNoteHasNoReasonKind()
    {
        var snapshot = WithNote(Credit(), n => n with { ReasonKind = null });

        var root = Parse(TaxDocumentTypstData.ForTaxNoteV2(snapshot));

        Assert.All(root.GetProperty("reasons").EnumerateArray(), r => Assert.False(r.GetProperty("on").GetBoolean()));
        Assert.Equal("Price correction", root.GetProperty("reasonText").GetString());
    }

    [Fact]
    public void ForTaxNoteV2_ShouldWriteNoReasons_WhenDebitNote()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxNoteV2(Samples.AdjustmentNote(TaxDocumentKind.DebitNote, 100_000, 120_000)));

        Assert.False(root.GetProperty("credit").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("reasons").ValueKind);
    }

    [Fact]
    public void ForTaxNoteV2_ShouldAcceptReplacementAndCancelledCopy_WhenGiven()
    {
        var replacement = new TaxDocumentReplacement
        {
            ReplacesDocumentId = Guid.NewGuid(),
            OriginalDocumentNumber = "CN-2026-000000",
            OriginalIssueDate = new DateOnly(2026, 10, 1),
            Reason = "typo",
        };

        var root = Parse(TaxDocumentTypstData.ForTaxNoteV2(Credit() with { Replacement = replacement }, TaxDocumentMarker.CancelledCopy));

        Assert.True(root.GetProperty("cancelled").GetBoolean());
        Assert.Equal("CN-2026-000000", root.GetProperty("replacement").GetProperty("number").GetString());
    }

    [Fact]
    public void ForTaxNoteV2_ShouldBeDeterministicAndUseIssueDateAtMidnightUtc_WhenBuilt()
    {
        var first = TaxDocumentTypstData.ForTaxNoteV2(Credit());

        Assert.Equal(first, TaxDocumentTypstData.ForTaxNoteV2(Credit()));
        Assert.Equal(new DateTimeOffset(2026, 10, 14, 0, 0, 0, TimeSpan.Zero), first.CreationTimestampUtc);
    }

    [Fact]
    public void ForTaxV1_ShouldNotWriteNoteValues_WhenReceipt()
    {
        var root = Parse(TaxDocumentTypstData.ForTaxV1(Samples.Receipt()));

        Assert.False(root.TryGetProperty("noteValues", out _));
    }

    [Fact]
    public void ForTaxNoteV2_ShouldThrowAndNameForTaxV2_WhenTaxInvoiceReceipt()
    {
        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxNoteV2(Samples.Receipt()));

        Assert.Contains("ForTaxV2", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ToString_ShouldNotPrintBuyerData_WhenFormatted()
    {
        var text = TaxDocumentTypstData.ForTaxNoteV2(Credit()).ToString();

        Assert.DoesNotContain("DataJson", text, StringComparison.Ordinal);
    }

    public static TheoryData<string> RefusedInputs => ["abbreviated", "kind", "form", "mode", "no-note"];

    [Theory]
    [MemberData(nameof(RefusedInputs))]
    public void ForTaxNoteV2_ShouldThrow_WhenInputIsRefused(string which)
    {
        var snapshot = which switch
        {
            "abbreviated" => Credit() with { Form = TaxDocumentForm.Abbreviated },
            "kind" => Credit() with { Kind = (TaxDocumentKind)99 },
            "form" => Credit() with { Form = (TaxDocumentForm)99 },
            "mode" => WithNote(Credit(), n => n with { Mode = (TaxNoteMode)99 }),
            _ => Credit() with { Note = null },
        };

        var ex = Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxNoteV2(snapshot));

        Assert.Contains("taxnote/v2", ex.Message, StringComparison.Ordinal);
    }

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private static TaxDocumentSnapshot WithLogo(TaxDocumentLogo logo) => Credit() with { LogoSha256 = logo.Sha256 };

    [Theory]
    [InlineData(true, "logo.png")]
    [InlineData(false, "logo.jpg")]
    public void ForTaxNoteV2_ShouldReferenceTheLogoFile_WhenSnapshotRecordsALogo(bool png, string fileName)
    {
        var logo = new TaxDocumentLogo(png ? PngBytes : JpegBytes);

        var data = TaxDocumentTypstData.ForTaxNoteV2(WithLogo(logo), logo: logo);

        Assert.Equal(fileName, Parse(data).GetProperty("logo").GetString());
        var file = Assert.Single(data.Files!);
        Assert.Equal(fileName, file.Key);
        Assert.Equal(png ? PngBytes : JpegBytes, file.Value);
    }

    [Fact]
    public void ForTaxNoteV2_ShouldCarryNoLogoAndNoFiles_WhenSnapshotHasNoLogo()
    {
        var data = TaxDocumentTypstData.ForTaxNoteV2(Credit());

        Assert.Equal(JsonValueKind.Null, Parse(data).GetProperty("logo").ValueKind);
        Assert.Null(data.Files);
    }

    [Fact]
    public void ForTaxNoteV2_ShouldThrowLogoException_WhenLogoHashDiffersFromTheSnapshot()
    {
        var recorded = new TaxDocumentLogo(PngBytes);

        var ex = Assert.Throws<TaxDocumentLogoException>(() => TaxDocumentTypstData.ForTaxNoteV2(WithLogo(recorded), logo: new TaxDocumentLogo(JpegBytes)));

        Assert.Equal(recorded.Sha256, ex.LogoSha256);
    }

    [Fact]
    public void ForTaxNoteV2_ShouldThrowLogoException_WhenSnapshotRecordsALogoButNoneIsSupplied() =>
        Assert.Throws<TaxDocumentLogoException>(() => TaxDocumentTypstData.ForTaxNoteV2(WithLogo(new TaxDocumentLogo(PngBytes))));

    [Fact]
    public void ForTaxNoteV2_ShouldThrowArgumentException_WhenALogoIsSuppliedForASnapshotWithoutOne() =>
        Assert.Throws<ArgumentException>(() => TaxDocumentTypstData.ForTaxNoteV2(Credit(), logo: new TaxDocumentLogo(PngBytes)));

    [Fact]
    public void ForTaxNoteV2_ShouldPaginateByTheSpacedNoteBudget()
    {
        var lines = Enumerable.Range(1, 9).Select(i => new TaxDocumentLine { Description = $"Item {i}", AmountExVatSatang = 100 });

        Assert.Equal(2, Parse(TaxDocumentTypstData.ForTaxNoteV2(Credit() with { Lines = [.. lines] })).GetProperty("pages").GetArrayLength());
    }

    [Fact]
    public void ForTaxNoteV2_ShouldThrow_WhenMarkerIsNotDefined() =>
        Assert.Throws<NotSupportedException>(() => TaxDocumentTypstData.ForTaxNoteV2(Credit(), (TaxDocumentMarker)99));

    [Fact]
    public void BuyerLines_ShouldMatchTheBuyerCardInTheData_ForReceiptAndNote()
    {
        foreach (var (snapshot, data) in new[]
        {
            (Samples.Receipt(), TaxDocumentTypstData.ForTaxV2(Samples.Receipt())),
            (Credit(), TaxDocumentTypstData.ForTaxNoteV2(Credit())),
        })
        {
            var buyer = Parse(data).GetProperty("buyer");
            var lines = TaxDocumentTypstData.BuyerLines(snapshot);

            Assert.Equal(buyer.GetProperty("name").GetString(), lines[0]);
            if (buyer.GetProperty("address").GetString() is { } address)
                Assert.Equal(System.Text.RegularExpressions.Regex.Replace(address, @"\s+", " ").Trim(), lines[1]);
            if (buyer.GetProperty("taxId").GetString() is { } taxId)
                Assert.Contains(taxId, lines[^1], StringComparison.Ordinal);
            if (buyer.GetProperty("branchTh").GetString() is { } branch)
                Assert.Contains(branch, lines[^1], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void BuyerLines_ShouldThrow_WhenSnapshotIsNull() =>
        Assert.Throws<ArgumentNullException>(() => TaxDocumentTypstData.BuyerLines(null!));
}

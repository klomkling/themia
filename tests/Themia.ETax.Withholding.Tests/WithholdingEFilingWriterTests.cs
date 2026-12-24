using System.Text;
using Xunit;

namespace Themia.ETax.Withholding.Tests;

public class WithholdingEFilingWriterTests
{
    private const string ValidPayerTaxId = Samples.ValidPayerTaxId;
    private const string ValidPayeeTaxId = Samples.ValidPayeeTaxId;

    private static WithholdingEFilingHeader MediaPnd3Header(
        bool isPnd3A = false,
        int taxMonth = 1,
        long surchargeSatang = 0,
        long bankTransferSatang = 0,
        int filingSequence = 0,
        bool section3 = false,
        bool section48 = false,
        bool section50 = false) =>
        WithholdingEFilingHeader.ForPnd3(
            senderTaxId: ValidPayerTaxId,
            withholderTaxId: ValidPayerTaxId,
            taxYearGregorian: 2026,
            taxMonth: taxMonth,
            userId: "RDUSER001",
            channel: WithholdingEFilingChannel.Media,
            isPnd3A: isPnd3A,
            departmentName: "สำนักงานใหญ่",
            section3: section3,
            section48: section48,
            section50: section50,
            filingSequence: filingSequence,
            surchargeSatang: surchargeSatang,
            bankTransferSatang: bankTransferSatang);

    private static WithholdingEFilingHeader MediaPnd53Header(
        int taxMonth = 10,
        bool section3 = false,
        bool section65 = true,
        bool section69 = false) =>
        WithholdingEFilingHeader.ForPnd53(
            senderTaxId: ValidPayerTaxId,
            withholderTaxId: ValidPayerTaxId,
            taxYearGregorian: 2026,
            taxMonth: taxMonth,
            userId: "RDUSER053",
            channel: WithholdingEFilingChannel.Media,
            departmentName: "สำนักงานใหญ่",
            section3: section3,
            section65: section65,
            section69: section69);

    private static WithholdingEFilingAddress FullAddress(string? houseNo = "99/9") => new()
    {
        BuildingName = "อาคารทดสอบ",
        RoomNo = "101",
        FloorNo = "2",
        VillageName = "หมู่บ้านสุขใจ",
        HouseNo = houseNo,
        MooNo = "5",
        Soi = "4 แยก 4-47",
        StreetName = "ถนนสุขุมวิท",
        Tambon = "คลองเตย",
        Amphur = "คลองเตย",
        Province = "กรุงเทพมหานคร",
        PostalCode = "10110",
    };

    private static WithholdingEFilingItem SampleItem(
        DateOnly? datePaid = null,
        int rateBasisPoints = 300,
        long amountPaidSatang = 1_000_000,
        long taxWithheldSatang = 30_000,
        string incomeType = "ค่าธรรมเนียม",
        WithholdingCondition condition = WithholdingCondition.WithheldAtSource) => new()
    {
        DatePaid = datePaid ?? new DateOnly(2026, 1, 1),
        RateBasisPoints = rateBasisPoints,
        AmountPaidSatang = amountPaidSatang,
        TaxWithheldSatang = taxWithheldSatang,
        IncomeType = incomeType,
        Condition = condition,
    };

    private static WithholdingEFilingPayeeEntry SamplePnd3Entry(
        WithholdingEFilingAddress? address = null,
        IReadOnlyList<WithholdingEFilingItem>? items = null,
        string? titleName = null,
        string firstName = "สมชาย",
        string? lastName = "ใจดี",
        string? legacyTin = null,
        string payerBranch = "00000") => new()
    {
        PayerBranch = payerBranch,
        PayeeTaxId = ValidPayeeTaxId,
        PayeeLegacyTaxId = legacyTin,
        TitleName = titleName,
        FirstName = firstName,
        LastName = lastName,
        Address = address ?? FullAddress(),
        Items = items ?? [SampleItem()],
    };

    [Fact]
    public void Structural_invariants_hold_for_header_and_detail_lines()
    {
        var result = WithholdingEFilingWriter.Build(MediaPnd3Header(), [SamplePnd3Entry()]);

        Assert.EndsWith("\r\n", result.Content, StringComparison.Ordinal);
        var lines = result.Content.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);

        var header = lines[0];
        var detail = lines[1];

        Assert.StartsWith("H|", header, StringComparison.Ordinal);
        Assert.False(header.EndsWith('|'));
        Assert.Equal(24, header.Count(c => c == '|'));
        Assert.Equal(25, header.Split('|').Length);

        Assert.StartsWith("D|", detail, StringComparison.Ordinal);
        Assert.False(detail.EndsWith('|'));
        Assert.Equal(37, detail.Count(c => c == '|'));
        Assert.Equal(38, detail.Split('|').Length);
    }

    [Fact]
    public void Pnd3_golden_sample_formats_thai_text_be_date_legacy_tin_title_and_house_no_slash()
    {
        var entry = SamplePnd3Entry(
            titleName: null,
            firstName: "คณะบุคคลตัวอย่าง",
            lastName: ".",
            legacyTin: null,
            address: FullAddress(houseNo: "99/9"),
            items: [SampleItem(new DateOnly(2026, 1, 1), 300, 1_000_000, 30_000, "ค่าบริการ", WithholdingCondition.WithheldAtSource)]);

        var result = WithholdingEFilingWriter.Build(MediaPnd3Header(section3: true, section48: true, section50: false), [entry]);
        var lines = result.Content.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var h = lines[0].Split('|');
        var d = lines[1].Split('|');

        // Header checks
        Assert.Equal("H", h[0]);
        Assert.Equal("0000", h[1]);
        Assert.Equal(ValidPayerTaxId, h[2]);
        Assert.Equal("000000", h[3]);
        Assert.Equal("1", h[4]);
        Assert.Equal("PND3", h[5]);
        Assert.Equal(ValidPayerTaxId, h[6]);
        Assert.Equal("000000", h[7]);
        Assert.Equal("สำนักงานใหญ่", h[8]);
        Assert.Equal("1", h[9]);   // SECTION3
        Assert.Equal("1", h[10]);  // SECTION48
        Assert.Equal("0", h[11]);  // SECTION50
        Assert.Equal("0", h[12]);  // LTO
        Assert.Equal("01", h[13]); // TAX_MONTH
        Assert.Equal("2569", h[14]); // TAX_YEAR BE
        Assert.Equal("", h[15]);   // BRANCH_TYPE
        Assert.Equal("00", h[16]); // FORM_TYPE
        Assert.Equal("1", h[17]);  // TOT_NUM
        Assert.Equal("10000.00", h[18]);
        Assert.Equal("300.00", h[19]);
        Assert.Equal("0.00", h[20]);
        Assert.Equal("300.00", h[21]);
        Assert.Equal("0.00", h[22]);
        Assert.Equal("RDUSER001", h[23]);
        Assert.Equal("1", h[24]);  // FORM_FLAG media

        // Detail checks
        Assert.Equal("D", d[0]);
        Assert.Equal("1", d[1]);           // SEQ_NO
        Assert.Equal("000000", d[2]);      // BRANCH_NO padded 5 -> 6
        Assert.Equal(ValidPayeeTaxId, d[3]);
        Assert.Equal("0000000000", d[4]);  // legacy TIN fallback
        Assert.Equal("-", d[5]);           // missing TITLE_NAME
        Assert.Equal("คณะบุคคลตัวอย่าง", d[6]);
        Assert.Equal(".", d[7]);           // body of persons surname
        Assert.Equal("01012569", d[8]);    // BE ddMMYYYY
        Assert.Equal("3.00", d[9]);
        Assert.Equal("10000.00", d[10]);
        Assert.Equal("300.00", d[11]);
        Assert.Equal("ค่าบริการ", d[12]);
        Assert.Equal("1", d[13]);
        // Slot 2 & 3 unused
        Assert.Equal("00000000", d[14]);
        Assert.Equal("0.00", d[15]);
        Assert.Equal("0.00", d[16]);
        Assert.Equal("0.00", d[17]);
        Assert.Equal("", d[18]);
        Assert.Equal("", d[19]);
        Assert.Equal("00000000", d[20]);
        Assert.Equal("0.00", d[21]);
        Assert.Equal("0.00", d[22]);
        Assert.Equal("0.00", d[23]);
        Assert.Equal("", d[24]);
        Assert.Equal("", d[25]);
        // Address
        Assert.Equal("99/9", d[30]);       // ADD_NO preserves '/'
        Assert.Equal("4 แยก 4-47", d[32]); // SOI allows '-'
        Assert.Equal("คลองเตย", d[35]);
        Assert.Equal("กรุงเทพมหานคร", d[36]);
        Assert.Equal("10110", d[37]);
    }

    [Fact]
    public void Pnd3A_allows_month_00_and_requires_address_and_postal_code()
    {
        var valid = WithholdingEFilingWriter.Build(MediaPnd3Header(isPnd3A: true, taxMonth: 0), [SamplePnd3Entry()]);
        var h = valid.Content.Split("\r\n")[0].Split('|');
        Assert.Equal("PND3A", h[5]);
        Assert.Equal("00", h[13]);
        Assert.Equal($"PND3A_{ValidPayerTaxId}_000000_2569_00_00_00.txt", valid.FileName);

        var missingAddress = SamplePnd3Entry(address: new WithholdingEFilingAddress());
        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(isPnd3A: true, taxMonth: 0), [missingAddress]);
        Assert.Contains(errors, e => e.Field == "Entries[0].Address.Amphur" && e.Code == "REQUIRED");
        Assert.Contains(errors, e => e.Field == "Entries[0].Address.Province" && e.Code == "REQUIRED");
        Assert.Contains(errors, e => e.Field == "Entries[0].Address.PostalCode" && e.Code == "REQUIRED");

        // Regular PND3 rejects month 00
        var monthErrors = WithholdingEFilingWriter.Validate(MediaPnd3Header(isPnd3A: false, taxMonth: 0), [SamplePnd3Entry()]);
        Assert.Contains(monthErrors, e => e.Field == "Header.TaxMonth" && e.Code == "OUT_OF_RANGE");
    }

    [Fact]
    public void Pnd53_allows_optional_amphur_province_and_postal_code_and_uses_section65_69()
    {
        var header = MediaPnd53Header(section3: false, section65: true, section69: true);
        var entry = SamplePnd3Entry(
            titleName: "บริษัท",
            firstName: "คู่ค้า จำกัด",
            lastName: null,
            address: new WithholdingEFilingAddress { HouseNo = "123/45" });

        var result = WithholdingEFilingWriter.Build(header, [entry]);
        var lines = result.Content.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var h = lines[0].Split('|');
        var d = lines[1].Split('|');

        Assert.Equal("PND53", h[5]);
        Assert.Equal("0", h[9]);   // SECTION3
        Assert.Equal("1", h[10]);  // SECTION65
        Assert.Equal("1", h[11]);  // SECTION69
        Assert.Equal("123/45", d[30]);
        Assert.Equal("", d[35]);
        Assert.Equal("", d[36]);
        Assert.Equal("", d[37]);
    }

    [Fact]
    public void Payee_with_five_items_chunks_into_two_detail_rows_with_incrementing_seq_no()
    {
        var items = Enumerable.Range(1, 5)
            .Select(i => SampleItem(new DateOnly(2026, 1, i), 300, 100_000 * i, 3_000 * i, $"ค่าบริการ {i}"))
            .ToList();

        var result = WithholdingEFilingWriter.Build(MediaPnd3Header(), [SamplePnd3Entry(items: items)]);
        var lines = result.Content.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(3, lines.Length);
        Assert.Equal(2, result.DetailRowCount);
        Assert.Equal(5, result.ItemCount);
        Assert.Equal(1_500_000, result.TotalPaidSatang);
        Assert.Equal(45_000, result.TotalTaxSatang);

        var h = lines[0].Split('|');
        var d1 = lines[1].Split('|');
        var d2 = lines[2].Split('|');

        Assert.Equal("2", h[17]);        // TOT_NUM
        Assert.Equal("15000.00", h[18]); // TOT_AMT
        Assert.Equal("450.00", h[19]);   // TOT_TAX
        Assert.Equal("1", d1[1]);
        Assert.Equal("2", d2[1]);
        Assert.Equal("03012569", d1[20]); // slot 3 populated on row 1
        Assert.Equal("00000000", d2[20]); // slot 3 unused on row 2
        Assert.Equal("0.00", d2[21]);
        Assert.Equal("0.00", d2[22]);
        Assert.Equal("0.00", d2[23]);
        Assert.Equal("", d2[24]);
        Assert.Equal("", d2[25]);
    }

    [Fact]
    public void Zero_row_return_emits_header_only_with_zero_totals()
    {
        var result = WithholdingEFilingWriter.Build(MediaPnd3Header(surchargeSatang: 15_000), []);
        var lines = result.Content.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Single(lines);
        var h = lines[0].Split('|');
        Assert.Equal("0", h[17]);
        Assert.Equal("0.00", h[18]);
        Assert.Equal("0.00", h[19]);
        Assert.Equal("150.00", h[20]);
        Assert.Equal("150.00", h[21]);
        Assert.Equal("0.00", h[22]);
        Assert.Equal(0, result.DetailRowCount);
        Assert.Equal(0, result.ItemCount);
        Assert.Equal(15_000, result.GrandTotalTaxSatang);
    }

    [Fact]
    public void Surcharge_and_bank_transfer_compute_grand_total()
    {
        var header = MediaPnd3Header(surchargeSatang: 5_050, bankTransferSatang: 35_050);
        var result = WithholdingEFilingWriter.Build(header, [SamplePnd3Entry()]);
        var h = result.Content.Split("\r\n")[0].Split('|');

        Assert.Equal(30_000, result.TotalTaxSatang);
        Assert.Equal(35_050, result.GrandTotalTaxSatang);
        Assert.Equal("50.50", h[20]);
        Assert.Equal("350.50", h[21]);
        Assert.Equal("350.50", h[22]);
    }

    [Fact]
    public void Negative_amounts_are_rejected()
    {
        var header = MediaPnd3Header(surchargeSatang: -1, bankTransferSatang: -1);
        var entry = SamplePnd3Entry(items: [SampleItem(amountPaidSatang: -100, taxWithheldSatang: -10)]);

        var errors = WithholdingEFilingWriter.Validate(header, [entry]);

        Assert.Contains(errors, e => e.Field == "Header.SurchargeSatang" && e.Code == "NEGATIVE_AMOUNT");
        Assert.Contains(errors, e => e.Field == "Header.BankTransferSatang" && e.Code == "NEGATIVE_AMOUNT");
        Assert.Contains(errors, e => e.Field == "Entries[0].Items[0].AmountPaidSatang" && e.Code == "NEGATIVE_AMOUNT");
        Assert.Contains(errors, e => e.Field == "Entries[0].Items[0].TaxWithheldSatang" && e.Code == "NEGATIVE_AMOUNT");
    }

    [Fact]
    public void Branch_padding_and_length_bounds_are_enforced()
    {
        var result = WithholdingEFilingWriter.Build(MediaPnd3Header(), [SamplePnd3Entry(payerBranch: "00001")]);
        var d = result.Content.Split("\r\n")[1].Split('|');
        Assert.Equal("000001", d[2]);

        var bad = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [SamplePnd3Entry(payerBranch: "1234567")]);
        Assert.Contains(bad, e => e.Field == "Entries[0].PayerBranch" && e.Code == "MALFORMED");

        var empty = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [SamplePnd3Entry(payerBranch: "")]);
        Assert.Contains(empty, e => e.Field == "Entries[0].PayerBranch" && e.Code == "REQUIRED");
    }

    [Fact]
    public void Channel_dependent_mandatory_rules_for_media_and_internet()
    {
        var badMedia = WithholdingEFilingHeader.ForPnd3(
            ValidPayerTaxId, ValidPayerTaxId, 2026, 1, "RDUSER01",
            WithholdingEFilingChannel.Media, senderBranch: "", withholderBranch: "", departmentName: null);
        var mediaErrors = WithholdingEFilingWriter.Validate(badMedia, []);
        Assert.Contains(mediaErrors, e => e.Field == "Header.SenderBranch" && e.Code == "REQUIRED");
        Assert.Contains(mediaErrors, e => e.Field == "Header.WithholderBranch" && e.Code == "REQUIRED");
        Assert.Contains(mediaErrors, e => e.Field == "Header.DepartmentName" && e.Code == "REQUIRED");

        var badNet = WithholdingEFilingHeader.ForPnd3(
            ValidPayerTaxId, ValidPayerTaxId, 2026, 1, "RDUSER01",
            WithholdingEFilingChannel.Internet, senderBranch: "", withholderBranch: "", departmentName: null,
            branchType: WithholdingEFilingBranchType.None);
        var netErrors = WithholdingEFilingWriter.Validate(badNet, []);
        Assert.DoesNotContain(netErrors, e => e.Field == "Header.SenderBranch");
        Assert.DoesNotContain(netErrors, e => e.Field == "Header.WithholderBranch");
        Assert.DoesNotContain(netErrors, e => e.Field == "Header.DepartmentName");
        Assert.Contains(netErrors, e => e.Field == "Header.BranchType" && e.Code == "REQUIRED");

        var goodNet = badNet with { BranchType = WithholdingEFilingBranchType.Vat };
        Assert.Empty(WithholdingEFilingWriter.Validate(goodNet, []));
    }

    [Theory]
    [InlineData('*')]
    [InlineData('+')]
    [InlineData('/')]
    [InlineData('\\')]
    [InlineData('!')]
    [InlineData('$')]
    [InlineData('%')]
    [InlineData('#')]
    [InlineData('&')]
    [InlineData('@')]
    [InlineData(',')]
    [InlineData('\'')]
    [InlineData('"')]
    [InlineData('|')]
    [InlineData('\r')]
    [InlineData('\n')]
    public void Disallowed_characters_are_rejected_by_default_and_stripped_when_enabled(char badChar)
    {
        var entry = SamplePnd3Entry(firstName: $"สมชาย{badChar}ใจดี");

        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [entry]);
        Assert.Contains(errors, e => e.Field == "Entries[0].FirstName" && e.Code == "DISALLOWED_CHAR");

        var sanitized = WithholdingEFilingWriter.Build(
            MediaPnd3Header(),
            [entry],
            options: new WithholdingEFilingOptions { StripDisallowedCharacters = true });
        var d = sanitized.Content.Split("\r\n")[1].Split('|');
        Assert.Equal("สมชายใจดี", d[6]);
    }

    [Fact]
    public void House_no_preserves_slash_even_when_strip_mode_is_enabled_and_rejects_other_disallowed_chars()
    {
        var result = WithholdingEFilingWriter.Build(
            MediaPnd3Header(),
            [SamplePnd3Entry(address: FullAddress(houseNo: "99/9"))],
            options: new WithholdingEFilingOptions { StripDisallowedCharacters = true });
        Assert.Equal("99/9", result.Content.Split("\r\n")[1].Split('|')[30]);

        var bad = WithholdingEFilingWriter.Validate(
            MediaPnd3Header(),
            [SamplePnd3Entry(address: FullAddress(houseNo: "99/9*"))]);
        Assert.Contains(bad, e => e.Field == "Entries[0].Address.HouseNo" && e.Code == "DISALLOWED_CHAR");
    }

    [Fact]
    public void Length_bounds_are_enforced()
    {
        var addr = FullAddress() with { BuildingName = new string('ก', 41) };
        var entry = SamplePnd3Entry(
            firstName: new string('ก', 101),
            lastName: new string('ข', 81),
            address: addr,
            items: [SampleItem(incomeType: new string('ค', 101), amountPaidSatang: long.MaxValue)]);

        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [entry]);

        Assert.Contains(errors, e => e.Field == "Entries[0].FirstName" && e.Code == "MAX_LENGTH");
        Assert.Contains(errors, e => e.Field == "Entries[0].LastName" && e.Code == "MAX_LENGTH");
        Assert.Contains(errors, e => e.Field == "Entries[0].Address.BuildingName" && e.Code == "MAX_LENGTH");
        Assert.Contains(errors, e => e.Field == "Entries[0].Items[0].IncomeType" && e.Code == "MAX_LENGTH");
        Assert.Contains(errors, e => e.Field == "Entries[0].Items[0].AmountPaidSatang" && e.Code == "MAX_LENGTH");
    }

    [Theory]
    [InlineData(WithholdingCondition.WithheldAtSource, "1")]
    [InlineData(WithholdingCondition.PaidOnBehalfForever, "2")]
    [InlineData(WithholdingCondition.PaidOnBehalfOnce, "3")]
    public void Supported_conditions_map_to_rd_codes(WithholdingCondition condition, string expected)
    {
        var result = WithholdingEFilingWriter.Build(MediaPnd3Header(), [SamplePnd3Entry(items: [SampleItem(condition: condition)])]);
        Assert.Equal(expected, result.Content.Split("\r\n")[1].Split('|')[13]);
    }

    [Fact]
    public void Condition_other_is_rejected()
    {
        var errors = WithholdingEFilingWriter.Validate(
            MediaPnd3Header(),
            [SamplePnd3Entry(items: [SampleItem(condition: WithholdingCondition.Other)])]);
        Assert.Contains(errors, e => e.Field == "Entries[0].Items[0].Condition" && e.Code == "UNSUPPORTED_CONDITION");
    }

    [Fact]
    public void Tax_id_checksum_validation_respects_option()
    {
        var badTaxId = "1101700230709";
        var entry = SamplePnd3Entry() with { PayeeTaxId = badTaxId };

        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [entry]);
        Assert.Contains(errors, e => e.Field == "Entries[0].PayeeTaxId" && e.Code == "INVALID_CHECKSUM");

        var relaxed = WithholdingEFilingWriter.Validate(
            MediaPnd3Header(),
            [entry],
            options: new WithholdingEFilingOptions { ValidateTaxIdChecksum = false });
        Assert.Empty(relaxed);
    }

    [Theory]
    [InlineData(WithholdingEFilingForm.Pnd3, "00001", 2026, 1, 0, 0, "PND3_0105536078673_000001_2569_01_00_00.txt")]
    [InlineData(WithholdingEFilingForm.Pnd3A, "", 2026, 0, 0, 1, "PND3A_0105536078673_000000_2569_00_00_01.txt")]
    [InlineData(WithholdingEFilingForm.Pnd53, "000000", 2026, 10, 2, 15, "PND53_0105536078673_000000_2569_10_02_15.txt")]
    public void Build_file_name_formats_all_forms_with_be_year_and_zero_padding(
        WithholdingEFilingForm form, string branch, int year, int month, int filingSeq, int sendSeq, string expected)
    {
        var name = WithholdingEFilingWriter.BuildFileName(form, ValidPayerTaxId, branch, year, month, filingSeq, sendSeq);
        Assert.Equal(expected, name);
    }

    [Fact]
    public void Encoding_defaults_to_utf8_without_bom_and_supports_opt_in_bom()
    {
        var noBom = WithholdingEFilingWriter.Build(MediaPnd3Header(), [SamplePnd3Entry()]).ToUtf8Bytes();
        Assert.NotEqual(new byte[] { 0xEF, 0xBB, 0xBF }, noBom[..3]);
        Assert.Contains("สมชาย", Encoding.UTF8.GetString(noBom), StringComparison.Ordinal);

        var withBom = WithholdingEFilingWriter.Build(
            MediaPnd3Header(),
            [SamplePnd3Entry()],
            options: new WithholdingEFilingOptions { EmitUtf8Bom = true }).ToUtf8Bytes();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, withBom[..3]);
        Assert.Contains("สมชาย", Encoding.UTF8.GetString(withBom[3..]), StringComparison.Ordinal);
    }

    [Fact]
    public void Validation_errors_never_leak_raw_pii()
    {
        const string secretName = "สมหญิง*ความลับ";
        const string badTaxId = "1101700230709";
        const string badHouse = "88/8*secret";

        var entry = SamplePnd3Entry(
            firstName: secretName,
            address: FullAddress(houseNo: badHouse)) with
        {
            PayeeTaxId = badTaxId,
        };

        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [entry]);
        Assert.NotEmpty(errors);

        foreach (var error in errors)
        {
            Assert.DoesNotContain(secretName, error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(badTaxId, error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(badHouse, error.Message, StringComparison.Ordinal);
        }

        var ex = Assert.Throws<ArgumentException>(() => WithholdingEFilingWriter.Build(MediaPnd3Header(), [entry]));
        Assert.DoesNotContain(secretName, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(badTaxId, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(badHouse, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("***")]
    [InlineData("/")]
    [InlineData(" * / ")]
    public void Title_name_containing_only_disallowed_chars_falls_back_to_dash_in_strip_mode(string rawTitle)
    {
        var result = WithholdingEFilingWriter.Build(
            MediaPnd3Header(),
            [SamplePnd3Entry(titleName: rawTitle)],
            options: new WithholdingEFilingOptions { StripDisallowedCharacters = true });

        var d = result.Content.Split("\r\n")[1].Split('|');
        Assert.Equal("-", d[5]);
    }

    [Theory]
    [InlineData("สมชาย\r\n")]
    [InlineData("\nสมชาย")]
    [InlineData("\rสมชาย\r")]
    public void Leading_or_trailing_cr_lf_are_rejected_not_trimmed_away(string rawName)
    {
        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [SamplePnd3Entry(firstName: rawName)]);
        Assert.Contains(errors, e => e.Field == "Entries[0].FirstName" && e.Code == "DISALLOWED_CHAR");
    }

    [Fact]
    public void Optional_field_with_only_cr_lf_is_rejected_not_treated_as_empty()
    {
        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [SamplePnd3Entry(lastName: "\r\n")]);
        Assert.Contains(errors, e => e.Field == "Entries[0].LastName" && e.Code == "DISALLOWED_CHAR");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Soi_moo_no_room_no_and_house_no_preserve_slash_in_both_strict_and_strip_modes(bool stripMode)
    {
        var addr = FullAddress(houseNo: "99/9") with
        {
            RoomNo = "5/1",
            MooNo = "5/1",
            Soi = "5/1",
        };
        var opts = new WithholdingEFilingOptions { StripDisallowedCharacters = stripMode };

        Assert.Empty(WithholdingEFilingWriter.Validate(MediaPnd3Header(), [SamplePnd3Entry(address: addr)], options: opts));

        var result = WithholdingEFilingWriter.Build(MediaPnd3Header(), [SamplePnd3Entry(address: addr)], options: opts);
        var d = result.Content.Split("\r\n")[1].Split('|');
        Assert.Equal("5/1", d[27]);  // ROOM_NO
        Assert.Equal("99/9", d[30]); // ADD_NO
        Assert.Equal("5/1", d[31]);  // MOO_NO
        Assert.Equal("5/1", d[32]);  // SOI
    }

    [Fact]
    public void Soi_moo_no_and_room_no_still_reject_or_strip_other_disallowed_chars_while_keeping_slash()
    {
        var addr = FullAddress(houseNo: "99/9") with
        {
            RoomNo = "5/1*",
            MooNo = "5/1*",
            Soi = "5/1*",
        };

        var errors = WithholdingEFilingWriter.Validate(MediaPnd3Header(), [SamplePnd3Entry(address: addr)]);
        Assert.Contains(errors, e => e.Field == "Entries[0].Address.RoomNo" && e.Code == "DISALLOWED_CHAR");
        Assert.Contains(errors, e => e.Field == "Entries[0].Address.MooNo" && e.Code == "DISALLOWED_CHAR");
        Assert.Contains(errors, e => e.Field == "Entries[0].Address.Soi" && e.Code == "DISALLOWED_CHAR");

        var sanitized = WithholdingEFilingWriter.Build(
            MediaPnd3Header(),
            [SamplePnd3Entry(address: addr)],
            options: new WithholdingEFilingOptions { StripDisallowedCharacters = true });
        var d = sanitized.Content.Split("\r\n")[1].Split('|');
        Assert.Equal("5/1", d[27]);
        Assert.Equal("5/1", d[31]);
        Assert.Equal("5/1", d[32]);
    }
}

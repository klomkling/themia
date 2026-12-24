using System.Globalization;
using System.Text;

namespace Themia.ETax.Withholding;

/// <summary>
/// Pure, deterministic, zero-I/O writer and validator for Thai Revenue Department withholding tax e-Filing
/// text files (PND3, PND3A, and PND53 Version 2.0, updated 16/06/2568).
/// </summary>
public static class WithholdingEFilingWriter
{
    private const string LineEnd = "\r\n";
    private const char Delimiter = '|';
    private const int HeaderFieldCount = 25;
    private const int DetailFieldCount = 38;
    private const int ItemsPerDetailRow = 3;
    private const int MaxAmountChars = 18;
    private const int MaxRateBasisPoints = 10_000;
    private const int BuddhistYearOffset = 543;
    private const int BranchLength = 6;
    private const int LegacyTinLength = 10;
    private const int PostalCodeLength = 5;
    private const string DefaultLegacyTin = "0000000000";
    private const string DefaultTitleName = "-";
    private const string EmptyPaidDate = "00000000";
    private const string ZeroDecimal = "0.00";

    private static readonly char[] DisallowedChars =
        ['*', '+', '/', '\\', '!', '$', '%', '#', '&', '@', ',', '\'', '"', '|', '\r', '\n', '\0'];

    private static readonly char[] DisallowedCharsAllowSlash =
        ['*', '+', '\\', '!', '$', '%', '#', '&', '@', ',', '\'', '"', '|', '\r', '\n', '\0'];

    /// <summary>
    /// Validates the header, payee entries, and filing sequence against RD Version 2.0 rules.
    /// Returns an empty list when valid. Error messages never echo raw PII values.
    /// </summary>
    public static IReadOnlyList<WithholdingEFilingError> Validate(
        WithholdingEFilingHeader header,
        IEnumerable<WithholdingEFilingPayeeEntry> entries,
        int sendSequence = 0,
        WithholdingEFilingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(entries);

        var opts = options ?? new WithholdingEFilingOptions();
        var entryList = entries as IReadOnlyList<WithholdingEFilingPayeeEntry> ?? entries.ToList();
        var errors = new List<WithholdingEFilingError>();

        ValidateCore(header, entryList, sendSequence, opts, errors, out _, out _, out _, out _);
        return errors;
    }

    /// <summary>
    /// Validates and builds the RD Version 2.0 pipe-delimited CRLF text file and filename.
    /// Throws <see cref="ArgumentException"/> if validation fails (message contains field paths and codes only, never PII).
    /// </summary>
    public static WithholdingEFilingResult Build(
        WithholdingEFilingHeader header,
        IEnumerable<WithholdingEFilingPayeeEntry> entries,
        int sendSequence = 0,
        WithholdingEFilingOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(entries);

        var opts = options ?? new WithholdingEFilingOptions();
        var entryList = entries as IReadOnlyList<WithholdingEFilingPayeeEntry> ?? entries.ToList();
        var errors = new List<WithholdingEFilingError>();

        ValidateCore(
            header,
            entryList,
            sendSequence,
            opts,
            errors,
            out var detailRowCount,
            out var itemCount,
            out var totalPaidSatang,
            out var totalTaxSatang);

        if (errors.Count > 0)
        {
            var summary = string.Join("; ", errors.Select(e => $"{e.Field} ({e.Code})"));
            throw new ArgumentException($"Withholding e-Filing validation failed: {summary}", nameof(entries));
        }

        var grandTotalTaxSatang = checked(totalTaxSatang + header.SurchargeSatang);
        var taxType = FormatForm(header.Form);
        var beYear = header.TaxYearGregorian + BuddhistYearOffset;
        var isMedia = header.Channel == WithholdingEFilingChannel.Media;

        var senderBranch = NormalizeBranchOrEmpty(header.SenderBranch);
        var withholderBranch = NormalizeBranchOrEmpty(header.WithholderBranch);
        var departmentName = SanitizeOrPass(header.DepartmentName, opts.StripDisallowedCharacters, allowSlash: false);
        var senderId = SanitizeOrPass(header.SenderId, opts.StripDisallowedCharacters, allowSlash: false);
        var userId = SanitizeOrPass(header.UserId, opts.StripDisallowedCharacters, allowSlash: false);

        string[] headerFields =
        [
            "H",
            senderId,
            header.SenderTaxId.Trim(),
            senderBranch,
            ((int)header.SenderRole).ToString(CultureInfo.InvariantCulture),
            taxType,
            header.WithholderTaxId.Trim(),
            withholderBranch,
            departmentName,
            header.Section3 ? "1" : "0",
            header.Section48Or65 ? "1" : "0",
            header.Section50Or69 ? "1" : "0",
            header.IsLargeTaxpayer ? "1" : "0",
            header.TaxMonth.ToString("00", CultureInfo.InvariantCulture),
            beYear.ToString("0000", CultureInfo.InvariantCulture),
            FormatBranchType(header.BranchType),
            header.FilingSequence.ToString("00", CultureInfo.InvariantCulture),
            detailRowCount.ToString(CultureInfo.InvariantCulture),
            FormatSatang(totalPaidSatang),
            FormatSatang(totalTaxSatang),
            FormatSatang(header.SurchargeSatang),
            FormatSatang(grandTotalTaxSatang),
            FormatSatang(header.BankTransferSatang),
            userId,
            isMedia ? "1" : "2",
        ];

        System.Diagnostics.Debug.Assert(headerFields.Length == HeaderFieldCount);

        var sb = new StringBuilder();
        sb.Append(string.Join(Delimiter, headerFields)).Append(LineEnd);

        var seqNo = 0;
        for (var eIdx = 0; eIdx < entryList.Count; eIdx++)
        {
            var entry = entryList[eIdx];
            var payerBranch = NormalizeBranchOrEmpty(entry.PayerBranch);
            var payeeTaxId = entry.PayeeTaxId.Trim();
            var legacyTin = string.IsNullOrWhiteSpace(entry.PayeeLegacyTaxId)
                ? DefaultLegacyTin
                : entry.PayeeLegacyTaxId.Trim();
            var sanitizedTitle = SanitizeOrPass(entry.TitleName, opts.StripDisallowedCharacters, allowSlash: false);
            var titleName = sanitizedTitle.Length == 0 ? DefaultTitleName : sanitizedTitle;
            var firstName = SanitizeOrPass(entry.FirstName, opts.StripDisallowedCharacters, allowSlash: false);
            var lastName = SanitizeOrPass(entry.LastName, opts.StripDisallowedCharacters, allowSlash: false);
            var addr = entry.Address;

            foreach (var chunk in entry.Items.Chunk(ItemsPerDetailRow))
            {
                seqNo++;
                var detailFields = new string[DetailFieldCount];
                var p = 0;

                detailFields[p++] = "D";
                detailFields[p++] = seqNo.ToString(CultureInfo.InvariantCulture);
                detailFields[p++] = payerBranch;
                detailFields[p++] = payeeTaxId;
                detailFields[p++] = legacyTin;
                detailFields[p++] = titleName;
                detailFields[p++] = firstName;
                detailFields[p++] = lastName;

                for (var slot = 0; slot < ItemsPerDetailRow; slot++)
                {
                    if (slot < chunk.Length)
                    {
                        var item = chunk[slot];
                        detailFields[p++] = FormatBuddhistDate(item.DatePaid);
                        detailFields[p++] = FormatRate(item.RateBasisPoints);
                        detailFields[p++] = FormatSatang(item.AmountPaidSatang);
                        detailFields[p++] = FormatSatang(item.TaxWithheldSatang);
                        detailFields[p++] = SanitizeOrPass(item.IncomeType, opts.StripDisallowedCharacters, allowSlash: false);
                        detailFields[p++] = FormatCondition(item.Condition);
                    }
                    else
                    {
                        detailFields[p++] = EmptyPaidDate;
                        detailFields[p++] = ZeroDecimal;
                        detailFields[p++] = ZeroDecimal;
                        detailFields[p++] = ZeroDecimal;
                        detailFields[p++] = string.Empty;
                        detailFields[p++] = string.Empty;
                    }
                }

                detailFields[p++] = SanitizeOrPass(addr.BuildingName, opts.StripDisallowedCharacters, allowSlash: false);
                detailFields[p++] = SanitizeOrPass(addr.RoomNo, opts.StripDisallowedCharacters, allowSlash: true);
                detailFields[p++] = SanitizeOrPass(addr.FloorNo, opts.StripDisallowedCharacters, allowSlash: false);
                detailFields[p++] = SanitizeOrPass(addr.VillageName, opts.StripDisallowedCharacters, allowSlash: false);
                detailFields[p++] = SanitizeOrPass(addr.HouseNo, opts.StripDisallowedCharacters, allowSlash: true);
                detailFields[p++] = SanitizeOrPass(addr.MooNo, opts.StripDisallowedCharacters, allowSlash: true);
                detailFields[p++] = SanitizeOrPass(addr.Soi, opts.StripDisallowedCharacters, allowSlash: true);
                detailFields[p++] = SanitizeOrPass(addr.StreetName, opts.StripDisallowedCharacters, allowSlash: false);
                detailFields[p++] = SanitizeOrPass(addr.Tambon, opts.StripDisallowedCharacters, allowSlash: false);
                detailFields[p++] = SanitizeOrPass(addr.Amphur, opts.StripDisallowedCharacters, allowSlash: false);
                detailFields[p++] = SanitizeOrPass(addr.Province, opts.StripDisallowedCharacters, allowSlash: false);
                detailFields[p++] = string.IsNullOrWhiteSpace(addr.PostalCode) ? string.Empty : addr.PostalCode.Trim();

                System.Diagnostics.Debug.Assert(p == DetailFieldCount);
                sb.Append(string.Join(Delimiter, detailFields)).Append(LineEnd);
            }
        }

        var fileName = BuildFileName(
            header.Form,
            header.WithholderTaxId.Trim(),
            string.IsNullOrWhiteSpace(withholderBranch) ? "000000" : withholderBranch,
            header.TaxYearGregorian,
            header.TaxMonth,
            header.FilingSequence,
            sendSequence);

        return new WithholdingEFilingResult(
            sb.ToString(),
            fileName,
            detailRowCount,
            itemCount,
            totalPaidSatang,
            totalTaxSatang,
            grandTotalTaxSatang,
            opts.EmitUtf8Bom);
    }

    /// <summary>
    /// Builds the RD Version 2.0 filename:
    /// <c>{TAX_TYPE}_{NID}_{BRANCH_NO}_{TAX_YEAR_BE}_{TAX_MONTH}_{FORM_TYPE}_{SEND_SEQ}.txt</c>.
    /// </summary>
    public static string BuildFileName(
        WithholdingEFilingForm form,
        string withholderTaxId,
        string withholderBranch,
        int taxYearGregorian,
        int taxMonth,
        int filingSequence,
        int sendSequence = 0)
    {
        if (!Enum.IsDefined(form))
            throw new ArgumentOutOfRangeException(nameof(form), "Form must be Pnd3, Pnd3A, or Pnd53.");
        if (string.IsNullOrWhiteSpace(withholderTaxId) || !IsAsciiDigits(withholderTaxId.Trim(), 13))
            throw new ArgumentException("Withholder tax ID must be 13 ASCII digits.", nameof(withholderTaxId));

        var trimmedBranch = withholderBranch?.Trim() ?? string.Empty;
        if (trimmedBranch.Length == 0)
        {
            trimmedBranch = "000000";
        }
        else if (!IsAsciiDigits(trimmedBranch, 1, BranchLength))
        {
            throw new ArgumentException("Withholder branch must be 1 to 6 ASCII digits.", nameof(withholderBranch));
        }
        else
        {
            trimmedBranch = trimmedBranch.PadLeft(BranchLength, '0');
        }

        var beYear = taxYearGregorian + BuddhistYearOffset;
        if (beYear is < 1 or > 9999)
            throw new ArgumentOutOfRangeException(nameof(taxYearGregorian), "Buddhist Era year must be between 0001 and 9999.");

        var minMonth = form == WithholdingEFilingForm.Pnd3A ? 0 : 1;
        if (taxMonth < minMonth || taxMonth > 12)
            throw new ArgumentOutOfRangeException(nameof(taxMonth), "Tax month is out of range for the specified form.");

        if (filingSequence is < 0 or > 99)
            throw new ArgumentOutOfRangeException(nameof(filingSequence), "Filing sequence must be between 0 and 99.");
        if (sendSequence is < 0 or > 99)
            throw new ArgumentOutOfRangeException(nameof(sendSequence), "Send sequence must be between 0 and 99.");

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{FormatForm(form)}_{withholderTaxId.Trim()}_{trimmedBranch}_{beYear:0000}_{taxMonth:00}_{filingSequence:00}_{sendSequence:00}.txt");
    }

    private static void ValidateCore(
        WithholdingEFilingHeader header,
        IReadOnlyList<WithholdingEFilingPayeeEntry> entries,
        int sendSequence,
        WithholdingEFilingOptions options,
        List<WithholdingEFilingError> errors,
        out int detailRowCount,
        out int itemCount,
        out long totalPaidSatang,
        out long totalTaxSatang)
    {
        detailRowCount = 0;
        itemCount = 0;
        totalPaidSatang = 0;
        totalTaxSatang = 0;

        if (sendSequence is < 0 or > 99)
            AddError(errors, "OUT_OF_RANGE", "SendSequence", "Send sequence must be between 0 and 99.");

        ValidateHeader(header, options, errors);

        var isPnd3Family = header.Form is WithholdingEFilingForm.Pnd3 or WithholdingEFilingForm.Pnd3A;
        var sumOverflow = false;

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var prefix = $"Entries[{i}]";
            if (entry is null)
            {
                AddError(errors, "REQUIRED", prefix, "Payee entry is required.");
                continue;
            }

            ValidateBranch(entry.PayerBranch, $"{prefix}.PayerBranch", required: true, errors);
            ValidateTaxId(entry.PayeeTaxId, $"{prefix}.PayeeTaxId", options.ValidateTaxIdChecksum, errors);

            if (!string.IsNullOrWhiteSpace(entry.PayeeLegacyTaxId))
            {
                var tin = entry.PayeeLegacyTaxId.Trim();
                if (!IsAsciiDigits(tin, LegacyTinLength))
                    AddError(errors, "MALFORMED", $"{prefix}.PayeeLegacyTaxId", "Legacy tax ID must be 10 ASCII digits.");
            }

            ValidateTextField(entry.TitleName, $"{prefix}.TitleName", 100, required: false, allowSlash: false, options.StripDisallowedCharacters, errors);
            ValidateTextField(entry.FirstName, $"{prefix}.FirstName", 100, required: true, allowSlash: false, options.StripDisallowedCharacters, errors);
            ValidateTextField(entry.LastName, $"{prefix}.LastName", 80, required: false, allowSlash: false, options.StripDisallowedCharacters, errors);

            ValidateAddress(entry.Address, $"{prefix}.Address", isPnd3Family, options.StripDisallowedCharacters, errors);

            if (entry.Items is not { Count: > 0 })
            {
                AddError(errors, "REQUIRED", $"{prefix}.Items", "Payee entry must contain at least one item.");
                continue;
            }

            var chunks = (entry.Items.Count + ItemsPerDetailRow - 1) / ItemsPerDetailRow;
            detailRowCount += chunks;

            for (var j = 0; j < entry.Items.Count; j++)
            {
                var item = entry.Items[j];
                var itemPrefix = $"{prefix}.Items[{j}]";
                if (item is null)
                {
                    AddError(errors, "REQUIRED", itemPrefix, "Item is required.");
                    continue;
                }

                itemCount++;

                if (item.DatePaid == default)
                    AddError(errors, "REQUIRED", $"{itemPrefix}.DatePaid", "Payment date is required.");
                else if (item.DatePaid.Year + BuddhistYearOffset is < 1 or > 9999)
                    AddError(errors, "OUT_OF_RANGE", $"{itemPrefix}.DatePaid", "Payment date Buddhist Era year must be between 0001 and 9999.");

                if (item.RateBasisPoints is < 0 or > MaxRateBasisPoints)
                    AddError(errors, "OUT_OF_RANGE", $"{itemPrefix}.RateBasisPoints", "Tax rate must be between 0 and 10000 basis points.");

                ValidateAmount(item.AmountPaidSatang, $"{itemPrefix}.AmountPaidSatang", errors);
                ValidateAmount(item.TaxWithheldSatang, $"{itemPrefix}.TaxWithheldSatang", errors);

                ValidateTextField(item.IncomeType, $"{itemPrefix}.IncomeType", 100, required: true, allowSlash: false, options.StripDisallowedCharacters, errors);

                if (item.Condition is not (WithholdingCondition.WithheldAtSource
                    or WithholdingCondition.PaidOnBehalfForever
                    or WithholdingCondition.PaidOnBehalfOnce))
                {
                    AddError(errors, "UNSUPPORTED_CONDITION", $"{itemPrefix}.Condition", "Condition must be WithheldAtSource (1), PaidOnBehalfForever (2), or PaidOnBehalfOnce (3).");
                }

                if (!sumOverflow && item.AmountPaidSatang >= 0 && item.TaxWithheldSatang >= 0)
                {
                    try
                    {
                        totalPaidSatang = checked(totalPaidSatang + item.AmountPaidSatang);
                        totalTaxSatang = checked(totalTaxSatang + item.TaxWithheldSatang);
                    }
                    catch (OverflowException)
                    {
                        sumOverflow = true;
                        AddError(errors, "OVERFLOW", "Header.Totals", "Aggregate totals exceed supported numeric range.");
                    }
                }
            }
        }

        if (!sumOverflow)
        {
            if (FormatSatang(totalPaidSatang).Length > MaxAmountChars)
                AddError(errors, "MAX_LENGTH", "Header.TotalPaidSatang", "Total paid amount exceeds N(15,2) max length.");
            if (FormatSatang(totalTaxSatang).Length > MaxAmountChars)
                AddError(errors, "MAX_LENGTH", "Header.TotalTaxSatang", "Total tax amount exceeds N(15,2) max length.");

            if (header.SurchargeSatang >= 0)
            {
                try
                {
                    var grandTotal = checked(totalTaxSatang + header.SurchargeSatang);
                    if (FormatSatang(grandTotal).Length > MaxAmountChars)
                        AddError(errors, "MAX_LENGTH", "Header.GrandTotalTaxSatang", "Grand total tax amount exceeds N(15,2) max length.");
                }
                catch (OverflowException)
                {
                    AddError(errors, "OVERFLOW", "Header.GrandTotalTaxSatang", "Grand total tax amount exceeds supported numeric range.");
                }
            }
        }
    }

    private static void ValidateHeader(WithholdingEFilingHeader header, WithholdingEFilingOptions options, List<WithholdingEFilingError> errors)
    {
        if (!Enum.IsDefined(header.Form))
            AddError(errors, "INVALID_ENUM", "Header.Form", "Form must be Pnd3, Pnd3A, or Pnd53.");

        ValidateTextField(header.SenderId, "Header.SenderId", 4, required: true, allowSlash: false, options.StripDisallowedCharacters, errors);
        ValidateTaxId(header.SenderTaxId, "Header.SenderTaxId", options.ValidateTaxIdChecksum, errors);

        if (!Enum.IsDefined(header.SenderRole))
            AddError(errors, "INVALID_ENUM", "Header.SenderRole", "Sender role must be between 1 and 4.");

        ValidateTaxId(header.WithholderTaxId, "Header.WithholderTaxId", options.ValidateTaxIdChecksum, errors);

        if (!Enum.IsDefined(header.Channel))
        {
            AddError(errors, "INVALID_ENUM", "Header.Channel", "Channel must be Media (1) or Internet (2).");
        }
        else
        {
            var isMedia = header.Channel == WithholdingEFilingChannel.Media;
            ValidateBranch(header.SenderBranch, "Header.SenderBranch", required: isMedia, errors);
            ValidateBranch(header.WithholderBranch, "Header.WithholderBranch", required: isMedia, errors);
            ValidateTextField(header.DepartmentName, "Header.DepartmentName", 80, required: isMedia, allowSlash: false, options.StripDisallowedCharacters, errors);

            if (!isMedia && header.BranchType == WithholdingEFilingBranchType.None)
                AddError(errors, "REQUIRED", "Header.BranchType", "Branch type is mandatory for Internet filing.");
        }

        if (!Enum.IsDefined(header.BranchType))
            AddError(errors, "INVALID_ENUM", "Header.BranchType", "Branch type must be None, Vat, or Sbt.");

        var beYear = header.TaxYearGregorian + BuddhistYearOffset;
        if (beYear is < 1 or > 9999)
            AddError(errors, "OUT_OF_RANGE", "Header.TaxYearGregorian", "Tax year must produce a 4-digit Buddhist Era year.");

        var minMonth = header.Form == WithholdingEFilingForm.Pnd3A ? 0 : 1;
        if (header.TaxMonth < minMonth || header.TaxMonth > 12)
            AddError(errors, "OUT_OF_RANGE", "Header.TaxMonth", "Tax month must be 01-12 (00 allowed only for PND3A).");

        if (header.FilingSequence is < 0 or > 99)
            AddError(errors, "OUT_OF_RANGE", "Header.FilingSequence", "Filing sequence must be between 0 and 99.");

        ValidateAmount(header.SurchargeSatang, "Header.SurchargeSatang", errors);
        ValidateAmount(header.BankTransferSatang, "Header.BankTransferSatang", errors);
        ValidateTextField(header.UserId, "Header.UserId", 20, required: true, allowSlash: false, options.StripDisallowedCharacters, errors);
    }

    private static void ValidateAddress(
        WithholdingEFilingAddress? addr,
        string prefix,
        bool isPnd3Family,
        bool stripDisallowed,
        List<WithholdingEFilingError> errors)
    {
        if (addr is null)
        {
            AddError(errors, "REQUIRED", prefix, "Address is required.");
            return;
        }

        ValidateTextField(addr.BuildingName, $"{prefix}.BuildingName", 40, required: false, allowSlash: false, stripDisallowed, errors);
        ValidateTextField(addr.RoomNo, $"{prefix}.RoomNo", 20, required: false, allowSlash: true, stripDisallowed, errors);
        ValidateTextField(addr.FloorNo, $"{prefix}.FloorNo", 20, required: false, allowSlash: false, stripDisallowed, errors);
        ValidateTextField(addr.VillageName, $"{prefix}.VillageName", 100, required: false, allowSlash: false, stripDisallowed, errors);
        ValidateTextField(addr.HouseNo, $"{prefix}.HouseNo", 20, required: false, allowSlash: true, stripDisallowed, errors);
        ValidateTextField(addr.MooNo, $"{prefix}.MooNo", 20, required: false, allowSlash: true, stripDisallowed, errors);
        ValidateTextField(addr.Soi, $"{prefix}.Soi", 100, required: false, allowSlash: true, stripDisallowed, errors);
        ValidateTextField(addr.StreetName, $"{prefix}.StreetName", 100, required: false, allowSlash: false, stripDisallowed, errors);
        ValidateTextField(addr.Tambon, $"{prefix}.Tambon", 50, required: false, allowSlash: false, stripDisallowed, errors);
        ValidateTextField(addr.Amphur, $"{prefix}.Amphur", 50, required: isPnd3Family, allowSlash: false, stripDisallowed, errors);
        ValidateTextField(addr.Province, $"{prefix}.Province", 50, required: isPnd3Family, allowSlash: false, stripDisallowed, errors);

        var postal = addr.PostalCode?.Trim();
        if (string.IsNullOrEmpty(postal))
        {
            if (isPnd3Family)
                AddError(errors, "REQUIRED", $"{prefix}.PostalCode", "Postal code is mandatory for PND3 and PND3A.");
        }
        else if (!IsAsciiDigits(postal, PostalCodeLength))
        {
            AddError(errors, "MALFORMED", $"{prefix}.PostalCode", "Postal code must be exactly 5 ASCII digits.");
        }
    }

    private static void ValidateTaxId(string? value, string field, bool checkChecksum, List<WithholdingEFilingError> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            AddError(errors, "REQUIRED", field, "Tax ID is required.");
            return;
        }

        var trimmed = value.Trim();
        if (!ThaiTaxId.IsWellFormed(trimmed))
            AddError(errors, "MALFORMED", field, "Tax ID must be exactly 13 ASCII digits.");
        else if (checkChecksum && !ThaiTaxId.HasValidChecksum(trimmed))
            AddError(errors, "INVALID_CHECKSUM", field, "Tax ID failed checksum verification.");
    }

    private static void ValidateBranch(string? value, string field, bool required, List<WithholdingEFilingError> errors)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            if (required)
                AddError(errors, "REQUIRED", field, "Branch code is required.");
            return;
        }

        if (!IsAsciiDigits(trimmed, 1, BranchLength))
            AddError(errors, "MALFORMED", field, "Branch code must be 1 to 6 ASCII digits.");
    }

    private static void ValidateAmount(long satang, string field, List<WithholdingEFilingError> errors)
    {
        if (satang < 0)
        {
            AddError(errors, "NEGATIVE_AMOUNT", field, "Amount must be non-negative.");
            return;
        }

        if (FormatSatang(satang).Length > MaxAmountChars)
            AddError(errors, "MAX_LENGTH", field, "Amount exceeds N(15,2) max length.");
    }

    private static void ValidateTextField(
        string? value,
        string field,
        int maxLength,
        bool required,
        bool allowSlash,
        bool stripDisallowed,
        List<WithholdingEFilingError> errors)
    {
        var disallowed = allowSlash ? DisallowedCharsAllowSlash : DisallowedChars;
        if (!stripDisallowed && value is not null && value.IndexOfAny(disallowed) >= 0)
        {
            AddError(errors, "DISALLOWED_CHAR", field, "Field contains a character disallowed by RD Version 2.0.");
            return;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
                AddError(errors, "REQUIRED", field, "Field is required.");
            return;
        }

        string effective;
        if (stripDisallowed)
        {
            effective = SanitizeText(value, disallowed);
            if (effective.Length == 0)
            {
                if (required)
                    AddError(errors, "REQUIRED", field, "Field is empty after removing disallowed characters.");
                return;
            }
        }
        else
        {
            effective = value.Trim();
        }

        if (effective.Length > maxLength)
            AddError(errors, "MAX_LENGTH", field, $"Field exceeds maximum length of {maxLength} characters.");
    }

    private static string SanitizeOrPass(string? value, bool stripDisallowed, bool allowSlash)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var disallowed = allowSlash ? DisallowedCharsAllowSlash : DisallowedChars;
        return stripDisallowed ? SanitizeText(value, disallowed) : value.Trim();
    }

    private static string SanitizeText(string value, char[] disallowed)
    {
        var sb = new StringBuilder(value.Length);
        var lastWasSpace = true;

        foreach (var ch in value)
        {
            if (Array.IndexOf(disallowed, ch) >= 0)
                continue;

            if (ch == ' ')
            {
                if (!lastWasSpace)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
            }
            else
            {
                sb.Append(ch);
                lastWasSpace = false;
            }
        }

        return sb.ToString().TrimEnd();
    }

    private static string NormalizeBranchOrEmpty(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length == 0 ? string.Empty : trimmed.PadLeft(BranchLength, '0');
    }

    private static string FormatForm(WithholdingEFilingForm form) => form switch
    {
        WithholdingEFilingForm.Pnd3 => "PND3",
        WithholdingEFilingForm.Pnd3A => "PND3A",
        WithholdingEFilingForm.Pnd53 => "PND53",
        _ => throw new ArgumentOutOfRangeException(nameof(form)),
    };

    private static string FormatBranchType(WithholdingEFilingBranchType branchType) => branchType switch
    {
        WithholdingEFilingBranchType.None => string.Empty,
        WithholdingEFilingBranchType.Vat => "V",
        WithholdingEFilingBranchType.Sbt => "S",
        _ => throw new ArgumentOutOfRangeException(nameof(branchType)),
    };

    private static string FormatCondition(WithholdingCondition condition) => condition switch
    {
        WithholdingCondition.WithheldAtSource => "1",
        WithholdingCondition.PaidOnBehalfForever => "2",
        WithholdingCondition.PaidOnBehalfOnce => "3",
        _ => throw new ArgumentOutOfRangeException(nameof(condition)),
    };

    private static string FormatBuddhistDate(DateOnly date) =>
        string.Create(CultureInfo.InvariantCulture, $"{date.Day:00}{date.Month:00}{date.Year + BuddhistYearOffset:0000}");

    private static string FormatSatang(long satang) =>
        ((decimal)satang / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    private static string FormatRate(int basisPoints) =>
        ((decimal)basisPoints / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    private static bool IsAsciiDigits(string value, int exactLength) =>
        value.Length == exactLength && value.All(char.IsAsciiDigit);

    private static bool IsAsciiDigits(string value, int minLength, int maxLength) =>
        value.Length >= minLength && value.Length <= maxLength && value.All(char.IsAsciiDigit);

    private static void AddError(List<WithholdingEFilingError> errors, string code, string field, string message) =>
        errors.Add(new WithholdingEFilingError(code, field, message));
}

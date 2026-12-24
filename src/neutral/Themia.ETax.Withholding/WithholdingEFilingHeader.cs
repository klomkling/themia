namespace Themia.ETax.Withholding;

/// <summary>
/// Header record inputs for Revenue Department Version 2.0 withholding tax e-Filing (PND3 / PND3A / PND53).
/// Prefer <see cref="ForPnd3"/> and <see cref="ForPnd53"/> to avoid confusing <see cref="Section48Or65"/> and <see cref="Section50Or69"/>.
/// </summary>
public sealed record WithholdingEFilingHeader
{
    /// <summary>The RD e-Filing form (<c>TAX_TYPE</c>).</summary>
    public required WithholdingEFilingForm Form { get; init; }

    /// <summary>Bank or RD sender code (<c>SENDER_ID</c>, C(4)). Defaults to <c>0000</c> for media filing.</summary>
    public string SenderId { get; init; } = "0000";

    /// <summary>13-digit sender tax/national ID (<c>SENDER_NID</c>, C(13)).</summary>
    public required string SenderTaxId { get; init; }

    /// <summary>Sender branch code (<c>SENDER_BRANCH</c>, C(6)). Left-padded with zeros to 6 digits. Mandatory for media; optional for internet.</summary>
    public string SenderBranch { get; init; } = "000000";

    /// <summary>Sender role (<c>SENDER_ROLE</c>, C(1)). Defaults to <see cref="WithholdingEFilingSenderRole.Withholder"/>.</summary>
    public WithholdingEFilingSenderRole SenderRole { get; init; } = WithholdingEFilingSenderRole.Withholder;

    /// <summary>13-digit withholder tax/national ID (<c>NID</c>, C(13)).</summary>
    public required string WithholderTaxId { get; init; }

    /// <summary>Withholder branch code (<c>BRANCH_NO</c>, C(6)). Left-padded with zeros to 6 digits. Mandatory for media; optional for internet.</summary>
    public string WithholderBranch { get; init; } = "000000";

    /// <summary>Department or division name (<c>DEPT_NAME</c>, C(80)). Mandatory for media; optional for internet.</summary>
    public string? DepartmentName { get; init; }

    /// <summary>Section 3 ter (<c>SECTION3</c>, มาตรา 3 เตรส).</summary>
    public bool Section3 { get; init; }

    /// <summary>PND3/PND3A: Section 48 bis (<c>SECTION48</c>, มาตรา 48 ทวิ). PND53: Section 65 quarter (<c>SECTION65</c>, มาตรา 65 จัตวา).</summary>
    public bool Section48Or65 { get; init; }

    /// <summary>PND3/PND3A: Section 50(3)(4)(5) (<c>SECTION50</c>, มาตรา 50(3)(4)(5)). PND53: Section 69 bis (<c>SECTION69</c>, มาตรา 69 ทวิ).</summary>
    public bool Section50Or69 { get; init; }

    /// <summary>Large Taxpayer Office flag (<c>LTO</c>). Optional for media; mandatory for internet.</summary>
    public bool IsLargeTaxpayer { get; init; }

    /// <summary>Gregorian tax year (converted to 4-digit Buddhist Era year in output).</summary>
    public required int TaxYearGregorian { get; init; }

    /// <summary>Tax month (<c>TAX_MONTH</c>): <c>1</c>–<c>12</c> (<c>0</c> allowed only for <see cref="WithholdingEFilingForm.Pnd3A"/>).</summary>
    public required int TaxMonth { get; init; }

    /// <summary>Branch tax registration type (<c>BRANCH_TYPE</c>). Optional for media; mandatory for internet.</summary>
    public WithholdingEFilingBranchType BranchType { get; init; } = WithholdingEFilingBranchType.None;

    /// <summary>Filing sequence (<c>FORM_TYPE</c>): <c>0</c> normal (<c>00</c>), <c>1</c>–<c>99</c> additional (<c>01</c>–<c>99</c>).</summary>
    public int FilingSequence { get; init; }

    /// <summary>Surcharge amount in satang (<c>SUR_AMT</c>). Must be non-negative.</summary>
    public long SurchargeSatang { get; init; }

    /// <summary>Bank transfer amount in satang (<c>TRANS_AMT</c>). Must be non-negative.</summary>
    public long BankTransferSatang { get; init; }

    /// <summary>User ID (<c>USER_ID</c>, C(20)). Media: registration reference; Internet: login ID.</summary>
    public required string UserId { get; init; }

    /// <summary>Submission channel (<c>FORM_FLAG</c>).</summary>
    public required WithholdingEFilingChannel Channel { get; init; }

    /// <summary>Creates a header for <see cref="WithholdingEFilingForm.Pnd3"/> or <see cref="WithholdingEFilingForm.Pnd3A"/> with explicit section names.</summary>
    public static WithholdingEFilingHeader ForPnd3(
        string senderTaxId,
        string withholderTaxId,
        int taxYearGregorian,
        int taxMonth,
        string userId,
        WithholdingEFilingChannel channel,
        bool isPnd3A = false,
        string senderId = "0000",
        string senderBranch = "000000",
        WithholdingEFilingSenderRole senderRole = WithholdingEFilingSenderRole.Withholder,
        string withholderBranch = "000000",
        string? departmentName = null,
        bool section3 = false,
        bool section48 = false,
        bool section50 = false,
        bool isLargeTaxpayer = false,
        WithholdingEFilingBranchType branchType = WithholdingEFilingBranchType.None,
        int filingSequence = 0,
        long surchargeSatang = 0,
        long bankTransferSatang = 0) => new()
    {
        Form = isPnd3A ? WithholdingEFilingForm.Pnd3A : WithholdingEFilingForm.Pnd3,
        SenderId = senderId,
        SenderTaxId = senderTaxId,
        SenderBranch = senderBranch,
        SenderRole = senderRole,
        WithholderTaxId = withholderTaxId,
        WithholderBranch = withholderBranch,
        DepartmentName = departmentName,
        Section3 = section3,
        Section48Or65 = section48,
        Section50Or69 = section50,
        IsLargeTaxpayer = isLargeTaxpayer,
        TaxYearGregorian = taxYearGregorian,
        TaxMonth = taxMonth,
        BranchType = branchType,
        FilingSequence = filingSequence,
        SurchargeSatang = surchargeSatang,
        BankTransferSatang = bankTransferSatang,
        UserId = userId,
        Channel = channel,
    };

    /// <summary>Creates a header for <see cref="WithholdingEFilingForm.Pnd53"/> with explicit section names.</summary>
    public static WithholdingEFilingHeader ForPnd53(
        string senderTaxId,
        string withholderTaxId,
        int taxYearGregorian,
        int taxMonth,
        string userId,
        WithholdingEFilingChannel channel,
        string senderId = "0000",
        string senderBranch = "000000",
        WithholdingEFilingSenderRole senderRole = WithholdingEFilingSenderRole.Withholder,
        string withholderBranch = "000000",
        string? departmentName = null,
        bool section3 = false,
        bool section65 = false,
        bool section69 = false,
        bool isLargeTaxpayer = false,
        WithholdingEFilingBranchType branchType = WithholdingEFilingBranchType.None,
        int filingSequence = 0,
        long surchargeSatang = 0,
        long bankTransferSatang = 0) => new()
    {
        Form = WithholdingEFilingForm.Pnd53,
        SenderId = senderId,
        SenderTaxId = senderTaxId,
        SenderBranch = senderBranch,
        SenderRole = senderRole,
        WithholderTaxId = withholderTaxId,
        WithholderBranch = withholderBranch,
        DepartmentName = departmentName,
        Section3 = section3,
        Section48Or65 = section65,
        Section50Or69 = section69,
        IsLargeTaxpayer = isLargeTaxpayer,
        TaxYearGregorian = taxYearGregorian,
        TaxMonth = taxMonth,
        BranchType = branchType,
        FilingSequence = filingSequence,
        SurchargeSatang = surchargeSatang,
        BankTransferSatang = bankTransferSatang,
        UserId = userId,
        Channel = channel,
    };
}

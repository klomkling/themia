namespace Themia.ETax.Withholding;

/// <summary>
/// A payee and their income payment items for Revenue Department Version 2.0 withholding tax e-Filing.
/// Entries with more than 3 items are automatically chunked across multiple detail rows with incrementing <c>SEQ_NO</c>.
/// </summary>
public sealed record WithholdingEFilingPayeeEntry
{
    /// <summary>Payer branch code (<c>BRANCH_NO</c>, C(6)). Left-padded with zeros to 6 digits.</summary>
    public required string PayerBranch { get; init; }

    /// <summary>Payee 13-digit tax/national ID (<c>PIN</c> / <c>NID</c>, C(13), mandatory).</summary>
    public required string PayeeTaxId { get; init; }

    /// <summary>Payee 10-digit legacy TIN (<c>TIN</c>, C(10)). Emits <c>0000000000</c> when null or empty.</summary>
    public string? PayeeLegacyTaxId { get; init; }

    /// <summary>Payee title or prefix (<c>TITLE_NAME</c>, C(100)). Emits <c>-</c> when null or empty.</summary>
    public string? TitleName { get; init; }

    /// <summary>Payee first name or juristic organization name (<c>FNAME</c>, C(100), mandatory).</summary>
    public required string FirstName { get; init; }

    /// <summary>Payee last name (<c>SNAME</c>, C(80), optional; use <c>.</c> for body of persons on PND3).</summary>
    public string? LastName { get; init; }

    /// <summary>Structured payee address (fields 27–38).</summary>
    public required WithholdingEFilingAddress Address { get; init; }

    /// <summary>One or more income payment items. The writer chunks items into groups of 3 per detail row.</summary>
    public required IReadOnlyList<WithholdingEFilingItem> Items { get; init; }
}

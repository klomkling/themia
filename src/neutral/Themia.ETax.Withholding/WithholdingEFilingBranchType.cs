namespace Themia.ETax.Withholding;

/// <summary>
/// Branch tax registration type in the Revenue Department Version 2.0 withholding tax e-Filing header (<c>BRANCH_TYPE</c>).
/// </summary>
public enum WithholdingEFilingBranchType
{
    /// <summary>Neither VAT nor Specific Business Tax (emits empty string).</summary>
    None = 0,

    /// <summary>VAT registered branch, or both VAT and SBT (<c>V</c>).</summary>
    Vat = 1,

    /// <summary>Specific Business Tax registered branch (<c>S</c>).</summary>
    Sbt = 2,
}

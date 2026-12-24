namespace Themia.ETax.Withholding;

/// <summary>
/// A single income payment item inside a <see cref="WithholdingEFilingPayeeEntry"/> (mapped to slots 1–3 per detail row).
/// </summary>
public sealed record WithholdingEFilingItem
{
    /// <summary>Gregorian payment date (formatted as BE <c>ddMMYYYY</c> in output).</summary>
    public required DateOnly DatePaid { get; init; }

    /// <summary>Tax rate in basis points (<c>0</c>–<c>10000</c>, formatted as <c>0.00</c>–<c>100.00</c>).</summary>
    public int RateBasisPoints { get; init; }

    /// <summary>Amount paid in satang (<c>N(15,2)</c>). Must be non-negative.</summary>
    public required long AmountPaidSatang { get; init; }

    /// <summary>Tax withheld in satang (<c>N(15,2)</c>). Must be non-negative.</summary>
    public required long TaxWithheldSatang { get; init; }

    /// <summary>Income type description (<c>INC_TYPE_PND1..3</c>, C(100), mandatory).</summary>
    public required string IncomeType { get; init; }

    /// <summary>Withholding condition (<c>PAY_CON1..3</c>). Only values 1, 2, and 3 are supported by RD V2.0.</summary>
    public required WithholdingCondition Condition { get; init; }
}

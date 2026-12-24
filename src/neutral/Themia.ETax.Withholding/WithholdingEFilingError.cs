namespace Themia.ETax.Withholding;

/// <summary>
/// A PII-safe validation error produced by <see cref="WithholdingEFilingWriter.Validate"/>.
/// Messages reference field paths and rules only, never raw names, addresses, or tax IDs.
/// </summary>
/// <param name="Code">Stable machine-readable error code.</param>
/// <param name="Field">Path to the invalid field (for example <c>Header.WithholderTaxId</c> or <c>Entries[0].Items[1].Condition</c>).</param>
/// <param name="Message">Human-readable description of the rule violated without echoing input values.</param>
public sealed record WithholdingEFilingError(string Code, string Field, string Message);

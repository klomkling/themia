namespace Themia.ETax.Withholding;

/// <summary>
/// Options controlling validation and encoding behavior in <see cref="WithholdingEFilingWriter"/>.
/// </summary>
public sealed class WithholdingEFilingOptions
{
    /// <summary>Whether to verify the Thai 13-digit tax/national ID checksum. Defaults to <see langword="true"/>.</summary>
    public bool ValidateTaxIdChecksum { get; set; } = true;

    /// <summary>
    /// When <see langword="false"/> (default), disallowed RD characters fail validation.
    /// When <see langword="true"/>, disallowed characters are stripped (preserving <c>/</c> in <c>HouseNo</c>, <c>Soi</c>, <c>MooNo</c>, and <c>RoomNo</c>).
    /// </summary>
    public bool StripDisallowedCharacters { get; set; }

    /// <summary>Whether <see cref="WithholdingEFilingResult.ToUtf8Bytes"/> emits a UTF-8 BOM. Defaults to <see langword="false"/>.</summary>
    public bool EmitUtf8Bom { get; set; }
}

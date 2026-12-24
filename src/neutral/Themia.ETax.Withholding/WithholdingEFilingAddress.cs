namespace Themia.ETax.Withholding;

/// <summary>
/// Structured payee address fields for the Revenue Department Version 2.0 withholding tax e-Filing detail record (fields 27–38).
/// </summary>
public sealed record WithholdingEFilingAddress
{
    /// <summary>Building name (<c>BUILD_NAME</c>, C(40), optional).</summary>
    public string? BuildingName { get; init; }

    /// <summary>Room number (<c>ROOM_NO</c>, C(20), optional). Preserves <c>/</c> such as <c>5/1</c>.</summary>
    public string? RoomNo { get; init; }

    /// <summary>Floor number (<c>FLOOR_NO</c>, C(20), optional).</summary>
    public string? FloorNo { get; init; }

    /// <summary>Village name (<c>VILLAGE_NAME</c>, C(100), optional).</summary>
    public string? VillageName { get; init; }

    /// <summary>House number (<c>ADD_NO</c>, C(20), optional). Preserves <c>/</c> for Thai house numbers such as <c>99/9</c>.</summary>
    public string? HouseNo { get; init; }

    /// <summary>Moo / village number (<c>MOO_NO</c>, C(20), optional). Preserves <c>/</c> such as <c>5/1</c>.</summary>
    public string? MooNo { get; init; }

    /// <summary>Soi / alley (<c>SOI</c>, C(100), optional). Preserves <c>/</c> such as <c>5/1</c>.</summary>
    public string? Soi { get; init; }

    /// <summary>Street / road (<c>STREET_NAME</c>, C(100), optional).</summary>
    public string? StreetName { get; init; }

    /// <summary>Sub-district / tambon (<c>TAMBON</c>, C(50), optional).</summary>
    public string? Tambon { get; init; }

    /// <summary>District / amphur (<c>AMPHUR</c>, C(50), mandatory for PND3/PND3A, optional for PND53).</summary>
    public string? Amphur { get; init; }

    /// <summary>Province (<c>PROVINCE</c>, C(50), mandatory for PND3/PND3A, optional for PND53).</summary>
    public string? Province { get; init; }

    /// <summary>5-digit postal code (<c>POSTAL_CODE</c>, C(5), mandatory for PND3/PND3A, optional for PND53).</summary>
    public string? PostalCode { get; init; }
}

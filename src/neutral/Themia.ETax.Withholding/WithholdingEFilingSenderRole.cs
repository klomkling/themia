namespace Themia.ETax.Withholding;

/// <summary>
/// Sender role in the Revenue Department Version 2.0 withholding tax e-Filing header (<c>SENDER_ROLE</c>).
/// </summary>
public enum WithholdingEFilingSenderRole
{
    /// <summary>ผู้หักภาษี ณ ที่จ่าย (<c>1</c>).</summary>
    Withholder = 1,

    /// <summary>ผู้กระทำการแทน (<c>2</c>).</summary>
    Agent = 2,

    /// <summary>ตัวกลาง (<c>3</c>).</summary>
    Intermediary = 3,

    /// <summary>ยื่นรวม (<c>4</c>).</summary>
    Combined = 4,
}

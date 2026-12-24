namespace Themia.ETax.Withholding;

/// <summary>
/// Filing submission channel in the Revenue Department Version 2.0 withholding tax e-Filing header (<c>FORM_FLAG</c>).
/// </summary>
public enum WithholdingEFilingChannel
{
    /// <summary>ยื่นสื่อฝากไฟล์ (<c>1</c>).</summary>
    Media = 1,

    /// <summary>ยื่นแบบอินเทอร์เน็ต (<c>2</c>).</summary>
    Internet = 2,
}

using System.Text;

namespace Themia.ETax.Withholding;

/// <summary>
/// Built Revenue Department Version 2.0 withholding tax e-Filing text file and control totals.
/// </summary>
public sealed class WithholdingEFilingResult
{
    private readonly bool _emitUtf8Bom;

    internal WithholdingEFilingResult(
        string content,
        string fileName,
        int detailRowCount,
        int itemCount,
        long totalPaidSatang,
        long totalTaxSatang,
        long grandTotalTaxSatang,
        bool emitUtf8Bom)
    {
        Content = content;
        FileName = fileName;
        DetailRowCount = detailRowCount;
        ItemCount = itemCount;
        TotalPaidSatang = totalPaidSatang;
        TotalTaxSatang = totalTaxSatang;
        GrandTotalTaxSatang = grandTotalTaxSatang;
        _emitUtf8Bom = emitUtf8Bom;
    }

    /// <summary>Pipe-delimited file content terminated by CR LF (<c>\r\n</c>) on every line.</summary>
    public string Content { get; }

    /// <summary>RD Version 2.0 recommended filename.</summary>
    public string FileName { get; }

    /// <summary>Number of Detail (<c>D</c>) lines emitted (<c>TOT_NUM</c>).</summary>
    public int DetailRowCount { get; }

    /// <summary>Total number of income payment items across all detail rows.</summary>
    public int ItemCount { get; }

    /// <summary>Sum of all <c>PAID_AMT1..3</c> in satang (<c>TOT_AMT</c>).</summary>
    public long TotalPaidSatang { get; }

    /// <summary>Sum of all <c>TAX_AMT1..3</c> in satang (<c>TOT_TAX</c>).</summary>
    public long TotalTaxSatang { get; }

    /// <summary><c>TotalTaxSatang + SurchargeSatang</c> in satang (<c>GTOT_TAX</c>).</summary>
    public long GrandTotalTaxSatang { get; }

    /// <summary>Encodes <see cref="Content"/> as UTF-8 bytes (without BOM by default, or with BOM when configured).</summary>
    public byte[] ToUtf8Bytes()
    {
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: _emitUtf8Bom);
        return _emitUtf8Bom
            ? encoding.GetPreamble().Concat(encoding.GetBytes(Content)).ToArray()
            : encoding.GetBytes(Content);
    }
}

using Themia.ETax;

namespace Themia.Pdf.Typst.Spike;

/// <summary>Synthetic tax invoices for the spike. No real customer data.</summary>
internal static class Cases
{
    private const int VatBasisPoints = 700;

    public static readonly IReadOnlyList<string> Names = ["one-line", "forty-lines", "discount", "long-thai-names", "tone-marks"];

    public static TaxDocumentSnapshot Get(string name) => name switch
    {
        "one-line" => Invoice([Line("Boost package", 100_000)]),
        "forty-lines" => Invoice(Enumerable.Range(1, 40).Select(i => Line($"บริการรายเดือน แพ็กเกจที่ {i}", 10_000L * i, quantity: i)).ToList()),
        "discount" => Invoice([Line("Boost package", 100_000), Line("ค่าบริการติดตั้ง", 250_000)], discount: new TaxDocumentDiscount { Description = "ส่วนลดลูกค้าเก่า", AmountExVatSatang = 35_000 }),
        "long-thai-names" => Invoice(
        [
            Line("ค่าบริการดูแลรักษาระบบสารสนเทศและฐานข้อมูลลูกค้าสัมพันธ์ประจำปีงบประมาณสองพันห้าร้อยหกสิบเก้าพร้อมค่าธรรมเนียมการโอนย้ายข้อมูลระหว่างศูนย์ข้อมูลหลักและสำรอง", 500_000),
            Line("ซอฟต์แวร์บริหารจัดการทรัพย์สินอสังหาริมทรัพย์เชิงพาณิชย์แบบครบวงจรรุ่นมาตรฐานพรีเมียมสำหรับองค์กรขนาดใหญ่", 300_000),
            Line(new string('ก', 90), 100_000),
        ]),
        "tone-marks" => Invoice(
        [
            Line("ที่พัก ปี่พาทย์ ฟ้าใส น้ำใจ กี่ผ้า ผู้ใหญ่ ผู้น้อย", 100_000),
            Line("ปู่ ผู้ จุ๊ย ซื้อ ก๊าซ เก๋ แก๊ง เบี้ย เสี่ย ชั้น ผัก", 100_000),
            Line("Mixed ภาษาไทย and English 123,456.78 ฿", 100_000),
        ]),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown case."),
    };

    private static TaxDocumentLine Line(string description, long unitPriceSatang, int quantity = 1) => new()
    {
        Description = description,
        Quantity = quantity,
        Unit = "ชิ้น",
        UnitPriceSatang = unitPriceSatang,
        AmountExVatSatang = unitPriceSatang * quantity,
    };

    private static TaxDocumentSnapshot Invoice(IReadOnlyList<TaxDocumentLine> lines, TaxDocumentDiscount? discount = null)
    {
        var exVat = lines.Sum(l => l.AmountExVatSatang) - (discount?.AmountExVatSatang ?? 0);
        var vat = VatMath.AddVat(exVat, VatBasisPoints);
        return new TaxDocumentSnapshot
        {
            Kind = TaxDocumentKind.TaxInvoiceReceipt,
            DocumentNumber = "TAX-2026-000001",
            IssueDate = new DateOnly(2026, 10, 14),
            Seller = new TaxParty { Name = "บริษัท ตัวอย่าง จำกัด", TaxId = "0105536078673", Branch = "00000", Address = "1 ถนนสุขุมวิท แขวงคลองเตย เขตคลองเตย กรุงเทพมหานคร 10110" },
            Buyer = new TaxParty { Name = "คุณสมชาย ใจดี", TaxId = "1101700230708", Branch = null, Address = "99/9 หมู่ 3 ตำบลในเมือง อำเภอเมือง จังหวัดขอนแก่น 40000" },
            Lines = lines,
            Discount = discount,
            Payment = new TaxPayment { Method = TaxPaymentMethod.Transfer, Date = new DateOnly(2026, 10, 14) },
            Totals = new TaxDocumentTotals
            {
                ExVatSatang = vat.ExVatSatang,
                VatSatang = vat.VatSatang,
                InclVatSatang = vat.InclVatSatang,
                WithheldSatang = 0,
                NetReceivedSatang = vat.InclVatSatang,
                VatRateBasisPoints = VatBasisPoints,
            },
        };
    }
}

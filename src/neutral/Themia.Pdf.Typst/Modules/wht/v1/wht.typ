// themia wht/v1: the withholding tax certificate (หนังสือรับรองการหักภาษี ณ ที่จ่าย, form 50 ทวิ), A4 portrait, one copy per render.
// IMMUTABLE once released. A changed pixel is a new version (wht/v2), never an edit: a certificate that was issued under
// /themia/wht/v1/ re-renders byte-identical only while this file stays as shipped.
//
// Import:  #import "/themia/wht/v1/wht.typ": wht-document
//          #wht-document(json("data.json"))
//
// DATA CONTRACT (the caller builds data.json). Every amount, date and word is a final display STRING: this module does no
// arithmetic, never rounds and never calls float(). The fixed wording of the official form lives here; only values come in.
//  * documentNumber, bookNumber
//  * copy1, copy2 (bools: which of the two listed copies this is), replacementCopy (bool: prints the ใบแทน mark),
//    cancelled (bool: prints the cancelled watermark)
//  * payer, payee: name, kind, address, taxId = [{cells: [string]}] (the 13-digit boxes, groups of 1,4,5,2,1),
//    legacyTaxId = [{cells: [string]}] (groups of 1,4,4,1; empty strings leave empty boxes)
//  * filingSequence (string or null), filingForms[{number, label, on}]
//  * lines[{label, indent 0..3, heading, specify, fill, hasAmount, date, paid{baht,satang}, withheld{baht,satang}}]:
//    the income table, line by line. A heading line (hasAmount false) carries no date and no amounts (they may be null).
//  * totals{paid{baht,satang}, withheld{baht,satang}, withheldInWords}
//  * funds{governmentPension, socialSecurity, providentFund}: each a string or null
//  * conditions[{number, label, on, text}]
//  * signature: null, or the file name of the payer's signature PNG/JPEG next to main.typ (e.g. "signature.png"); printed on
//    the signature line at most 11 mm high and 56 mm wide, aspect kept.
//  * issued{day, month, year}
// The module writes nothing to disk and reads nothing but what it is given. It never evals data. A row that breaks the shape
// (a tax-id group of the wrong size, an amount line without its amounts, a missing field) fails the render.

#import "/themia/th/v1/th.typ": th-setup, bold, some

#let int-dotted = (paint: black, thickness: 0.4pt, dash: "dotted")
#let int-line = 0.6pt + black
#let int-radius = 2.4mm
#let int-tax-id-sizes = (1, 4, 5, 2, 1)
#let int-legacy-id-sizes = (1, 4, 4, 1)
#let int-lines = 18
#let int-signature-max-w = 56mm
#let int-signature-max-h = 11mm
#let int-hang = ((1mm, 4mm), (5mm, 4mm), (10mm, 6.4mm), (16.7mm, 10mm))

#let int-cap(body) = text(size: 6.6pt, style: "italic", body)

// Text on a dotted baseline at least min-w wide: the blank a person fills in on the paper form.
#let int-dots(min-w, body) = context {
  let natural = measure(body).width + 2mm
  let w = if natural > min-w { natural } else { min-w }
  box(width: w, inset: (x: 1mm), stroke: (bottom: int-dotted), outset: (bottom: 0.6mm), body)
}

#let int-check(on) = box(
  width: 3.6mm, height: 3.6mm, stroke: 0.5pt + black, baseline: 0.7mm,
  if on {
    place(top + left, dx: 0.7mm, dy: 1.8mm, line(end: (0.9mm, 1mm), stroke: 0.7pt + black))
    place(top + left, dx: 1.6mm, dy: 2.8mm, line(end: (1.4mm, -2.4mm), stroke: 0.7pt + black))
  },
)

#let int-id-group(group) = box(stroke: 0.4pt + black, stack(
  dir: ltr,
  ..group.cells.enumerate().map(((i, c)) => box(
    width: 3.9mm, height: 4.5mm,
    stroke: if i == 0 { none } else { (left: (paint: black, thickness: 0.3pt, dash: "dotted")) },
    align(center + horizon, text(size: 8.6pt, c)),
  )),
))

#let int-id-boxes(groups, sizes) = {
  assert(groups.len() == sizes.len(), message: "wht/v1: a tax id must have " + str(sizes.len()) + " groups")
  for (i, group) in groups.enumerate() {
    assert(group.cells.len() == sizes.at(i), message: "wht/v1: tax id group " + str(i + 1) + " must have " + str(sizes.at(i)) + " cells")
  }
  stack(dir: ltr, ..groups.enumerate().map(((i, g)) => {
    if i > 0 { box(width: 2.2mm, height: 4.5mm, align(horizon, line(length: 100%, stroke: 0.4pt + black))) }
    int-id-group(g)
  }).flatten())
}

#let int-fill-row(label, body) = grid(
  columns: (auto, 1fr), column-gutter: 1mm, align: bottom,
  bold(label),
  box(width: 100%, inset: (left: 1mm), stroke: (bottom: int-dotted), outset: (bottom: 0.6mm), body),
)

#let int-party(heading, p, extra) = block(
  width: 100%, stroke: int-line, radius: int-radius, inset: (x: 2mm, top: 1mm, bottom: 0.8mm), above: 1.2mm, below: 0pt,
  {
    grid(
      columns: (1fr, auto, auto), column-gutter: 1mm, align: bottom + left,
      text(size: 9.6pt, bold(heading)),
      bold[เลขประจำตัวผู้เสียภาษีอากร (13 หลัก)\*],
      int-id-boxes(p.taxId, int-tax-id-sizes),
    )
    v(0.4mm)
    grid(
      columns: (auto, 1fr, auto, auto), column-gutter: 1mm, align: bottom + left,
      bold[ชื่อ],
      box(width: 100%, inset: (left: 1mm), stroke: (bottom: int-dotted), outset: (bottom: 0.6mm), bold(p.name)),
      bold[เลขประจำตัวผู้เสียภาษีอากร],
      int-id-boxes(p.legacyTaxId, int-legacy-id-sizes),
    )
    pad(left: 6mm, int-cap[(ให้ระบุว่าเป็น บุคคล นิติบุคคล บริษัท สมาคม หรือคณะบุคคล) #text(size: 7.8pt, style: "normal", bold(p.kind))])
    int-fill-row[ที่อยู่][#p.address]
    pad(left: 6mm, int-cap[(ให้ระบุ ชื่ออาคาร/หมู่บ้าน ห้องเลขที่ ชั้นที่ เลขที่ ตรอก/ซอย หมู่ที่ ถนน ตำบล/แขวง อำเภอ/เขต จังหวัด)])
    extra
  },
)

#let int-filing(data) = {
  v(0.6mm)
  grid(
    columns: (auto, 1fr), column-gutter: 3mm, align: top,
    {
      bold[ลำดับที่]
      box(width: 24mm, height: 5mm, stroke: 0.5pt + black, inset: (left: 1mm), baseline: 1.2mm, if some(data.filingSequence) { data.filingSequence })
      bold[ในแบบ]
      linebreak()
      box(width: 50mm, text(size: 6.4pt, style: "italic")[(ให้สามารถอ้างอิงหรือสอบยันกันได้ระหว่างลำดับที่ตามหนังสือรับรองฯ กับแบบยื่นรายการภาษีหักที่จ่าย)])
    },
    grid(
      columns: (33mm, 38mm, 25mm, 25mm), row-gutter: 1.6mm, align: horizon + left,
      ..data.filingForms.map(f => [#int-check(f.on) (#f.number) #bold(f.label)]),
    ),
  )
}

#let int-line-label(l) = {
  let (first, hang) = int-hang.at(l.indent)
  set par(hanging-indent: hang)
  l.label
  if l.specify and some(l.fill) {
    [ ]
    underline(stroke: int-dotted, offset: 1.2pt, l.fill)
  }
}

#let int-income(data) = {
  assert(data.lines.len() == int-lines, message: "wht/v1: the income table has " + str(int-lines) + " lines")
  let solid = 0.6pt + black
  let hair = 0.3pt + black
  let cells = ()
  for l in data.lines {
    let (first, hang) = int-hang.at(l.indent)
    cells.push(table.cell(inset: (left: first, right: 1mm, y: 0.5mm), stroke: (left: none, right: solid, top: none, bottom: none), {
      set par(hanging-indent: hang)
      int-line-label(l)
    }))
    if l.hasAmount {
      assert(l.paid != none and l.withheld != none and some(l.date), message: "wht/v1: an amount line needs a date, paid and withheld")
      let dotted = (top: (paint: black, thickness: 0.3pt, dash: "dotted"), right: solid, left: none, bottom: none)
      cells.push(table.cell(stroke: dotted, align: center, l.date))
      cells.push(table.cell(stroke: (..dotted, right: hair), align: right, l.paid.baht))
      cells.push(table.cell(stroke: dotted, align: center, l.paid.satang))
      cells.push(table.cell(stroke: (..dotted, right: hair), align: right, l.withheld.baht))
      cells.push(table.cell(stroke: (..dotted, right: none), align: center, l.withheld.satang))
    } else {
      for i in range(5) {
        cells.push(table.cell(stroke: (right: if i == 2 or i == 4 { none } else if i == 1 or i == 3 { hair } else { solid }, top: none, bottom: none, left: none), []))
      }
    }
  }
  block(width: 100%, stroke: int-line, radius: int-radius, clip: true, above: 1.2mm, below: 0pt, {
    table(
      columns: (101mm, 27mm, 28mm, 7mm, 21mm, 7mm),
      inset: (x: 1mm, y: 0.5mm), stroke: none, align: top + left,
      table.header(
        table.cell(stroke: (bottom: solid, right: solid), align: center + horizon, bold(text(size: 9pt)[ประเภทเงินได้พึงประเมินที่จ่าย])),
        table.cell(stroke: (bottom: solid, right: solid), align: center + horizon, bold(text(size: 9pt)[วัน เดือน \ หรือปีภาษี ที่จ่าย])),
        table.cell(colspan: 2, stroke: (bottom: solid, right: solid), align: center + horizon, bold(text(size: 9pt)[จำนวนเงินที่จ่าย])),
        table.cell(colspan: 2, stroke: (bottom: solid), align: center + horizon, bold(text(size: 9pt)[ภาษีที่หัก \ และนำส่งไว้])),
      ),
      ..cells,
      table.cell(stroke: (top: solid, bottom: solid, right: solid), align: right, bold[รวมเงินที่จ่ายและภาษีที่หักนำส่ง]),
      table.cell(stroke: (top: solid, bottom: solid, right: solid), []),
      table.cell(stroke: (top: solid, bottom: solid, right: hair), align: right, bold(data.totals.paid.baht)),
      table.cell(stroke: (top: solid, bottom: solid, right: solid), align: center, bold(data.totals.paid.satang)),
      table.cell(stroke: (top: solid, bottom: solid, right: hair), align: right, bold(data.totals.withheld.baht)),
      table.cell(stroke: (top: solid, bottom: solid), align: center, bold(data.totals.withheld.satang)),
    )
    block(width: 100%, inset: (x: 2.4mm, top: 0.8mm, bottom: 1.4mm), grid(
      columns: (auto, 1fr), column-gutter: 2mm, align: horizon,
      [#h(8mm)#bold[รวมเงินภาษีที่หักนำส่ง] #text(style: "italic")[(ตัวอักษร)]],
      block(width: 100%, fill: rgb("#d9d9d9"), inset: (x: 2mm, y: 0.4mm), bold[(#data.totals.withheldInWords)]),
    ))
  })
}

#let int-funds(data) = {
  let f = data.funds
  let item(label, value) = [#label #box(width: 15mm, stroke: (bottom: (paint: black, thickness: 0.4pt, dash: "dotted")), align(right, if some(value) { value })) บาท]
  block(width: 100%, stroke: int-line, radius: int-radius, inset: (x: 2mm, y: 0.8mm), above: 1.2mm, below: 0pt, text(size: 7.8pt, {
    item[เงินที่จ่ายเข้า กบข./กสจ./กองทุนสงเคราะห์ครูโรงเรียนเอกชน][#f.governmentPension]
    h(1fr)
    item[กองทุนประกันสังคม][#f.socialSecurity]
    h(1fr)
    item[กองทุนสำรองเลี้ยงชีพ][#f.providentFund]
  }))
}

#let int-conditions(data) = block(
  width: 100%, stroke: int-line, radius: int-radius, inset: (x: 2mm, y: 0.8mm), above: 1.2mm, below: 0pt,
  {
    text(size: 9.6pt, bold[ผู้จ่ายเงิน])
    h(4mm)
    for (i, c) in data.conditions.enumerate() {
      int-check(c.on)
      [(#c.number) #c.label]
      if c.on and some(c.text) { [ ]; int-dots(40mm, c.text) } else if i == data.conditions.len() - 1 and not c.on { [ ]; int-dots(40mm, []) }
      h(3mm)
    }
  },
)

#let int-signature(file) = context {
  let path = "/" + file
  let size = measure(image(path))
  if size.width / size.height > int-signature-max-w / int-signature-max-h {
    image(path, width: int-signature-max-w)
  } else {
    image(path, height: int-signature-max-h)
  }
}

#let int-bottom(data) = grid(
  columns: (39%, 1fr), column-gutter: 1.5mm, align: top,
  block(width: 100%, stroke: int-line, radius: int-radius, inset: (x: 2mm, y: 1mm), above: 0pt, below: 0pt, grid(
    columns: (11mm, 1fr), align: top,
    bold[คำเตือน],
    [ผู้มีหน้าที่ออกหนังสือรับรองการหักภาษี ณ ที่จ่าย ฝ่าฝืนไม่ปฏิบัติตามมาตรา 50 ทวิ แห่งประมวลรัษฎากร ต้องรับโทษทางอาญาตามมาตรา 35 แห่งประมวลรัษฎากร],
  )),
  block(width: 100%, stroke: int-line, radius: int-radius, inset: (x: 2mm, y: 1mm), above: 0pt, below: 0pt, {
    place(top + right, dx: -2mm, dy: 6mm, circle(width: 17mm, stroke: 0.5pt + black, inset: 0pt,
      align(center + horizon, text(size: 6.4pt)[ประทับตรา \ นิติบุคคล \ (ถ้ามี)])))
    align(center, {
      [ขอรับรองว่าข้อความและตัวเลขดังกล่าวข้างต้นถูกต้องตรงกับความจริงทุกประการ]
      v(5mm)
      pad(right: 22mm, grid(
        columns: (auto, 62mm, auto), column-gutter: 1mm, align: bottom + left,
        [ลงชื่อ],
        box(width: 100%, height: 4mm, stroke: (bottom: int-dotted), if some(data.signature) { align(center + bottom, int-signature(data.signature)) }),
        [ผู้จ่ายเงิน],
      ))
      v(1mm)
      pad(right: 22mm, [
        #box(width: 12mm, stroke: (bottom: int-dotted), outset: (bottom: 0.6mm), align(center, data.issued.day)) /
        #box(width: 22mm, stroke: (bottom: int-dotted), outset: (bottom: 0.6mm), align(center, data.issued.month)) /
        #box(width: 12mm, stroke: (bottom: int-dotted), outset: (bottom: 0.6mm), align(center, data.issued.year))
      ])
      pad(right: 22mm, text(style: "italic")[(วัน เดือน ปี ที่ออกหนังสือรับรองฯ)])
    })
  }),
)

#let int-head(data) = {
  grid(
    columns: (1fr, auto), align: top,
    block(width: 100%, inset: (left: 2mm), below: 1mm, text(size: 8pt, {
      [#bold[ฉบับที่ 1] #text(style: "italic", weight: if data.copy1 { 700 } else { 400 })[(สำหรับผู้ถูกหักภาษี ณ ที่จ่าย ใช้แนบพร้อมกับแบบแสดงรายการภาษี)]]
      linebreak()
      [#bold[ฉบับที่ 2] #text(style: "italic", weight: if data.copy2 { 700 } else { 400 })[(สำหรับผู้ถูกหักภาษี ณ ที่จ่าย เก็บไว้เป็นหลักฐาน)]]
    })),
    if data.replacementCopy { box(stroke: 1pt + black, inset: (x: 6mm), outset: (right: 2mm), text(size: 14pt, bold[ใบแทน])) },
  )
}

#let int-title(data) = block(width: 100%, inset: (y: 1mm), {
  place(top + right, dx: -2.5mm, dy: 1mm, box(width: 40mm, {
    int-dots(40mm, [เล่มที่ #bold(data.bookNumber)])
    linebreak()
    int-dots(40mm, [เลขที่ #bold(data.documentNumber)])
  }))
  align(center, {
    text(size: 13pt, bold[หนังสือรับรองการหักภาษี ณ ที่จ่าย])
    linebreak()
    text(size: 9.5pt)[ตามมาตรา 50 ทวิ แห่งประมวลรัษฎากร]
  })
})

#let int-note = block(width: 100%, above: 1mm, below: 0pt, inset: (left: 2mm), text(size: 7.8pt, grid(
  columns: (auto, 1fr), column-gutter: 4mm, align: top,
  [หมายเหตุ เลขประจำตัวผู้เสียภาษีอากร (13 หลัก)\* หมายถึง],
  [1. กรณีบุคคลธรรมดาไทย ให้ใช้เลขประจำตัวประชาชนของกรมการปกครอง \
   2. กรณีนิติบุคคล ให้ใช้เลขทะเบียนนิติบุคคลของกรมพัฒนาธุรกิจการค้า \
   3. กรณีอื่นๆ นอกเหนือจาก 1. และ 2. ให้ใช้เลขประจำตัวผู้เสียภาษีอากร (13 หลัก) ของกรมสรรพากร],
)))

#let wht-document(data) = {
  set page(
    paper: "a4", margin: 8mm,
    background: if data.cancelled {
      align(center + horizon, rotate(-30deg, text(size: 80pt, weight: 700, fill: rgb(200, 0, 0, 18%))[ยกเลิก CANCELLED]))
    },
  )
  show: th-setup
  set text(size: 8.8pt, top-edge: "ascender", bottom-edge: "descender")
  set par(leading: 0.2em)
  int-head(data)
  block(width: 100%, stroke: int-line, inset: 1.2mm, above: 0pt, below: 0pt, {
    int-title(data)
    int-party([ผู้มีหน้าที่หักภาษี ณ ที่จ่าย :-], data.payer, none)
    int-party([ผู้ถูกหักภาษี ณ ที่จ่าย :-], data.payee, int-filing(data))
    int-income(data)
    int-funds(data)
    int-conditions(data)
    v(1.2mm)
    int-bottom(data)
  })
  int-note
}

// themia taxabb/v1: abbreviated tax invoice / receipt (Thai Revenue Code §86/6), A4 portrait, paged, in the tax/v2 card-and-chip look.
// IMMUTABLE once released. A changed pixel is a new version (taxabb/v2), never an edit: a template that imports
// /themia/taxabb/v1/ keeps re-rendering an issued document byte-identical only while this file stays as shipped.
//
// Import:  #import "/themia/taxabb/v1/taxabb.typ": taxabb-document
//          #taxabb-document(json("data.json"))
// Reuses the public blocks of /themia/tax/v2/tax.typ (payment-row, signature-boxes, foot, chip, card, money-cell).
// Everything prefixed int- is internal and not part of the API.
//
// DATA CONTRACT (produced by TaxDocumentTypstData.ForTaxAbbreviatedV1):
//  * Money, quantities, dates and the amount in words are final display STRINGS; this module never does arithmetic.
//  * titleTh/titleEn, markerTh/markerEn, documentNumber, issueDate, amountInWords, cancelled (bool)
//  * replacement: null, or {number, date} of the document this one replaces (printed in the document card)
//  * seller: name, address, taxId, branchTh, branchEn
//  * NO buyer field is read or printed (§86/6 abbreviated form).
//  * totals: subtotal (ex VAT), rate, vat, total (VAT included)
//  * payment: cash, transfer, card, mobileBanking, wallet (bools), date
//  * pages[]: number, count, full, closing, broughtForward / carriedForward {amount},
//             rows[]: number, description, quantity, unitPrice, amount (ex VAT)
// Line amounts and subtotal are explicitly labelled ex-VAT; the Grand Total bar carries the statutory VAT-included statement (§86/6(5)).

#import "/themia/th/v1/th.typ": th-setup, en, bold, some
#import "/themia/tax/v2/tax.typ": payment-row, signature-boxes, foot, chip, card, money-cell

#let int-navy = rgb("#1f3a5f")
#let int-tint = rgb("#eef2f7")
#let int-hair = 0.4pt + luma(170)
#let int-cell-h = 8.5mm

#let int-party-ids(p) = {
  if some(p.taxId) {
    chip(text(size: 7.6pt)[เลขประจำตัวผู้เสียภาษี #en[(Tax ID)] #h(1mm) #text(tracking: 0.08em, weight: 700, p.taxId)])
  }
  if some(p.branchTh) {
    [ ]
    chip(text(size: 7.6pt)[#p.branchTh #en[(#p.branchEn)]])
  }
}

#let int-seller(data, full) = {
  let s = data.seller
  block(below: if full and some(s.address) { 2.5mm } else { 0pt }, bold(text(size: if full { 12pt } else { 10pt }, fill: int-navy, s.name)))
  if full and some(s.address) { block(below: 0pt, text(size: 8pt, s.address)) }
  v(3mm)
  int-party-ids(s)
}

#let int-title(data, continued) = align(right)[
  #box(fill: int-navy, radius: 1mm, inset: (x: 2.2mm, y: 0.8mm), text(size: 8pt, weight: 700, fill: white)[#data.markerTh #en[(#data.markerEn)]])
  #v(3.6mm)
  #bold(text(size: 13pt, fill: int-navy, data.titleTh))
  #linebreak()
  #text(size: 7.5pt)[#data.titleEn#if continued [ (ต่อ / continued)]]
]

#let int-meta-card(data) = card([เลขที่เอกสาร], [Document], {
  set text(size: 8.2pt)
  [เลขที่ #en[(No.)] #bold(data.documentNumber) \ วันที่ #en[(Date)] #bold(data.issueDate)]
  if some(data.replacement) {
    [ \ ใบแทนของเลขที่ #en[(Replaces)] #bold(data.replacement.number) #data.replacement.date]
  }
})

#let int-head(data, full) = {
  grid(
    columns: (1fr, auto), column-gutter: 4mm, align: top,
    int-seller(data, full), int-title(data, not full),
  )
  v(3mm)
  if full {
    int-meta-card(data)
  } else {
    text(size: 8pt)[เลขที่ #en[(No.)] #bold(data.documentNumber) #h(3mm) วันที่ #en[(Date)] #bold(data.issueDate)]
    v(1.5mm)
    line(length: 100%, stroke: int-hair)
  }
}

#let int-items-table(pg) = {
  let carry(label-th, label-en, amount) = (
    table.cell(colspan: 4, align: right + horizon, block(height: int-cell-h, align(horizon, bold[#label-th #en[(#label-en)]]))),
    table.cell(align: right + horizon, bold(amount)),
  )
  let rows = ()
  if pg.broughtForward != none { rows += carry([ยอดยกมา], [Brought forward], pg.broughtForward.amount) }
  for r in pg.rows {
    rows += (
      table.cell(align: center + horizon, block(height: int-cell-h, align(horizon + center, r.number))),
      table.cell(align: left + horizon, inset: (x: 1.5mm, y: 2mm), r.description),
      money-cell(r.quantity),
      money-cell(r.unitPrice),
      money-cell(r.amount),
    )
  }
  if pg.carriedForward != none { rows += carry([ยอดยกไป], [Carried forward], pg.carriedForward.amount) }

  let th(th-text, en-text, a: center) = table.cell(
    fill: int-tint, align: a + horizon,
    block(height: 13mm, align(horizon + a, { set par(leading: 0.5em); text(fill: int-navy, bold[#th-text \ #en[#en-text]]) })),
  )
  v(3mm)
  table(
    columns: (9%, 44%, 10%, 16%, 21%),
    stroke: int-hair, inset: (x: 1.5mm, y: 0pt), align: horizon,
    table.header(
      th([ลำดับ], [No.]), th([รายการ], [Description], a: left),
      th([จำนวน], [Qty], a: right), th([ราคาต่อหน่วย], [Unit price], a: right), th([จำนวนเงินก่อนภาษี], [Amount ex VAT], a: right),
    ),
    ..rows,
  )
}

#let int-total-line(label-th, label-en, value, strong: false) = grid(
  columns: (1fr, auto), inset: (x: 2.4mm, y: 2.9mm),
  text(size: 8pt, weight: if strong { 700 } else { 400 })[#label-th #en[#label-en]],
  align(right, text(size: 8pt, weight: if strong { 700 } else { 400 }, value)),
)

#let int-bar(label-th, label-en, value) = block(
  width: 100%, fill: int-navy, radius: 1mm, inset: (x: 2.4mm, y: 2.4mm),
  grid(
    columns: (1fr, auto),
    column-gutter: 2mm,
    text(size: 9pt, weight: 700, fill: white)[#label-th #text(size: 6.5pt, weight: 400)[#label-en]],
    align(right + horizon, text(size: 9.5pt, weight: 700, fill: white, value)),
  ),
)

#let int-totals-stack(data) = {
  let t = data.totals
  let lines = (
    int-total-line([มูลค่าก่อนภาษี], [Subtotal ex VAT], t.subtotal),
    int-total-line([ภาษีมูลค่าเพิ่ม #t.rate], [VAT #t.rate], t.vat),
    int-bar([จำนวนเงินรวมทั้งสิ้น (รวมภาษีมูลค่าเพิ่มแล้ว)], [Total (VAT included)], t.total),
  )
  v(3mm)
  grid(
    columns: (1fr, 92mm), column-gutter: 3mm, align: top,
    card([จำนวนเงินตัวอักษร], [Amount in words], bold(text(size: 8.5pt, data.amountInWords))),
    grid(columns: 1fr, row-gutter: 1.5mm, ..lines),
  )
}

#let int-watermark = place(center + horizon, rotate(-28deg, block(
  stroke: 2pt + luma(120).transparentize(55%), radius: 2mm, inset: (x: 8mm, y: 3mm),
  text(size: 46pt, weight: 700, fill: luma(120).transparentize(55%))[ยกเลิก CANCELLED],
)))

/// The whole abbreviated tax invoice / receipt: one entry of data.pages per page, already split by the caller.
#let taxabb-document(data) = {
  set page(paper: "a4", margin: (x: 10mm, y: 6mm), background: if data.cancelled { int-watermark } else { none })
  show: th-setup
  set par(leading: 0.93em)
  for pg in data.pages {
    int-head(data, pg.full)
    int-items-table(pg)
    if pg.closing {
      int-totals-stack(data)
      payment-row(data)
      signature-boxes(data)
    } else {
      align(right, text(size: 7.5pt)[ต่อหน้าถัดไป #en[(Continued on next page)]])
    }
    foot(data, pg)
    if pg.number != pg.count { pagebreak() }
  }
}

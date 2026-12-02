// themia taxnote/v2: credit note and debit note, A4 portrait, paged, in the same look as tax/v2.
// IMMUTABLE once released. A changed pixel is a new version (taxnote/v3), never an edit.
//
// Import:  #import "/themia/taxnote/v2/taxnote.typ": taxnote-document
//          #taxnote-document(json("data.json"))
// Reuses the public blocks of /themia/tax/v2/tax.typ (head, foot, card, chip, money-cell). Everything prefixed
// int- is internal and not part of the API.
//
// DATA CONTRACT: the tax/v1 data.json of a credit or debit note, plus `noteValues` (added by ForTaxNoteV2):
//  * Money, dates and the amount in words are final display STRINGS; this module never does arithmetic.
//  * titleTh/titleEn, markerTh/markerEn, documentNumber, issueDate, amountInWords, cancelled (bool), credit (bool)
//  * original: {number, date} of the tax invoice this note refers to (printed under the buyer and document cards)
//  * replacement: null, or {number, date} (printed in the document card by tax/v2 head)
//  * reasons: null (debit note) or [{th, en, on}] (credit note, five reasons); reasonText: free text
//  * noteValues: {mode, originalValue, correctedValue, refundedNet}; mode is "fullCancellation" or "adjustment".
//    Values include VAT and may be null. Line values (Original, Correct, Difference) exclude VAT.
//  * totals: subtotal (the difference before VAT), vat, rate, total (the credited or debited amount incl. VAT)
//  * pages[]: number, count, full, closing, broughtForward / carriedForward {original, correct, amount},
//             rows[]: number, description, original, correct, difference (original and correct may be null: printed blank)
// Absent optional data is omitted, never printed empty. There is no payment row or receiver signature.
//  * logo: null, or the file name of the seller's PNG/JPEG next to main.typ, printed by tax/v2 head.
// Line spacing: every vertical rhythm is 1.5x the first draft, as in tax/v2; `taxnote-document` sets paragraph leading to 0.93em.

#import "/themia/th/v1/th.typ": th-setup, en, bold, some
#import "/themia/tax/v2/tax.typ": head, foot, card, money-cell

#let int-navy = rgb("#1f3a5f")
#let int-tint = rgb("#eef2f7")
#let int-hair = 0.4pt + luma(170)
#let int-cell-h = 8.5mm

// Same box for ticked and empty: the mark is placed, not laid out, so both sit on one baseline.
#let int-tick(on) = box(
  width: 3mm, height: 3mm, stroke: 0.5pt + black, baseline: 0.6mm,
  if on { place(center + horizon, rect(width: 1.6mm, height: 1.6mm, fill: black, stroke: none)) },
)

#let int-original-ref(data) = card([อ้างอิงใบกำกับภาษีเดิม], [Original tax invoice], {
  set text(size: 8.2pt)
  [เลขที่ #en[(No.)] #bold(data.original.number) #h(3mm) วันที่ #en[(Date)] #bold(data.original.date)]
})

#let int-note-table(pg) = {
  let carry(label-th, label-en, c) = (
    table.cell(colspan: 2, align: right + horizon, block(height: int-cell-h, align(horizon, bold[#label-th #en[(#label-en)]]))),
    money-cell(c.original), money-cell(c.correct), table.cell(align: right + horizon, bold(c.amount)),
  )
  let rows = ()
  if pg.broughtForward != none { rows += carry([ยอดยกมา], [Brought forward], pg.broughtForward) }
  for r in pg.rows {
    rows += (
      table.cell(align: center + horizon, block(height: int-cell-h, align(horizon + center, r.number))),
      table.cell(align: left + horizon, inset: (x: 1.5mm, y: 2mm), r.description),
      money-cell(r.original), money-cell(r.correct), money-cell(r.difference),
    )
  }
  if pg.carriedForward != none { rows += carry([ยอดยกไป], [Carried forward], pg.carriedForward) }

  let th(th-text, en-text, a: center, note: none) = table.cell(
    fill: int-tint, align: a + horizon,
    block(height: 17mm, align(horizon + a, { set par(leading: 0.5em); text(fill: int-navy, bold[#th-text \ #en[#en-text]#if note != none [ \ #en[#note]]]) })),
  )
  v(3mm)
  table(
    columns: (8%, 38%, 18%, 18%, 18%),
    stroke: int-hair, inset: (x: 1.5mm, y: 0pt), align: horizon,
    table.header(
      th([ลำดับ], [No.]), th([รายการ], [Description], a: left),
      th([มูลค่าเดิม], [Original], a: right, note: [(ก่อน VAT / ex VAT)]),
      th([มูลค่าที่ถูกต้อง], [Correct], a: right, note: [(ก่อน VAT / ex VAT)]),
      th([ผลต่าง], [Difference], a: right, note: [(ก่อน VAT / ex VAT)]),
    ),
    ..rows,
  )
}

#let int-line(label-th, label-en, value, strong: false) = grid(
  columns: (1fr, auto), inset: (x: 2.4mm, y: 2.9mm),
  text(size: 8pt, weight: if strong { 700 } else { 400 })[#label-th #en[#label-en]],
  align(right, text(size: 8pt, weight: if strong { 700 } else { 400 }, value)),
)

#let int-bar(label-th, label-en, value) = block(
  width: 100%, fill: int-navy, radius: 1mm, inset: (x: 2.4mm, y: 2.4mm),
  grid(
    columns: (1fr, auto),
    text(size: 9.5pt, weight: 700, fill: white)[#label-th #text(size: 6.8pt, weight: 400)[#label-en]],
    text(size: 9.5pt, weight: 700, fill: white, value),
  ),
)

#let int-summary(data) = {
  let t = data.totals
  let nv = data.noteValues
  let lines = ()
  if some(nv) and nv.mode == "fullCancellation" {
    lines.push(int-line([ยกเลิกทั้งฉบับ], [Full cancellation], [], strong: true))
  }
  if some(nv) and some(nv.originalValue) {
    lines.push(int-line([มูลค่าตามใบกำกับภาษีเดิม (รวม VAT)], [Original], nv.originalValue))
  }
  if some(nv) and some(nv.correctedValue) {
    lines.push(int-line([มูลค่าที่ถูกต้อง (รวม VAT)], [Correct], nv.correctedValue))
  }
  lines.push(int-line([ผลต่างรวม (ก่อน VAT)], [Difference ex VAT], t.subtotal))
  lines.push(int-line([ภาษีมูลค่าเพิ่ม #t.rate], [VAT #t.rate], t.vat))
  if data.credit {
    lines.push(int-bar([ยอดลดหนี้รวม VAT], [Credit total], t.total))
  } else {
    lines.push(int-bar([ยอดเพิ่มหนี้รวม VAT], [Debit total], t.total))
  }
  if some(nv) and some(nv.refundedNet) {
    lines.push(int-line([เงินที่คืนจริง], [Cash refunded], nv.refundedNet, strong: true))
  }
  v(3mm)
  grid(
    columns: (1fr, 84mm), column-gutter: 3mm, align: top,
    card(
      if data.credit { [จำนวนเงินที่ลดหนี้ตัวอักษร] } else { [จำนวนเงินที่เพิ่มหนี้ตัวอักษร] },
      if data.credit { [Credited amount in words] } else { [Debited amount in words] },
      bold(text(size: 8.5pt, data.amountInWords)),
    ),
    grid(columns: 1fr, row-gutter: 1.5mm, ..lines),
  )
}

#let int-reason(data) = {
  v(3mm)
  card([เหตุผลในการลดหนี้/เพิ่มหนี้], [Reason for the credit/debit note], {
    set text(size: 8pt)
    if some(data.reasons) {
      for r in data.reasons [#int-tick(r.on) #r.th #en[(#r.en)] #h(3mm)]
      parbreak()
      v(1.5mm)
    }
    if some(data.reasonText) { data.reasonText }
  })
}

#let int-signature(name) = {
  v(3mm)
  grid(
    columns: (1fr, 1fr), column-gutter: 3mm,
    [],
    block(width: 100%, stroke: int-hair, radius: 1.2mm, inset: 3mm, breakable: false, align(center, text(size: 7.5pt)[
      #v(13.5mm)
      #line(length: 100%, stroke: 0.5pt + black)
      #v(2.5mm)
      #set par(leading: 1.45em)
      ผู้มีอำนาจลงนาม #en[(Authorized signature)] \ #name
      \ วันที่ #en[(Date)] ....../....../......
    ])),
  )
}

#let int-watermark = place(center + horizon, rotate(-28deg, block(
  stroke: 2pt + luma(120).transparentize(55%), radius: 2mm, inset: (x: 8mm, y: 3mm),
  text(size: 46pt, weight: 700, fill: luma(120).transparentize(55%))[ยกเลิก CANCELLED],
)))

/// The whole document: one entry of data.pages per page, already split by the caller.
#let taxnote-document(data) = {
  set page(paper: "a4", margin: (x: 10mm, y: 6mm), background: if data.cancelled { int-watermark } else { none })
  show: th-setup
  set par(leading: 0.93em)
  for pg in data.pages {
    head(data, pg.full, extra: int-original-ref(data))
    int-note-table(pg)
    if pg.closing {
      int-summary(data)
      int-reason(data)
      int-signature(data.seller.name)
    } else {
      align(right, text(size: 7.5pt)[ต่อหน้าถัดไป #en[(Continued on next page)]])
    }
    foot(data, pg)
    if pg.number != pg.count { pagebreak() }
  }
}

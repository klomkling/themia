// themia tax/v2: legally required tax-document parts, A4 portrait, paged, in the card-and-chip look.
// IMMUTABLE once released. A changed pixel is a new version (tax/v3), never an edit: a template that imports
// /themia/tax/v2/ keeps re-rendering an issued document byte-identical only while this file stays as shipped.
//
// Import:  #import "/themia/tax/v2/tax.typ": tax-document
//          #tax-document(json("data.json"))
// API (exported for a template that lays out its own page, and for taxnote/v2):
//          head, items-table, totals-stack, payment-row, signature-boxes, foot, chip, card, money-cell, tax-document.
// Everything prefixed int- is internal and not part of the API.
//
// DATA CONTRACT: identical to tax/v1 (the same data.json), plus the two fields v1 ignored:
//  * Money, quantities, dates and the amount in words are final display STRINGS. Typst parses JSON numbers as
//    float, so this module never does arithmetic on money and never calls float().
//  * titleTh/titleEn, markerTh/markerEn, documentNumber, issueDate, amountInWords, cancelled (bool)
//  * replacement: null, or {number, date} of the document this one replaces (printed in the meta card)
//  * seller / buyer: name, address, taxId, branchTh, branchEn
//  * totals: purchase, discount, discountLabel, subtotal, rate, vat, total, withheld, netReceived
//  * payment: cash, transfer, card, mobileBanking, wallet (bools), date
//  * pages[]: number, count, full, closing, multi, broughtForward{amount}, carriedForward{amount},
//             rows[]: number, description, quantity, unitPrice, amount
// Absent optional data (address, tax id, branch, replacement, discount, withholding) is omitted, never printed empty.
//  * logo: null, or the file name of the seller's PNG/JPEG next to main.typ (e.g. "logo.png"); printed in the page head
//    at most 16 mm high (13 mm in the compact head) and 40 mm wide, aspect kept. Absent = no logo, layout unchanged.
// There is no remarks, PO number or due date: the contract does not carry them. Sarabun digits have a fixed
// advance width, so right-aligned figure columns line up without OpenType tnum.
// Line spacing: every vertical rhythm (row heights, insets, gaps, signature room) is 1.5x the first v2 draft, and `tax-document` sets paragraph leading to 0.93em (1.5x th/v1's 0.62em). A template that imports `head` or
// `items-table` and lays out its own page gets th/v1's leading unless it sets one itself.

#import "/themia/th/v1/th.typ": th-setup, en, bold, some

#let int-navy = rgb("#1f3a5f")
#let int-tint = rgb("#eef2f7")
#let int-hair = 0.4pt + luma(170)
#let int-cell-h = 8.5mm

/// An unbreakable tinted label, e.g. a tax id or a branch.
// Same box for ticked and empty: the mark is placed, not laid out, so both have identical metrics and sit on one baseline.
#let int-tick(on) = box(
  width: 3mm, height: 3mm, stroke: 0.5pt + black, baseline: 0.6mm,
  if on { place(center + horizon, rect(width: 1.6mm, height: 1.6mm, fill: black, stroke: none)) },
)

/// Two side-by-side blocks stretched to the taller one's height (same top and bottom edge). `make-l` / `make-r` take a height (`auto` to measure).
#let int-equal-pair(widths, gutter, make-l, make-r) = layout(size => {
  let ws = widths(size.width)
  let hl = measure(make-l(auto), width: ws.at(0)).height
  let hr = measure(make-r(auto), width: ws.at(1)).height
  let h = if hl > hr { hl } else { hr }
  grid(columns: ws, column-gutter: gutter, align: top, make-l(h), make-r(h))
})

#let chip(body) = box(fill: int-tint, radius: 1mm, inset: (x: 1.6mm, y: 1mm), baseline: 1mm, body)

/// A bordered, lightly tinted block with a small section label above its content.
#let card(label-th, label-en, body, height: auto) = block(
  width: 100%, height: height, fill: int-tint, radius: 1.2mm, inset: (x: 2.4mm, y: 2.7mm), breakable: false,
)[
  #text(size: 6.8pt, fill: int-navy, weight: 700)[#label-th #en[(#label-en)]]
  #parbreak()
  #v(2.4mm)
  #body
]

#let money-cell(v) = align(right + horizon, if some(v) { v } else { [] })

#let int-party-ids(p) = {
  if some(p.taxId) {
    chip(text(size: 7.6pt)[เลขประจำตัวผู้เสียภาษี #en[(Tax ID)] #h(1mm) #text(tracking: 0.08em, weight: 700, p.taxId)])
  }
  if some(p.branchTh) {
    [ ]
    chip(text(size: 7.6pt)[#p.branchTh #en[(#p.branchEn)]])
  }
}

#let int-logo-max-w = 40mm

/// The logo scaled to fit a max-w x height box, aspect kept: wide images are limited by width, others by height.
#let int-logo(file, height) = context {
  let path = "/" + file
  let size = measure(image(path))
  if size.width / size.height > int-logo-max-w / height { image(path, width: int-logo-max-w) } else { image(path, height: height) }
}

#let int-seller(data, full) = {
  let s = data.seller
  let text-block = {
    block(below: if full and some(s.address) { 2.5mm } else { 0pt }, bold(text(size: if full { 12pt } else { 10pt }, fill: int-navy, s.name)))
    if full and some(s.address) { block(below: 0pt, text(size: 8pt, s.address)) }
    v(3mm)
    int-party-ids(s)
  }
  if some(data.logo) {
    grid(columns: (auto, 1fr), column-gutter: 3mm, align: top, int-logo(data.logo, if full { 16mm } else { 13mm }), text-block)
  } else {
    text-block
  }
}

#let int-title(data, continued) = align(right)[
  #box(fill: int-navy, radius: 1mm, inset: (x: 2.2mm, y: 0.8mm), text(size: 8pt, weight: 700, fill: white)[#data.markerTh #en[(#data.markerEn)]])
  #v(3.6mm)
  #bold(text(size: 13pt, fill: int-navy, data.titleTh))
  #linebreak()
  #text(size: 7.5pt)[#data.titleEn#if continued [ (ต่อ / continued)]]
]

#let int-meta-card(data, height: auto) = card([เลขที่เอกสาร], [Document], height: height, {
  set text(size: 8.2pt)
  [เลขที่ #en[(No.)] #bold(data.documentNumber) \ วันที่ #en[(Date)] #bold(data.issueDate)]
  if some(data.replacement) {
    [ \ ใบแทนของเลขที่ #en[(Replaces)] #bold(data.replacement.number) #data.replacement.date]
  }
})

#let int-buyer-card(data, height: auto) = {
  let b = data.buyer
  card([ผู้ซื้อ], [Buyer], height: height, {
    set text(size: 8pt)
    block(below: if some(b.address) { 2.5mm } else { 0pt }, bold(text(size: 9pt, b.name)))
    if some(b.address) { block(below: 0pt, b.address) }
    if some(b.taxId) or some(b.branchTh) { v(3mm); int-party-ids(b) }
  })
}

/// Page head. Full: seller, title, buyer and document cards. Compact (later pages): seller, title, document line.
/// `extra` is an optional block printed under the cards (taxnote/v2 puts the original-invoice reference there).
#let head(data, full, extra: none) = {
  grid(
    columns: (1fr, auto), column-gutter: 4mm, align: top,
    int-seller(data, full), int-title(data, not full),
  )
  v(3mm)
  if full {
    int-equal-pair(w => (w - 62mm - 2.5mm, 62mm), 2.5mm, h => int-buyer-card(data, height: h), h => int-meta-card(data, height: h))
    if extra != none { v(2.25mm); extra }
  } else {
    text(size: 8pt)[เลขที่ #en[(No.)] #bold(data.documentNumber) #h(3mm) วันที่ #en[(Date)] #bold(data.issueDate)]
    v(1.5mm)
    line(length: 100%, stroke: int-hair)
  }
}

#let items-table(pg) = {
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
    columns: (9%, 47%, 10%, 16%, 18%),
    stroke: int-hair, inset: (x: 1.5mm, y: 0pt), align: horizon,
    table.header(
      th([ลำดับ], [No.]), th([รายการ], [Description], a: left),
      th([จำนวน], [Qty], a: right), th([ราคาต่อหน่วย], [Unit price], a: right), th([จำนวนเงิน], [Amount], a: right),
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
    text(size: 9.5pt, weight: 700, fill: white)[#label-th #text(size: 6.8pt, weight: 400)[#label-en]],
    text(size: 9.5pt, weight: 700, fill: white, value),
  ),
)

/// Amount in words (left) and the totals stack (right). The final figure is the filled bar.
#let totals-stack(data) = {
  let t = data.totals
  let lines = ()
  if some(t.discount) {
    lines.push(int-total-line([รวมเป็นเงิน], [Purchase], t.purchase))
    lines.push(int-total-line([หัก #t.discountLabel], [Less], t.discount))
    lines.push(int-total-line([มูลค่าหลังหักส่วนลด], [Remaining], t.subtotal))
  } else {
    lines.push(int-total-line([รวมเป็นเงิน], [Subtotal], t.subtotal))
  }
  lines.push(int-total-line([ภาษีมูลค่าเพิ่ม #t.rate], [VAT #t.rate], t.vat))
  if some(t.withheld) {
    lines.push(int-total-line([จำนวนเงินรวมทั้งสิ้น], [Total], t.total, strong: true))
    lines.push(int-total-line([หักภาษี ณ ที่จ่าย], [Withholding tax], t.withheld))
    lines.push(int-bar([ยอดรับสุทธิ], [Net received], t.netReceived))
  } else {
    lines.push(int-bar([จำนวนเงินรวมทั้งสิ้น], [Total], t.total))
  }
  v(3mm)
  grid(
    columns: (1fr, 76mm), column-gutter: 3mm, align: top,
    card([จำนวนเงินตัวอักษร], [Amount in words], bold(text(size: 8.5pt, data.amountInWords))),
    grid(columns: 1fr, row-gutter: 1.5mm, ..lines),
  )
}

#let payment-row(data) = {
  let p = data.payment
  v(3mm)
  block(width: 100%, fill: int-tint, radius: 1.2mm, inset: (x: 2.4mm, y: 4mm), text(size: 6.8pt, grid(
    columns: (1fr, auto), column-gutter: 3mm, align: horizon,
    [
      #bold[ได้รับเงินแล้วโดย] #en[(Received by)] #h(1mm)
      #int-tick(p.cash) เงินสด #en[(Cash)] #h(1mm)
      #int-tick(p.transfer) โอนเงิน #en[(Transfer)] #h(1mm)
      #int-tick(p.card) บัตร #en[(Card)] #h(1mm)
      #int-tick(p.mobileBanking) แอปธนาคาร #en[(Mobile banking)] #h(1mm)
      #int-tick(p.wallet) อีวอลเล็ต #en[(Wallet)]
    ],
    [วันที่รับเงิน #box(width: 19mm, stroke: (bottom: 0.5pt + black), align(center, if some(p.date) { p.date } else { [] }))],
  )))
}

#let int-signature(label-th, label-en, name: none, height: auto) = block(width: 100%, height: height, stroke: int-hair, radius: 1.2mm, inset: 3mm, breakable: false, align(center, text(size: 7.5pt)[
  #v(13.5mm)
  #line(length: 100%, stroke: 0.5pt + black)
  #v(2.5mm)
  #set par(leading: 1.45em)
  #label-th #en[(#label-en)]
  #if name != none [ \ #name ]
  \ วันที่ #en[(Date)] ....../....../......
]))

/// The receiver's signature (the seller's collector, as in v1) and the authorized signer, who is the seller.
#let signature-boxes(data) = {
  v(3mm)
  int-equal-pair(w => ((w - 3mm) / 2, (w - 3mm) / 2), 3mm,
    h => int-signature([ผู้รับเงิน], [Receiver signature], height: h),
    h => int-signature([ผู้มีอำนาจลงนาม], [Authorized signature], name: data.seller.name, height: h))
}

#let foot(data, pg) = {
  v(1fr)
  text(size: 6.5pt, grid(
    columns: (1fr, auto),
    [เลขที่ #data.documentNumber],
    [หน้า #pg.number/#pg.count #en[(Page #pg.number/#pg.count)]],
  ))
}

#let int-watermark = place(center + horizon, rotate(-28deg, block(
  stroke: 2pt + luma(120).transparentize(55%), radius: 2mm, inset: (x: 8mm, y: 3mm),
  text(size: 46pt, weight: 700, fill: luma(120).transparentize(55%))[ยกเลิก CANCELLED],
)))

/// The whole document: one entry of data.pages per page, already split by the caller.
#let tax-document(data) = {
  set page(paper: "a4", margin: (x: 10mm, y: 6mm), background: if data.cancelled { int-watermark } else { none })
  show: th-setup
  set par(leading: 0.93em)
  for pg in data.pages {
    head(data, pg.full)
    items-table(pg)
    if pg.closing {
      totals-stack(data)
      payment-row(data)
      signature-boxes(data)
    } else {
      align(right, text(size: 7.5pt)[ต่อหน้าถัดไป #en[(Continued on next page)]])
    }
    foot(data, pg)
    if pg.number != pg.count { pagebreak() }
  }
}

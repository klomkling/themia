// themia tax/v1: legally required tax-document parts, A4 portrait, paged.
// IMMUTABLE once released. A changed pixel is a new version (tax/v2), never an edit: a template that imports
// /themia/tax/v1/ keeps re-rendering an issued document byte-identical only while this file stays as shipped.
//
// Import:  #import "/themia/tax/v1/tax.typ": tax-document
//          #tax-document(json("data.json"))
// Blocks:  head, items-table, summary, payment-row, foot are exported too, for a template that lays out its own page.
//
// DATA CONTRACT (the caller builds data.json):
//  * Money, quantities, dates and the amount in words are final display STRINGS. Typst parses JSON numbers as
//    float, so this module never does arithmetic on money and never calls float(); carried and brought-forward
//    sums come from the caller. Dates are Asia/Bangkok display strings: Typst has no time zone.
//  * titleTh/titleEn, markerTh/markerEn, documentNumber, issueDate, amountInWords
//  * seller / buyer: name, address, taxId, branchTh, branchEn  (the seller block prints name, tax id and branch)
//  * totals: purchase, discount, discountLabel, subtotal, rate, vat, total, withheld, netReceived
//  * payment: cash, transfer, card, mobileBanking, wallet (bools), date
//  * pages[]: number, count, full, closing, multi, broughtForward{amount}, carriedForward{amount},
//             rows[]: number, description, quantity, unitPrice, amount
// The module writes nothing to disk and reads nothing but what it is given. It never evals data.

#import "/themia/th/v1/th.typ": th-setup, rule, en, bold, some, tick

#let seller-block(data, full) = {
  let s = data.seller
  bold(text(size: 9.5pt, s.name))
  if full and some(s.address) { linebreak(); text(size: 8pt, s.address) }
  linebreak()
  text(size: 8pt)[เลขประจำตัวผู้เสียภาษี #en[(Tax ID)] #bold(s.taxId)#if full and some(s.branchTh) [ #h(2mm) #s.branchTh #en[(#s.branchEn)]]]
}

#let title-block(data, continued) = grid(
  columns: (auto, auto), column-gutter: 4mm, align: top,
  {
    bold(text(size: 12pt, data.titleTh))
    linebreak()
    text(size: 7.5pt)[#data.titleEn#if continued [ (ต่อ / continued)]]
  },
  box(stroke: rule, inset: (x: 2mm, y: 0.6mm), align(center)[
    #bold(text(size: 8pt, data.markerTh)) \ #text(size: 6.5pt, data.markerEn)
  ]),
)

#let meta-block(data, full) = align(right, text(size: 8.2pt)[
  เลขที่ #en[(No.)] #bold(data.documentNumber)#if full [ \ ] else [ #h(2mm) ]วันที่ #en[(Date)] #bold(data.issueDate)
])

#let head(data, full) = {
  grid(
    columns: (1fr, auto), column-gutter: 4mm, align: top,
    seller-block(data, full),
    {
      align(right, title-block(data, not full))
      v(1.5mm)
      meta-block(data, full)
    },
  )
  if full {
    v(2mm)
    let b = data.buyer
    block(width: 100%, stroke: rule, inset: (x: 2mm, y: 1mm), text(size: 8pt)[
      #bold[ผู้ซื้อ] #en[(Buyer)] #h(1mm) #bold(text(size: 8.5pt, b.name))
      #if some(b.address) [ \ #b.address ]
      #if some(b.taxId) [ \ เลขประจำตัวผู้เสียภาษี #en[(Tax ID)] #b.taxId #if some(b.branchTh) [#h(2mm) #b.branchTh #en[(#b.branchEn)]] ]
    ])
  } else {
    v(1.5mm)
    line(length: 100%, stroke: rule)
  }
}

#let cell-h = 5.6mm

#let money-cell(v) = align(right + horizon, if some(v) { v } else { [] })

#let items-table(pg) = {
  let carry(label-th, label-en, amount) = (
    table.cell(colspan: 4, align: right + horizon, block(height: cell-h, align(horizon, bold[#label-th #en[(#label-en)]]))),
    table.cell(align: right + horizon, bold(amount)),
  )
  let rows = ()
  if pg.broughtForward != none { rows += carry([ยอดยกมา], [Brought forward], pg.broughtForward.amount) }
  for r in pg.rows {
    rows += (
      table.cell(align: center + horizon, block(height: cell-h, align(horizon + center, r.number))),
      table.cell(align: left + horizon, inset: (x: 1.5mm, y: 0.8mm), r.description),
      money-cell(r.quantity),
      money-cell(r.unitPrice),
      money-cell(r.amount),
    )
  }
  if pg.carriedForward != none { rows += carry([ยอดยกไป], [Carried forward], pg.carriedForward.amount) }

  let th(th-text, en-text, a: center) = table.cell(
    fill: rgb("#e6e6e6"), align: a + horizon,
    block(height: 8mm, align(horizon + a, bold[#th-text \ #en[#en-text]])),
  )
  v(2mm)
  table(
    columns: (9%, 47%, 10%, 16%, 18%),
    stroke: rule, inset: (x: 1.5mm, y: 0pt), align: horizon,
    table.header(
      th([ลำดับ], [No.]), th([รายการ], [Description], a: left),
      th([จำนวน], [Qty], a: right), th([ราคาต่อหน่วย], [Unit price], a: right), th([จำนวนเงิน], [Amount], a: right),
    ),
    ..rows,
  )
}

#let total-line(label-th, label-en, value, strong: false) = {
  let size = if strong { 9pt } else { 8pt }
  let w = if strong { 700 } else { 400 }
  grid(
    columns: (1fr, auto), inset: (x: 2mm, y: 0.9mm),
    text(size: size, weight: w)[#label-th #en[#label-en]],
    align(right, text(size: size, weight: w, value)),
  )
}

#let summary(data) = {
  let t = data.totals
  let lines = ()
  if some(t.discount) {
    lines.push(total-line([รวมเป็นเงิน], [Purchase], t.purchase))
    lines.push(total-line([หัก #t.discountLabel], [Less], t.discount))
    lines.push(total-line([มูลค่าหลังหักส่วนลด], [Remaining], t.subtotal))
  } else {
    lines.push(total-line([รวมเป็นเงิน], [Subtotal], t.subtotal))
  }
  lines.push(total-line([ภาษีมูลค่าเพิ่ม #t.rate], [VAT #t.rate], t.vat))
  lines.push(total-line([จำนวนเงินรวมทั้งสิ้น], [Total], t.total, strong: true))
  if some(t.withheld) {
    lines.push(total-line([หักภาษี ณ ที่จ่าย], [Withholding tax], t.withheld))
    lines.push(total-line([ยอดรับสุทธิ], [Net received], t.netReceived))
  }
  grid(
    columns: (1fr, 76mm), stroke: (x: rule, bottom: rule, top: none),
    block(inset: (x: 2mm, y: 1.5mm), width: 100%, text(size: 8pt)[
      จำนวนเงินตัวอักษร #en[(Amount in words)] \ #bold(text(size: 8.5pt, data.amountInWords))
    ]),
    grid(columns: 1fr, stroke: (x: none, y: rule), ..lines),
  )
}

#let payment-row(data) = {
  let p = data.payment
  v(2mm)
  grid(
    columns: (1fr, 44mm), column-gutter: 3mm, align: bottom,
    text(size: 7.4pt)[
      #bold[ได้รับเงินแล้วโดย] #en[(Received by)] #h(2mm)
      #tick(p.cash) เงินสด #en[(Cash)] #h(2mm)
      #tick(p.transfer) โอนเงิน #en[(Transfer)] #h(2mm)
      #tick(p.card) บัตร #en[(Card)] #h(2mm)
      #tick(p.mobileBanking) แอปธนาคาร #en[(Mobile banking)] #h(2mm)
      #tick(p.wallet) อีวอลเล็ต #en[(Wallet)] #h(2mm)
      วันที่รับเงิน #en[(Payment date)] #box(width: 22mm, stroke: (bottom: 0.5pt + black), align(center, if some(p.date) { p.date } else { [] }))
    ],
    align(center, text(size: 7.5pt)[
      #v(9mm)
      #line(length: 100%, stroke: rule)
      #v(0.8mm)
      ผู้รับเงิน #en[(Receiver signature)] \ วันที่ #en[(Date)] ....../....../......
    ]),
  )
}

#let foot(data, pg) = {
  v(1fr)
  text(size: 6.5pt, grid(
    columns: (1fr, auto),
    if pg.multi [เลขที่ #data.documentNumber] else [],
    [หน้า #pg.number/#pg.count #en[(Page #pg.number/#pg.count)]],
  ))
}

/// The whole document: one entry of data.pages per page, already split by the caller.
#let tax-document(data) = {
  set page(paper: "a4", margin: (x: 9mm, y: 7mm))
  show: th-setup
  for pg in data.pages {
    head(data, pg.full)
    items-table(pg)
    if pg.closing {
      summary(data)
      payment-row(data)
    } else {
      align(right, text(size: 7.5pt)[ต่อหน้าถัดไป #en[(Continued on next page)]])
    }
    foot(data, pg)
    if pg.number != pg.count { pagebreak() }
  }
}

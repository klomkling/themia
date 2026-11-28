// Spike port of Themia.ETax tax-document.v6.hbs: A4 portrait, paged, receipt / tax invoice only
// (no credit or debit note branch, no logo). Data comes from data.json, built from the same
// TaxDocumentPagedModel the Handlebars template reads. No package imports, no eval, no path built from data.
#let data = json("data.json")

#set page(paper: "a4", margin: (x: 9mm, y: 7mm))
#set text(font: "Sarabun", fallback: false, size: 9pt, lang: "th", fill: black)
#set par(leading: 0.62em, spacing: 0pt, justify: false)

#let rule = 0.5pt + black
#let en(body) = text(size: 6.8pt, weight: 400, body)
#let bold(body) = text(weight: 700, body)
#let some(v) = v != none and v != ""

#let tick(on) = box(
  width: 3mm, height: 3mm, stroke: rule, baseline: 0.6mm,
  align(center + horizon, if on { box(width: 1.6mm, height: 1.6mm, fill: black) } else { [] }),
)

#let seller-block(full) = {
  let s = data.seller
  bold(text(size: 9.5pt, s.name))
  if full and some(s.address) { linebreak(); text(size: 8pt, s.address) }
  linebreak()
  text(size: 8pt)[เลขประจำตัวผู้เสียภาษี #en[(Tax ID)] #bold(s.taxId)#if full and some(s.branchTh) [ #h(2mm) #s.branchTh #en[(#s.branchEn)]]]
}

#let title-block(continued) = grid(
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

#let meta-block(full) = align(right, text(size: 8.2pt)[
  เลขที่ #en[(No.)] #bold(data.documentNumber)#if full [ \ ] else [ #h(2mm) ]วันที่ #en[(Date)] #bold(data.issueDate)
])

#let head(full) = {
  grid(
    columns: (1fr, auto), column-gutter: 4mm, align: top,
    seller-block(full),
    {
      align(right, title-block(not full))
      v(1.5mm)
      meta-block(full)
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

// Chromium wraps with overflow-wrap: anywhere; typst has no such switch, so a run of 30+ non-Thai chars gets a zero-width space. Thai runs are left to typst's own word segmentation (a 90x U+0E01 run does not wrap).
#let wrap-long(s) = s.replace(regex("[^\\s\\u{0E00}-\\u{0E7F}]{30}"), m => m.text + "\u{200B}")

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
      table.cell(align: left + horizon, inset: (x: 1.5mm, y: 0.8mm), wrap-long(r.description)),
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

#let summary() = {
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

#let payment-row() = {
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

#let foot(pg) = {
  v(1fr)
  text(size: 6.5pt, grid(
    columns: (1fr, auto),
    if pg.multi [เลขที่ #data.documentNumber] else [],
    [หน้า #pg.number/#pg.count #en[(Page #pg.number/#pg.count)]],
  ))
}

#for pg in data.pages {
  head(pg.full)
  items-table(pg)
  if pg.closing {
    summary()
    payment-row()
  } else {
    align(right, text(size: 7.5pt)[ต่อหน้าถัดไป #en[(Continued on next page)]])
  }
  foot(pg)
  if pg.number != pg.count { pagebreak() }
}

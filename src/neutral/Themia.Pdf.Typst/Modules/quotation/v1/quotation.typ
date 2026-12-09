// themia quotation/v1: a priced document (quotation, order confirmation) on A4 portrait: title, meta line, party boxes,
// a line-item table, summary rows under it, free-text blocks and footnotes.
// IMMUTABLE once released. A changed pixel is a new version (quotation/v2), never an edit.
//
// Import:  #import "/themia/quotation/v1/quotation.typ": quotation-document
//          #quotation-document(json("data.json"))
//
// DATA CONTRACT. Every value is a final display STRING; this module never does arithmetic, rounding or formatting, and
// has no language of its own (every label comes from the caller). Text is inserted as text, never parsed as Typst
// markup, so free text (names, addresses, scope) cannot inject markup.
//  * title: string, printed large (e.g. "Quotation / QT-2026-0001").
//  * banner: null or string (a red boxed notice, e.g. "DRAFT" or "VOID: superseded"), printed under the title.
//  * meta: [{label, value}] printed on one line as "label: value · label: value". May be empty.
//  * parties: [{heading, lines: [string]}] printed as boxes side by side, equal width. May be empty.
//  * columns: [{label, align, width}]: align is "left" (default), "right" or "center"; width is null or a number
//    (relative, default 1). At least one column.
//  * rows: [[string, ...]], each row EXACTLY one string per column (the render fails otherwise: a short row would
//    silently shift an amount under the wrong heading). No rows prints the header only.
//  * summary: [{label, value, emphasis}] rows printed once after the last row (never per page): the label spans every
//    column but the last, the value sits in the last column. emphasis (default false) makes the row bold and tinted; it is
//    never implied by position. A non-empty summary needs at least two columns. May be empty.
//  * blocks: [{heading, text}] under the table; newlines in text are kept.
//  * footnotes: [string] small lines at the end; long unbroken text (a URL) wraps instead of overflowing.
// The table header repeats on every page. Page numbers print in the footer as "n / N".

#import "/themia/th/v1/th.typ": th-setup, bold

#let int-navy = rgb("#1f3a5f")
#let int-tint = rgb("#eef2f7")
#let int-void = rgb("#b00020")
#let int-hair = 0.4pt + luma(170)

#let int-align(name) = if name == "right" { right + horizon } else if name == "center" { center + horizon } else { left + horizon }

#let int-lines(text-value) = text-value.split("\n").join(linebreak())

#let int-party(party) = {
  text(size: 10pt, weight: 700, fill: int-navy, party.heading)
  for line in party.lines { linebreak(); line }
}

#let int-summary-cells(summary, n) = {
  assert(summary.len() == 0 or n >= 2, message: "quotation/v1: a summary needs at least two columns")
  let cells = ()
  for item in summary {
    let on = item.at("emphasis", default: false)
    let weight = if on { 700 } else { 400 }
    let fill = if on { int-tint } else { none }
    cells.push(table.cell(colspan: n - 1, align: right + horizon, fill: fill, text(weight: weight, item.label)))
    cells.push(table.cell(align: right + horizon, fill: fill, text(weight: weight, item.value)))
  }
  cells
}

#let quotation-document(data) = {
  set page(
    paper: "a4",
    margin: (x: 15mm, top: 20mm, bottom: 18mm),
    footer: context align(right, text(size: 8pt, [#counter(page).display() / #counter(page).final().first()])),
  )
  show: th-setup
  set par(leading: 0.7em)

  text(size: 16pt, weight: 700, fill: int-navy, data.title)
  if data.banner != none {
    v(3mm)
    block(width: 100%, inset: 2.5mm, stroke: 0.8pt + int-void, text(weight: 700, fill: int-void, data.banner))
  }
  if data.meta.len() > 0 {
    v(2mm)
    text(size: 9.5pt, data.meta.map(m => [#m.label: #m.value]).join([ · ]))
  }

  if data.parties.len() > 0 {
    v(5mm)
    grid(
      columns: data.parties.map(_ => 1fr), column-gutter: 8mm, inset: 3mm, stroke: int-hair,
      ..data.parties.map(int-party),
    )
  }

  let cols = data.columns
  let n = cols.len()
  let cells = ()
  for row in data.rows {
    assert(row.len() == n, message: "quotation/v1: a row must have one string per column")
    for (i, v) in row.enumerate() { cells.push(table.cell(align: int-align(cols.at(i).align), v)) }
  }
  v(5mm)
  table(
    columns: cols.map(c => if c.width == none { 1fr } else { c.width * 1fr }),
    inset: (x: 2mm, y: 1.8mm),
    stroke: int-hair,
    fill: (_, y) => if y == 0 { int-tint } else { none },
    table.header(..cols.map(c => table.cell(align: int-align(c.align), bold(c.label)))),
    ..cells,
    ..int-summary-cells(data.summary, n),
  )

  for block-data in data.blocks {
    block(above: 5mm, below: 0pt, {
      text(size: 10pt, weight: 700, block-data.heading)
      linebreak()
      text(size: 10pt, int-lines(block-data.text))
    })
  }
  for note in data.footnotes { block(above: 3mm, below: 0pt, text(size: 8.5pt, note)) }
}

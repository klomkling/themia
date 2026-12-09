// themia report/v1: a titled report of tables, A4 portrait, paged. One section per table, with an optional total row.
// IMMUTABLE once released. A changed pixel is a new version (report/v2), never an edit.
//
// Import:  #import "/themia/report/v1/report.typ": report-document
//          #report-document(json("data.json"))
//
// DATA CONTRACT. Every value is a final display STRING; this module never does arithmetic or formatting. Text is
// inserted as text, never parsed as Typst markup, so free text (names, reasons) cannot inject markup.
//  * title: string. subtitle: null or string (printed under the title).
//  * issuer: null or string (printed under the subtitle).
//  * banner: null or string (a red boxed notice, e.g. "VOID: reason"), printed above the meta lines.
//  * meta: [{label, value}] printed as "label: value" lines. May be empty.
//  * sections: [{heading, columns, rows, total, notes}]
//      heading: null or string.
//      columns: [{label, align, width}]: align is "left" (default), "right" or "center"; width is null or a number (relative, default 1).
//      rows: [[string, ...]], each row EXACTLY one string per column (the render fails otherwise: a short row would shift an amount under the wrong heading). A table with no rows prints its header only.
//      total: null or {label, value}: label spans every column but the last, value sits in the last column. With one column
//        the label and value share that column ("label value"). A section needs at least one column.
//      notes: [string] printed under the table, one line each.
// The table header repeats on every page. Page numbers print in the footer as "n / N".

#import "/themia/th/v1/th.typ": th-setup, bold

#let int-navy = rgb("#1f3a5f")
#let int-tint = rgb("#eef2f7")
#let int-hair = 0.4pt + luma(170)
#let int-void = rgb("#b00020")

#let int-align(name) = if name == "right" { right + horizon } else if name == "center" { center + horizon } else { left + horizon }

#let int-section(sec) = {
  let cols = sec.columns
  let n = cols.len()
  if sec.heading != none { block(above: 6mm, below: 2mm, sticky: true, text(size: 11pt, weight: 700, fill: int-navy, sec.heading)) }

  let cells = ()
  for row in sec.rows {
    assert(row.len() == n, message: "report/v1: a row must have one string per column")
    for (i, v) in row.enumerate() { cells.push(table.cell(align: int-align(cols.at(i).align), v)) }
  }
  if sec.total != none {
    if n == 1 {
      cells.push(table.cell(align: right + horizon, fill: int-tint, bold[#sec.total.label #sec.total.value]))
    } else {
      cells.push(table.cell(colspan: n - 1, align: right + horizon, fill: int-tint, bold(sec.total.label)))
      cells.push(table.cell(align: right + horizon, fill: int-tint, bold(sec.total.value)))
    }
  }

  table(
    columns: cols.map(c => if c.width == none { 1fr } else { c.width * 1fr }),
    inset: (x: 2mm, y: 1.8mm),
    stroke: int-hair,
    fill: (_, y) => if y == 0 { int-tint } else { none },
    table.header(..cols.map(c => table.cell(align: int-align(c.align), bold(c.label)))),
    ..cells,
  )
  for note in sec.notes { block(above: 2mm, below: 0pt, text(size: 8.2pt, note)) }
}

#let report-document(data) = {
  set page(
    paper: "a4",
    margin: (x: 15mm, top: 20mm, bottom: 18mm),
    footer: context align(right, text(size: 8pt, [#counter(page).display() / #counter(page).final().first()])),
  )
  show: th-setup
  set par(leading: 0.7em)

  text(size: 16pt, weight: 700, fill: int-navy, data.title)
  if data.subtitle != none { linebreak(); text(size: 10pt, data.subtitle) }
  if data.issuer != none { linebreak(); text(size: 10pt, data.issuer) }
  if data.banner != none {
    v(3mm)
    block(width: 100%, inset: 2.5mm, stroke: 0.8pt + int-void, text(weight: 700, fill: int-void, data.banner))
  }
  if data.meta.len() > 0 {
    v(3mm)
    for m in data.meta { [#m.label: #bold(m.value)]; linebreak() }
  }
  for sec in data.sections { int-section(sec) }
}

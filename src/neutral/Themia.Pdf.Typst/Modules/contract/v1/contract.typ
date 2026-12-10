// themia contract/v1: a contract on A4 portrait: title, meta lines, preamble, numbered sections with numbered items,
// signature lines and an optional annex table.
// IMMUTABLE once released. A changed pixel is a new version (contract/v2), never an edit.
//
// Import:  #import "/themia/contract/v1/contract.typ": contract-document
//          #contract-document(json("data.json"))
//
// DATA CONTRACT. Every value is a final display STRING; the module holds no legal text, labels or language of its own
// and never does arithmetic. Text is inserted as text, never parsed as Typst markup. Newlines in text are kept.
// A paragraph is a list of runs [{text, fill}]: fill true prints the value underlined, as a filled-in blank; an empty
// filled-in value prints an empty line to write on.
//  * title: string, centred.
//  * banner: null or string (a red boxed notice, e.g. "DRAFT").
//  * meta: [{label, value}], one right-aligned line each. May be empty.
//  * preamble: [paragraph].
//  * sections: [{heading, paragraphs: [paragraph], items: [paragraph]}]: items print as a numbered list.
//  * signatures: [{role, name}], two per row; one signature never splits across pages. May be empty.
//  * annex: null, or {heading, note, columns: [{label, align, width}], rows: [[string]], empty}: columns as in
//    report tables (align "left" default, "right" or "center"; width null or a relative number); every row has
//    exactly one string per column (the render fails otherwise); `empty` prints instead of a table with no rows.
//
// Call it once, before any other content. Content the caller appends afterwards (an audit appendix) starts on a new page
// without this footer, and "n / N" counts the contract's own pages only, so appending never changes a contract page.

#import "/themia/th/v1/th.typ": th-setup, bold

#let int-tint = rgb("#eef2f7")
#let int-void = rgb("#b00020")
#let int-hair = 0.4pt + luma(170)
#let int-blank = 35mm

#let int-lines(value) = value.split("\n").join(linebreak())

#let int-run(run) = if not run.fill {
  int-lines(run.text)
} else if run.text == "" {
  box(width: int-blank, stroke: (bottom: 0.5pt + black), height: 0.8em)
} else {
  underline(offset: 2pt, evade: false, int-lines(run.text))
}

#let int-paragraph(runs) = for run in runs { int-run(run) }

#let int-align(name) = if name == "right" { right + horizon } else if name == "center" { center + horizon } else { left + horizon }

#let int-signature(sign) = grid.cell(breakable: false, align(center, {
  v(14mm)
  line(length: 60mm, stroke: 0.5pt + black)
  v(1.5mm)
  sign.role
  linebreak()
  [( #if sign.name == "" { h(40mm) } else { sign.name } )]
}))

#let int-annex(annex) = {
  block(above: 10mm, below: 0pt, sticky: true, text(size: 12pt, weight: 700, annex.heading))
  if annex.note != "" { block(above: 3mm, below: 0pt, sticky: true, int-lines(annex.note)) }
  let cols = annex.columns
  if annex.rows.len() == 0 {
    block(above: 3mm, below: 0pt, annex.empty)
  } else {
    let cells = ()
    for row in annex.rows {
      assert(row.len() == cols.len(), message: "contract/v1: a row must have one string per column")
      for (i, value) in row.enumerate() { cells.push(table.cell(align: int-align(cols.at(i).align), value)) }
    }
    v(3mm)
    table(
      columns: cols.map(c => if c.width == none { 1fr } else { c.width * 1fr }),
      inset: (x: 2mm, y: 1.8mm),
      stroke: int-hair,
      fill: (_, y) => if y == 0 { int-tint } else { none },
      table.header(..cols.map(c => table.cell(align: int-align(c.align), bold(c.label)))),
      ..cells,
    )
  }
}

#let contract-document(data) = {
  set page(
    paper: "a4",
    margin: (x: 20mm, top: 18mm, bottom: 18mm),
    footer: context align(right, text(size: 8pt,
      [#counter(page).display() / #counter(page).at(<themia-contract-end>).first()])),
  )
  show: th-setup
  set text(size: 10.5pt)
  set par(leading: 0.8em, spacing: 0.8em)
  // A long identifier or address with no spaces has no break opportunity and would run off the page. ASCII only: Thai
  // is written without spaces and already wraps by word.
  // Each character becomes its own box: a line may break between boxes, and no character is added to the text layer.
  show regex("[!-~]{40,}"): found => found.text.clusters().map(box).join()

  align(center, text(size: 14pt, weight: 700, data.title))
  if data.banner != none {
    block(width: 100%, inset: 2.5mm, stroke: 0.8pt + int-void, text(weight: 700, fill: int-void, data.banner))
  }
  for item in data.meta { align(right)[#item.label: #item.value] }

  for runs in data.preamble { block(above: 4mm, below: 0pt, int-paragraph(runs)) }

  for section in data.sections {
    block(above: 6mm, below: 0pt, sticky: true, text(size: 11.5pt, weight: 700, section.heading))
    for runs in section.paragraphs { block(above: 3mm, below: 0pt, int-paragraph(runs)) }
    if section.items.len() > 0 {
      block(above: 3mm, below: 0pt, enum(indent: 3mm, spacing: 2.5mm, ..section.items.map(int-paragraph)))
    }
  }

  if data.signatures.len() > 0 {
    v(6mm)
    grid(columns: (1fr, 1fr), column-gutter: 10mm, row-gutter: 4mm, ..data.signatures.map(int-signature))
  }

  if data.annex != none { int-annex(data.annex) }

  [#metadata(none) <themia-contract-end>]
}

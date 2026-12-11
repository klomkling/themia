// themia dossier/v1: an evidence dossier: titled sections of field pairs, tables, notes and captioned photos,
// A4 portrait, paged.
// IMMUTABLE once released. A changed pixel is a new version (dossier/v2), never an edit.
//
// Import:  #import "/themia/dossier/v1/dossier.typ": dossier-document
//          #dossier-document(json("data.json"))
//
// DATA CONTRACT. Every value is a final display STRING; the module never does arithmetic or formatting and holds no
// text or language of its own. Text is inserted as text, never parsed as Typst markup. Newlines in text are kept.
//  * title: string. subtitle: null or string. banner: null or string (a red boxed notice under the subtitle).
//  * sections: [{heading, content}], printed in order. heading: null or string. content is a list of blocks, printed
//    in order, each one of:
//      {type: "fields", items: [{label, value}]}: two label/value pairs per row; a last odd value takes the rest of its row.
//      {type: "table", columns: [{label, align, width}], rows: [[string, ...]]}: align is "left" (default), "right" or
//        "center"; width is null or a number (relative, default 1). Each row has EXACTLY one string per column (the
//        render fails otherwise). The header repeats on every page. A table with no rows prints its header only.
//      {type: "text", text}: a paragraph.
//      {type: "photos", photos: [{image, placeholder, lines: [string]}]}: two per row, a photo never splits across
//        pages. image is null or the plain file name of a PNG/JPEG next to main.typ, printed at most 90 mm high with
//        its aspect kept; placeholder (string) prints in its place when image is null. lines are the caption.
//    Any other type fails the render.
//  * footer: [string] printed after the last section under a rule. May be empty.
// Page numbers print in the footer as "n / N".

#import "/themia/th/v1/th.typ": th-setup, bold

#let int-navy = rgb("#1f3a5f")
#let int-tint = rgb("#eef2f7")
#let int-hair = 0.4pt + luma(170)
#let int-void = rgb("#b00020")
#let int-photo-max-h = 90mm

#let int-align(name) = if name == "right" { right + horizon } else if name == "center" { center + horizon } else { left + horizon }

#let int-lines(value) = value.split("\n").join(linebreak())

#let int-fields(part) = {
  let cells = ()
  for pair in part.items.chunks(2) {
    for item in pair {
      cells.push(table.cell(fill: int-tint, bold(int-lines(item.label))))
      cells.push(table.cell(colspan: if pair.len() == 1 { 3 } else { 1 }, int-lines(item.value)))
    }
  }
  table(columns: (1fr, 1.6fr, 1fr, 1.6fr), inset: (x: 2mm, y: 1.6mm), stroke: int-hair, ..cells)
}

#let int-table(part) = {
  let cols = part.columns
  let cells = ()
  for row in part.rows {
    assert(row.len() == cols.len(), message: "dossier/v1: a row must have one string per column")
    for (i, v) in row.enumerate() { cells.push(table.cell(align: int-align(cols.at(i).align), int-lines(v))) }
  }
  table(
    columns: cols.map(c => if c.width == none { 1fr } else { c.width * 1fr }),
    inset: (x: 1.6mm, y: 1.6mm),
    stroke: int-hair,
    fill: (_, y) => if y == 0 { int-tint } else { none },
    table.header(..cols.map(c => table.cell(align: int-align(c.align), bold(c.label)))),
    ..cells,
  )
}

#let int-image(file) = layout(size => {
  let path = "/" + file
  let natural = measure(image(path))
  if natural.width / natural.height > size.width / int-photo-max-h { image(path, width: size.width) } else { image(path, height: int-photo-max-h) }
})

#let int-photo(photo) = block(breakable: false, width: 100%, {
  if photo.image != none {
    block(below: 2mm, int-image(photo.image))
  } else {
    block(below: 2mm, width: 100%, inset: 3mm, stroke: int-hair, int-lines(photo.placeholder))
  }
  for line in photo.lines { block(above: 1.5mm, below: 0pt, text(size: 8pt, int-lines(line))) }
})

#let int-block(part) = block(above: 2mm, below: 0pt, width: 100%, {
  if part.type == "fields" {
    int-fields(part)
  } else if part.type == "table" {
    int-table(part)
  } else if part.type == "text" {
    int-lines(part.text)
  } else if part.type == "photos" {
    grid(columns: (1fr, 1fr), column-gutter: 4mm, row-gutter: 4mm, ..part.photos.map(int-photo))
  } else {
    panic("dossier/v1: unknown content type " + part.type)
  }
})

#let dossier-document(data) = {
  set page(
    paper: "a4",
    margin: (x: 15mm, top: 18mm, bottom: 18mm),
    footer: context align(right, text(size: 8pt, [#counter(page).display() / #counter(page).final().first()])),
  )
  show: th-setup
  set par(leading: 0.7em)
  // Hashes, ids and addresses are long runs with no space; without this they run out of their column.
  // Each character becomes its own box: a line may break between boxes, and no character is added to the text layer.
  show regex("[!-~]{24,}"): found => found.text.clusters().map(box).join()

  text(size: 15pt, weight: 700, fill: int-navy, data.title)
  if data.subtitle != none { linebreak(); text(size: 8.5pt, data.subtitle) }
  if data.banner != none {
    block(above: 3mm, below: 0pt, width: 100%, inset: 2.5mm, stroke: 0.8pt + int-void, text(weight: 700, fill: int-void, int-lines(data.banner)))
  }
  for section in data.sections {
    if section.heading != none {
      block(above: 6mm, below: 1mm, sticky: true, text(size: 11pt, weight: 700, fill: int-navy, section.heading))
    }
    for part in section.content { int-block(part) }
  }
  if data.footer.len() > 0 {
    block(above: 7mm, below: 0pt, width: 100%, inset: (top: 2mm), stroke: (top: int-hair), {
      for line in data.footer { block(above: 1.5mm, below: 0pt, text(size: 8pt, int-lines(line))) }
    })
  }
}

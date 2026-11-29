// themia th/v1: Thai text setup and the small helpers the tax modules share.
// IMMUTABLE once released. A changed pixel is a new version (th/v2), never an edit: an issued document
// re-renders byte-identical only while the module version its template imports stays exactly as shipped.
// Import:  #import "/themia/th/v1/th.typ": th-setup
// Use:     #show: th-setup

#let rule = 0.5pt + black
#let en(body) = text(size: 6.8pt, weight: 400, body)
#let bold(body) = text(weight: 700, body)
#let some(v) = v != none and v != ""

#let tick(on) = box(
  width: 3mm, height: 3mm, stroke: rule, baseline: 0.6mm,
  align(center + horizon, if on { box(width: 1.6mm, height: 1.6mm, fill: black) } else { [] }),
)

// Sarabun is bundled by the package. fallback: false makes a missing font or glyph a warning, and the
// renderer fails the render on any warning (a PDF without Thai glyphs must never become stored evidence).
#let th-setup(body) = {
  set text(font: "Sarabun", fallback: false, size: 9pt, lang: "th", fill: black)
  set par(leading: 0.62em, spacing: 0pt, justify: false)
  body
}

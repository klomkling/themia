// themia audit-appendix/v1: the signature evidence pages appended after a signed document: one block per signer with
// an optional signature image, evidence lines and the digests of the documents signed.
// IMMUTABLE once released. A changed pixel is a new version (audit-appendix/v2), never an edit.
//
// Import:  #import "/themia/audit-appendix/v1/audit-appendix.typ": audit-appendix
//          #audit-appendix(json("data.json").appendix)
//
// It starts on a new page and keeps its own A4 page setup, so it can follow any document or stand alone.
//
// DATA CONTRACT. Every value is a final display STRING; the module holds no legal text or language of its own.
// Text is inserted as text, never parsed as Typst markup. Newlines in text are kept.
//  * heading: string.
//  * signers: [{title, image, lines: [string], documents: [{label, digest}]}]. image is null or the plain file name of
//    a PNG/JPEG next to main.typ, printed at most 25 mm high and 70 mm wide with its aspect kept. May be empty.
//  * footnote: string, "" for none.

#import "/themia/th/v1/th.typ": th-setup, bold

#let int-hair = 0.4pt + luma(170)
#let int-image-max-w = 70mm
#let int-image-max-h = 25mm

#let int-lines(value) = value.split("\n").join(linebreak())

#let int-image(file) = context {
  let path = "/" + file
  let size = measure(image(path))
  if size.width / size.height > int-image-max-w / int-image-max-h { image(path, width: int-image-max-w) } else { image(path, height: int-image-max-h) }
}

#let int-signer(signer) = block(above: 6mm, below: 0pt, width: 100%, inset: 3mm, stroke: int-hair, {
  block(below: 3mm, sticky: true, bold(signer.title))
  if signer.image != none { block(below: 3mm, int-image(signer.image)) }
  for line in signer.lines { block(above: 2mm, below: 0pt, int-lines(line)) }
  for document in signer.documents {
    block(above: 3mm, below: 0pt, breakable: false, {
      document.label
      linebreak()
      text(size: 8pt, document.digest)
    })
  }
})

#let audit-appendix(data) = {
  set page(paper: "a4", margin: (x: 20mm, top: 18mm, bottom: 18mm), footer: none)
  show: th-setup
  set text(size: 9.5pt)
  set par(leading: 0.7em)
  // Digests and user agents are long runs with no space; without this they run off the page.
  // Each character becomes its own box: a line may break between boxes, and no character is added to the text layer.
  show regex("[!-~]{40,}"): found => found.text.clusters().map(box).join()

  text(size: 13pt, weight: 700, data.heading)
  for signer in data.signers { int-signer(signer) }
  if data.footnote != "" { block(above: 6mm, below: 0pt, text(size: 8.5pt, int-lines(data.footnote))) }
}

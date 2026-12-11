# Typst PDF (`Themia.Pdf.Typst`)

Renders a Typst document to PDF by running the pinned `typst` CLI out of process. It is a separate interface
(`ITypstPdfRenderer`); `IPdfRenderer` and the Chromium path are untouched.

```csharp
services.AddThemiaTypst(o => o.ExecutablePath = "/usr/local/bin/typst");

var result = await renderer.RenderAsync(new TypstDocument(
    MainSource: mainTyp, DataJson: dataJson, CreationTimestampUtc: issuedAtUtc), ct);
// result.Pdf, result.RendererVersion  ("typst 0.15.1 (9dfd3a08)|fonts 9c1ced58e04c|contract 1")
```

Options are validated on start: the binary must exist, and `--version` must equal `ExpectedVersion` exactly
(default `typst 0.15.1 (9dfd3a08)`), checked on the first render.

## Determinism

An issued document must re-render byte-identical. The same typst build, the bundled Sarabun fonts, the same module
version, the same data and the same `CreationTimestampUtc` give the same bytes. On a re-render pass the **original
issue instant**, not "now". `RendererVersion` records the typst build, a hash of the fonts and the renderer contract;
store it with the document hash. Modules are not part of it: a template pins a module version by its import path.

Do not run `TaxDocumentPdfNormaliser` on Typst output.

## Shared modules

Embedded in the package and written into every render at `/themia/<name>/v<N>/`:

| Import | Provides |
| --- | --- |
| `/themia/th/v1/th.typ` | `th-setup` (Sarabun, Thai text), `rule`, `en`, `bold`, `some`, `tick` |
| `/themia/tax/v1/tax.typ` | `tax-document(data)`, plus `head`, `items-table`, `summary`, `payment-row`, `foot` |
| `/themia/tax/v2/tax.typ` | `tax-document(data)` in the Stitch layout, plus `head`, `items-table`, `totals-stack`, `payment-row`, `signature-boxes`, `foot`, `chip`, `card`, `money-cell` |

```typst
#import "/themia/tax/v1/tax.typ": tax-document
#tax-document(json("data.json"))
```

The data contract is in the header of each module. Money, quantities, dates and the amount in words arrive as final
display strings (dates as Asia/Bangkok text): Typst reads JSON numbers as float, so the modules never calculate.
Paging (rows per page, carried and brought-forward sums) is done by the caller. Baht-in-words stays in C#
(`ThaiBahtText` in `Themia.ETax`).

### Building the data from a snapshot

`Themia.ETax` owns the mapping, so apps do not hand-build `data.json`:

```csharp
var data = TaxDocumentTypstData.ForTaxV1(snapshot);            // TaxDocumentMarker.Original by default
var result = await renderer.RenderAsync(new TypstDocument(main, data.DataJson, data.CreationTimestampUtc), ct);
```

`ForTaxV1` is frozen to `tax/v1` (A4 portrait, full receipt / tax invoice) and is deterministic: the creation
timestamp is the issue date at 00:00 UTC, the same instant the Handlebars path writes. A receipt with no `Payment`
prints the payment row with empty boxes. It throws `NotSupportedException` for input `tax/v1` cannot print, rather
than render a document that differs from the issued one: credit and debit notes, the abbreviated form, a snapshot
with a logo or a replacement reference, and `TaxDocumentMarker.CancelledCopy` (no cancelled mark in `v1`).
Those need a later module version.

### tax/v2

`tax/v2` is the owner's Stitch layout (Sarabun only, navy/tint palette, marker pill, buyer and number cards, tinted
table head, amount-in-words card, totals stack with a filled grand-total or net-received bar, receiver and authorised
signature boxes). It reads the **same data JSON as `tax/v1`** plus an optional `logo`; it prints no remarks,
PO number, sales rep or due date. Every optional block is guarded, so absent data leaves no empty box.

- Feed it with `TaxDocumentTypstData.ForTaxV2(snapshot, marker)`. Unlike `ForTaxV1` it accepts a **replacement
  reference** (printed in the number card as "ใบแทนของเลขที่ (Replaces) ...") and `TaxDocumentMarker.CancelledCopy`
  (a diagonal "ยกเลิก CANCELLED" watermark, text not colour). It still throws `NotSupportedException` for credit and
  debit notes, the abbreviated form, and any undefined kind, form or marker.
- **Logo (optional).** `ForTaxV2(snapshot, marker, logo)` sets `logo` to `logo.png` or `logo.jpg` and returns the bytes
  in `TaxDocumentTypstData.Files`; pass `Files` to `TypstDocument` so typst finds the file next to `main.typ`. The snapshot
  must record `LogoSha256` and the supplied `TaxDocumentLogo` must match it (`TaxDocumentLogoException` otherwise; a logo
  for a snapshot without a hash is an `ArgumentException`). The image sits left of the seller block on every page, at most
  16 mm high (13 mm on the compact head of later pages) and 40 mm wide, aspect ratio kept. Without a logo the layout is
  unchanged. PNG and JPEG only (<= 256 KB); typst also decodes CMYK, 16-bit and progressive files (covered by tests).
- Vertical rhythm is 1.5x `th/v1`'s everywhere: text leading (0.93em, set inside `tax-document`), the gaps between
  the seller, buyer and document blocks, the item table head and rows, the totals stack, the payment and received-by
  rows and the signature lines. A template that imports only `head` / `items-table` keeps the `th/v1` rhythm.
- Paging is the caller's, as in `v1`: the 40-line sample renders as 3 pages with the table head repeated and carried
  sums. `tax/v2` has its own page budget (`TaxDocumentPageSize.A4PortraitSpaced`): 9 rows alone, 9 then 11 with the
  closing blocks, 20 on a middle page, measured on a worst-case receipt. The `tax/v1` budget is unchanged.
- Figures: Sarabun has a fixed digit advance, so right-aligned columns line up without `number-width: "tabular"`.
  Measured with Typst `measure()`: "1111.11", "0000.00" and "8888.88" are all 35.52pt regular (36.81pt bold), in both
  proportional and tabular mode.
- `v1` stays shipped and byte-frozen; an app moves by changing the import path and calling `ForTaxV2`.
- Helpers prefixed `int-` inside the module are internal, not API.

### taxnote/v2

`taxnote/v2` prints a **credit note or debit note** in the `tax/v2` look (it imports `head`, `foot`, `card` and
`money-cell` from `/themia/tax/v2/tax.typ`). Feed it with `TaxDocumentTypstData.ForTaxNoteV2(snapshot, marker)`: the
`tax/v1` JSON plus a `noteValues` node. `ForTaxV1` and `ForTaxV2` do not emit `noteValues`, so their bytes are unchanged.

- Layout: an "original tax invoice" card (number and date) under the document cards; a table of No., Description,
  Original, Correct and Difference (all **ex VAT**, repeated head, brought/carried-forward rows); the amount in words
  labelled as the credited or debited amount; a summary of the VAT-**inclusive** original and correct values, the
  difference ex VAT, VAT and a filled "Credit total" or "Debit total" bar; the reason block; an authorised signature
  box only (a note acknowledges no receipt of money). A debit note has no reason checkboxes, only the reason text.
- Full cancellation: the note repeats the whole document, so `ForTaxNoteV2` **derives** the values in C#, never in
  Typst: original value = the credit total incl. VAT, correct value = 0.00, difference = the credit total, and
  "เงินที่คืนจริง (Cash refunded)" = `RefundedNetSatang` (below the credit total when the buyer withheld tax). An
  adjustment prints the issuer's `OriginalValueSatang` / `CorrectedValueSatang`, or omits the line when absent.
- It accepts credit and debit notes (full form), a replacement reference, an optional logo (`ForTaxNoteV2(snapshot, marker,
  logo)`, same rules and `Files` as `ForTaxV2`) and the three markers. It throws `NotSupportedException` for a tax invoice /
  receipt (use `ForTaxV2`), the abbreviated form, a note with no note reference, and any undefined kind, form, marker or
  note mode. Vertical rhythm is 1.5x `th/v1`, as in `tax/v2`.
- Page budget (`TaxDocumentPageSize.A4PortraitSpaced`): 8 rows alone, then 8 + 10, 20 on a middle page, measured on a
  worst-case note (original reference, replacement line, two-line addresses, a long reason, every eighth description
  wrapped). The tests render 8, 18 and 38 such rows and require the physical page count to equal `pages[0].count`.
- Reason length: the reason text wraps. The 8-row test uses a reason of about 190 Thai characters (two lines) and still
  fits one page. Longer text is untested: a reason that wraps past that can push the signature box to a second physical
  page, so keep the app's reason short.
- The label wording follows the Handlebars v6 note and is **pending counsel review**.

### Buyer lines and fonts

`TaxDocumentTypstData.BuyerLines(snapshot)` gives the lines the buyer card prints, for previews. Glyph coverage: `TaxDocumentFontCoverage` derives from the embedded Sarabun cmap and Issue validation runs before any template version is chosen, so a buyer name that issues also prints under the Typst modules.

### Printing stored documents (`Themia.ETax.Typst`)

```csharp
services.AddThemiaTypst(o => o.ExecutablePath = "/usr/local/bin/typst");
services.AddThemiaETaxDocuments(/* store, numbers, mailer ... */);
services.AddThemiaETaxTypst();
services.ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "tax/v2");
```

`TypstTaxDocumentRenderer` prints a stored `tax/v2` receipt or `taxnote/v2` note. `AddThemiaETaxTypst` does not call `AddThemiaTypst`
or `AddThemiaETaxRendering` (their options are TryAdd, so a later configure would be dropped silently), so all three calls are needed.
A missing registration surfaces at the first resolution of `TaxDocumentService`, not at host start.

- `taxnote/v2` is exactly 10 characters, the stored column width: there is no room for `taxnote/v10`.
- The abbreviated form is refused at issue time under `tax/v2`; an app must not issue it under this configuration.
- `RendererVersion` (`typst <ver>|fonts <12 hex>|contract 1`) fits a `varchar(200)` column.
- Module bytes and the renderer's main source are **not** in `RendererVersion`. The golden tests in `TypstTaxDocumentRendererTests`
  pin the whole `TypstDocument` per fixture and are the drift guard: a change that moves a pin changes the bytes of a re-rendered
  issued document, so it needs a new module version, not a pin edit.
- A `NotSupportedException` from the builder reaches the sender as a retried `render_error` (up to `MaxAttempts`), as it does for
  Chromium. `TypstCatalogBuilderMatrixTests` is what keeps the catalog from accepting a document the builder cannot print.

### wht/v1 (withholding certificate)

`wht/v1` prints the 50 ทวิ certificate on one A4 page. `Themia.ETax.Withholding` builds its data from the same
`WithholdingRenderModel` the Chromium templates use (labels, baht/satang split, words), without the font CSS; a signature goes in
as the file `signature.png` or `signature.jpg` next to `main.typ`. The PDF creation date is the issue date at 00:00 UTC.

- New certificates are issued under `wht/v1` only when the app says so:
  `services.ConfigureThemiaETaxWithholdingTemplates(o => o.TemplateVersion = WithholdingTemplates.TypstVersion)`
  (6 characters: check the `template_version` column width). The default stays `CurrentVersion` ("2"), and a certificate already
  issued keeps the version it stored.
- Printing it needs `AddThemiaTypst` and `AddThemiaETaxWithholdingRendering`. With `wht/v1` configured and either missing,
  resolving `WithholdingCertificateService` throws, before any number is consumed. A hand-built service (public constructor) is not
  checked for this: check `WithholdingCertificateRenderer.Supports(version)` yourself.
- The module asserts its shape (tax id group sizes, 18 lines, amounts on every amount line); a wrong shape is a
  `TypstCompileException`, never a silently misprinted certificate.
- Layout limit: one page holds payer and payee addresses of about two wrapped lines each; much longer text would spill to a second page.

### Versioning rule

A released `vN` is **immutable**. A change, however small, is a new `vN+1`; the app moves its template to it by
changing the import path. `typst-assets.manifest` lists the SHA-256 of every module and font; CI fails a PR that
changes or removes a manifest line, and a test fails if the manifest disagrees with the embedded files.
The byte pins in `RealTypstTests` run against the real binary in CI.

Modules do not import packages (`@preview`), `eval` or `read`.

### report/v1

`report/v1` prints a **titled report of tables** on A4 portrait. There is no C# builder: the caller writes the JSON
(`#report-document(json("data.json"))`), and every value is a final display string, so the module does no arithmetic or
formatting and the caller owns money and date formats.

- Data: `title`; `subtitle`, `issuer`, `banner` (null or text; the banner is a red box, e.g. a VOID notice); `meta`
  (`[{label, value}]`); `sections` (`[{heading, columns, rows, total, notes}]`). A column is `{label, align, width}` with
  `align` `left` (default), `right` or `center` and `width` a relative number or null. A row is one string per column.
  `total` is null or `{label, value}`; the label spans every column but the last (with one column, label and value share it). A section needs at least one column. The full contract is the header
  comment of the module.
- Layout: the table header repeats on every page, a section heading stays with its table, the page number prints as
  "n / N". Text is inserted as text, so `*`, `#`, `$` and `_` in a name or reason print literally (a test pins this).
- Pinned by hash on seven cases (one section, void + supplement, 60 rows over two pages, header only, no sections, a heading at a page bottom, and no issuer/meta + centred column + one-column total).
- Fits any "label, rows, total" report. It does not do page-budget layout: a long table simply flows to the next page.

### quotation/v1

`quotation/v1` prints a **priced document** (a quotation or an order confirmation) on A4 portrait. There is no C# builder:
the caller writes the JSON (`#quotation-document(json("data.json"))`). Every value is a final display string, so the module
does no arithmetic, rounding or formatting: the caller owns money, VAT lines and date formats, and the module has no language
of its own (every label comes from the caller).

- Data: `title`; `meta` (`[{label, value}]`, printed on one line); `parties` (`[{heading, lines}]`, boxes side by side);
  `columns` (`[{label, align, width}]`, at least one) and `rows` (one string per column); `summary` (`[{label, value}]`, bold
  rows under the table: the label spans every column but the last); `blocks` (`[{heading, text}]`, newlines kept);
  `footnotes` (`[string]`). The full contract is the header comment of the module.
- Layout: the table header repeats on every page, long Thai lines and long URLs wrap, the page number prints as "n / N".
  Text is inserted as text, so markup characters in a name or scope print literally (a test pins this).
- Pinned by hash on nine cases (typical, minimal, header only, long Thai wrap, 60 rows over two pages, banner, narrow Thai column, centre-aligned column, markup). A short row and a one-column summary are failure cases: they fail the render.

### contract/v1

`contract/v1` prints a **contract** on A4 portrait. There is no C# builder: the caller writes the JSON
(`#contract-document(json("data.json"))`). Every value is a final display string and the module holds no legal text, so
the wording, the labels and their language are the caller's.

- Data: `title`, `banner` (null or string), `meta` (`[{label, value}]`), `preamble` (`[paragraph]`),
  `sections` (`[{heading, paragraphs, items}]`), `signatures` (`[{role, name}]`, two per row) and `annex` (null or
  `{heading, note, columns, rows, empty}`). A paragraph is `[{text, fill}]`; `fill: true` underlines a filled-in value.
  The full contract is the header comment of the module.
- "n / N" counts the contract's pages only. Call `contract-document` once, first; content appended after it starts on a
  new page and does not change any contract page.
- The render fails (`TypstCompileException`) when an annex row has more or fewer strings than there are columns.
- A run of 40 or more ASCII characters with no space may wrap between any two characters. No character is added to the text layer, so copy and search return the input (a copy across a line break carries that break).

### audit-appendix/v1

`audit-appendix/v1` prints the **signature evidence** pages that follow a signed document
(`#audit-appendix(json("data.json"))`). It starts on a new page with its own A4 setup, so it can follow
`contract-document`, any other content, or stand alone.

- Data: `heading`, `signers` (`[{title, image, lines, documents: [{label, digest}]}]`) and `footnote`.
- `image` is null or the plain file name of a PNG/JPEG passed in `TypstDocument.Files`; a name with no file fails the
  render. When the bytes are unavailable, pass null and say so in `lines`.
- Signer lines can hold personal data (IP address, user agent): treat the PDF accordingly.

### dossier/v1

`dossier/v1` prints an **evidence dossier** (`#dossier-document(json("data.json"))`), A4 portrait, paged. The caller
owns every label, wording and format; the module only lays out.

- Data: `title`, `subtitle`, `banner` (the last two and a section `heading` may be null), `sections` (`[{heading, content}]`) and `footer`
  (lines printed after the last section).
- `content` blocks, in order: `fields` (`items: [{label, value}]`, two pairs per row), `table`
  (`columns: [{label, align, width}]`, `rows`), `text` (`text`) and `photos` (`photos: [{image, placeholder, lines}]`,
  two per row).
- `image` is null or the plain file name of a PNG/JPEG passed in `TypstDocument.Files`; with null, `placeholder`
  prints in its place. Shrink large photos before the render.
- The render fails on a missing image file, an unknown block type, or a row whose cell count differs from the columns.
- A run of 24 or more ASCII characters with no space may wrap between any two characters; no character is added to the
  text layer.
- A dossier can hold personal data: treat the PDF accordingly.

## Runtime image

No sidecar and no font install: the package carries Sarabun. Example for `docker/api-runtime.Dockerfile`:

```dockerfile
ARG TARGETARCH
RUN case "$TARGETARCH" in \
      amd64) T=x86_64;  SHA=a6d077d0a95eed5a2eba715b2dae06be954f624ccbf85758a03f389ded33118c ;; \
      arm64) T=aarch64; SHA=5aa8d74a3d906e60ea12a66ac2f37f8eef1b14cbad7182a745e393a10c23dcee ;; \
    esac \
 && curl -fsSL -o /tmp/typst.tar.xz "https://github.com/typst/typst/releases/download/v0.15.1/typst-${T}-unknown-linux-musl.tar.xz" \
 && echo "${SHA}  /tmp/typst.tar.xz" | sha256sum -c - \
 && tar -xJf /tmp/typst.tar.xz -C /usr/local/bin --strip-components=1 typst-${T}-unknown-linux-musl/typst \
 && rm /tmp/typst.tar.xz \
 && typst --version   # typst 0.15.1 (9dfd3a08)
```

`curl` and `xz-utils` are needed at build time only. typst 0.15.1 publishes no checksum file, so the SHA-256 above is
pinned here; bumping typst changes `RendererVersion` and needs the byte pins re-checked.

## Network

The renderer starts typst with `HTTPS_PROXY`/`HTTP_PROXY` pointing at a refused local port, so no document can
download a package (`#import "@preview/..."`, including a computed import path). Blocking egress at the OS level
(separate user or network namespace) is recommended hardening where the host allows it, not a requirement.

## Known gap

An unbreakable run of Thai (about 90 characters with no space) does not wrap: Typst has no overflow-wrap, so the
text runs past the cell. Thai prose with spaces or word-break opportunities wraps normally. A caller that can receive
such a value (a free-text name) could insert U+200B at a sensible point before rendering (not tested here).

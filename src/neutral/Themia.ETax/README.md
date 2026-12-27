# Themia.ETax

Neutral core for Thai tax invoices, credit/debit notes and e-Tax (route A, e-Tax by Email). Targets `net8.0` and `net10.0`.
No database, no HTTP: it holds the parts every issuing app must agree on, with no Chromium or `Themia.Pdf` dependency. Render via `Themia.ETax.Typst` (recommended) or opt-in `Themia.ETax.Chromium` (legacy HTML templates `"1"`–`"7"`).

- **`TaxDocumentSnapshot`**: everything a document prints, frozen at issue (money in satang, rates in basis points).
  `TaxDocumentSnapshotSerializer` writes it as deterministic, ASCII-only versioned JSON and hashes the exact text
  (SHA-256). Store the text in a byte-preserving column (PostgreSQL `text`, SQL Server `nvarchar(max)`, MySQL
  `longtext`), **never `jsonb` or MySQL `JSON`**: they reorder keys and the hash would no longer match.
- **`TaxDocumentSnapshotValidator`**: checks NEW input (totals, VAT arithmetic, withholding, credit/debit note and
  replacement references). Stored snapshots are never re-validated.
- **`TaxDocumentKey`**: idempotency key `(Kind, SourceEventId, Revision)`. `SourceEventId` is the *triggering event*:
  payment id for a tax invoice/receipt, refund id for a credit note, the debit note's own event id for a debit note. Keying a credit note by the payment would make
  a second partial refund look like a duplicate.
- **`VatMath`**: `AddVat` / `Split` in satang and basis points, midpoints away from zero, identical to the decimal-baht
  algorithm it was promoted from. `tests/Themia.ETax.Tests/Vectors/vatmath-parity.json` holds parity vectors
  (midpoints included) that any decimal-baht adapter can run.
- **`ThaiBahtText.Format(satang, etMode)`**: the amount in Thai words ("หนึ่งพันสองร้อยสามสิบสี่บาทห้าสิบหกสตางค์", "…บาทถ้วน"; under one baht
  omits the baht part). Both conventions for "เอ็ด" are in use, so the adopter chooses with `ThaiBahtTextEtMode`: `Always` (default:
  หนึ่งร้อยเอ็ด, หนึ่งพันเอ็ดล้าน) or `TensOnly` (เอ็ดเฉพาะหลังหลักสิบ: สิบเอ็ด but หนึ่งร้อยหนึ่ง, หนึ่งพันหนึ่งล้าน). Pinned by the documented
  examples of the ThaiBahtText package (11, 101, 211, 1001, 1,001,000,000 in both modes); that package is not a dependency. Tax documents
  print it from template version `"2"` (below).
- **`ThaiTaxId` / `ThaiBranchCode`**: 13-digit id with optional mod-11 check digit, 5-digit branch.

The `issue_date` is always supplied by the caller (the Bangkok business date of the payment or refund), never derived from UTC.
Never log snapshot contents: they hold names and tax ids. Errors from this package carry codes and field paths only.

## Rendering

- **`TaxDocumentRenderer`** renders a hash-verified snapshot with the template version it was issued under
  (`TaxDocumentTemplates.CurrentVersion` = `"1"`; a template change ships as a NEW version, never an edit) and returns
  a `TaxDocumentRender`: normalised PDF, its SHA-256 and `RendererVersion` (`<browser version>|n<normaliser version>`).
  Register with `services.AddThemiaETaxRendering()`; it needs the Puppeteer renderer, so `IVersionedPdfRenderer` resolves to it even when an adopter registers its own `IPdfRenderer`. Rendering never validates and never logs.
- **`ITaxDocumentPdfRenderer`** is the seam `TaxDocumentSender` and `TaxDocumentService` render through; `TaxDocumentRenderer` is the default implementation. An app that prints another way registers its own implementation (before or after `AddThemiaETaxRendering`; the first registration wins). `Supports(version)` must answer for every version the app issues under: the service refuses to start otherwise, and the sender fails a document of an unsupported version as `template_unsupported` instead of retrying.
- **Dates:** stored Gregorian/ISO, printed with the Buddhist-era year (`14/10/2569`), computed as year + 543 with invariant
  formatting, never from a Thai culture or calendar (their data can differ between hosts and would break byte-stable renders).
- **Marker:** `TaxDocumentMarker.Original` only on the send path, `Copy` for every other render, `CancelledCopy` for a
  cancelled document (adds a CANCELLED/ยกเลิก watermark).
- **Reproducible bytes:** the PDF is printed untagged (a tagged PDF embeds a per-browser id counter) and its two date
  fields are pinned to the issue date. `TaxDocumentEvidence.Check` is the resend rule: the same renderer version with a
  different hash throws `TaxDocumentRenderMismatchException` (no exceptions to the rule); an unseen renderer version is
  `NewRendererVersion` (record new evidence, warn, resend).
- **Fonts:** Sarabun Regular and Bold are embedded (Thai, basic Latin, Latin Extended), so output does not depend on the
  host's fonts. The SIL Open Font License 1.1 text ships in the package (`licenses/Sarabun-OFL.txt`) and as an embedded
  resource. `TaxDocumentSnapshotValidator` rejects any text with a character the faces do not cover
  (`TaxDocumentValidationCode.UnsupportedCharacter`, field path only, never the value). CJK and other scripts are out of
  scope for template `"1"`; supporting them means a new template version with added fonts.
- **Proof:** `tests/Themia.ETax.IntegrationTests` (Category=Integration) re-renders on Chromium across time, fresh
  browsers, multiple pages, images and concurrency. An app that points `ThemiaPdfOptions.ExecutablePath` at its own
  Chromium runs a build CI does not cover; `RendererVersion` records which one rendered.

## Previewing the buyer block

`TaxDocumentBuyerBlock.Lines(buyer, templateVersion)` returns the buyer lines exactly as the PDF prints them (after the browser's white-space
rules), so a preview cannot drift from the document. Use `Lines(buyer, options)` with the `TaxDocumentTemplateOptions` the service is
registered with, so the preview follows the configured version, and `Lines(buyer, record.TemplateVersion)` for an issued document. Full form
only: an abbreviated document prints no buyer block. Hash `templateVersion + Lines` when the buyer confirms, recompute at issue and refuse on a
mismatch, so a configuration change in between forces a re-confirm.

## Issuing and sending

Apps own their tables, migrations and the persistence port; Themia owns the rules.

- **Ports the app implements:** `ITaxDocumentStore` (every transition is one conditional write), `ITaxDocumentNumberSource`
  (gapless number inside the caller's transaction), `ITaxDocumentMailer` (route A transport, returns a code, never a message),
  and optionally `ITaxDocumentFailureHandler` (alert when a document enters Failed). Prove your store with
  `Themia.ETax.Testing`: inherit `TaxDocumentStoreConformanceTests`, override `CreateHarnessAsync`, done.
- **`TaxDocumentService.IssueAsync(tx, request)`** runs in the caller's READ COMMITTED transaction: a duplicate key answers
  `AlreadyIssued` before any number is allocated (on PostgreSQL the store's `FindByKeyForIssueAsync` must take `pg_advisory_xact_lock`
  and run its SELECT as SEPARATE statements under READ COMMITTED: one statement keeps its pre-wait snapshot and misses the row the lock
  holder just committed); validation, the credit/debit-note precondition (the original was prepared, is not
  cancelled, same seller, same number) and a replacement's cancel all run before the number is taken. Only `Issued` and
  `AlreadyIssued` mean commit; every other outcome means roll back. `SourceEventId` is the triggering event and must be globally unique across sellers: the key carries no seller, so a second seller reusing a key gets `SourceConflict`, never the other seller's document id.
- **`TaxDocumentSender.RunOnceAsync()`** (call it on a schedule; it is also the sweeper) claims due documents under a lease
  (`Issued` or `OriginalPrepared`, no live lease, backoff elapsed), renders the ORIGINAL from the stored snapshot, records its
  evidence, **re-checks in a conditional write that the document is still sendable (and extends the lease)** and only then sends.
  A cancel (`CancelForReplacementAsync`) is refused while a live lease is held, so a cancelled document is never sent as ORIGINAL.
  The mailer runs under `SendTimeout` (default 60 s, must be shorter than the 2-minute lease) and must honour its cancellation token; a timeout is a transient `send_timeout` and the lease is deliberately NOT released (the next attempt is due no earlier than the lease's end), because a mailer that ignored its token may still be delivering and the lease is what keeps a cancel out; and an abandoned send that later faults or finishes is observed and logged (type and outcome only). When the run is cancelled (shutdown), no new send starts and a send in flight gets `ShutdownGrace` (default 5 s, never beyond `SendTimeout`) to answer so the result is recorded; with no answer the lease is left to lapse and no attempt is counted. **Host contract:** this works only if your job passes a token that is cancelled on shutdown AND the host waits for `RunOnceAsync` to return, with a shutdown timeout longer than the grace plus your store writes. The writes after the mailer answers ignore the cancellation, so a hung database holds shutdown until the store command timeout or the host shutdown timeout ends it. A replacement must be the next revision of the same source event and kind. Delivery is at-least-once with exactly one ORIGINAL: if the process dies after sending, the lease lapses and the same ORIGINAL is
  re-rendered, checked against the evidence history, and resent with the same Message-ID (the document id).
- **Seller scope, fail closed:** everything an app can expose by document id (`ITaxDocumentStore.GetAsync`, `RequeueAsync`, `UpdateBuyerEmailAsync`, and the service's `RenderCopyAsync` / `RequeueAsync`) takes the caller's `sellerId`; the store looks the document up by (id, seller) and another seller's id answers exactly like a missing one. The app still authorizes first; this is the second lock.
- **Failure:** permanent errors (and snapshot or template problems) fail at once; transient ones back off exponentially with jitter
  and fail at `MaxAttempts` (default 5). Failed is terminal for automation; `RequeueAsync` is the only way back and logs the actor
  id. One ERROR log per entry into Failed, then `ITaxDocumentFailureHandler`.
- **Logging:** ids, kinds, states, attempt counts and error codes only. A capturing-logger test proves no snapshot value, address or
  transport message reaches a log or an exception.
- **Register:** `services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "...")` after registering your store, number source
  and mailer. `TaxDocumentService` and `TaxDocumentSender` are **scoped** (your store and number source normally are): resolve them from a
  scope, and in a scheduled job create one scope per `RunOnceAsync`.

## Template version 2: the amount in Thai words

Template `"1"` stays frozen and renders every document issued under it byte-identically. Template `"2"` is template 1 plus a line under the totals,
`ตัวอักษร / In words: หนึ่งพันเจ็ดสิบบาทถ้วน`. The words are the document total: the grand total including VAT on a tax invoice/receipt, and the
credited (or debited) amount on a credit (debit) note. A document records the template version it was issued under, as before, and is always
rendered with it.

The adopter opts in for NEW documents; the version also fixes the "เอ็ด" convention, so it is frozen with each document: `"2"` reads a units digit of 1 as
"เอ็ด" (หนึ่งร้อยเอ็ด), `"3"` is `TensOnly` (หนึ่งร้อยหนึ่ง but ยี่สิบเอ็ด). The layout is the same.

```csharp
services.AddThemiaETaxDocuments(...);
services.ConfigureThemiaETaxTemplates(o =>
{
    o.TemplateVersion = TaxDocumentTemplates.LatestVersion;     // "3" (หนึ่ง); "2" is เอ็ด; the default stays "1", so upgrading changes nothing by itself
});
```

`ConfigureThemiaETaxTemplates` may be called before or after the other `AddThemiaETax*` methods and validates at registration.
Changing `TemplateVersion` later only affects documents issued after the change: an issued document is always rendered under the version recorded on it,
so its words never change.

## Template versions 4 and 5: receipt/tax invoice and credit note on A4 portrait or A5 landscape

Templates `"4"` and `"5"` print the combined **ใบเสร็จรับเงิน/ใบกำกับภาษี** (a receipt/tax invoice with the payment line and a receiver-signature line) and the
**ใบลดหนี้** (a credit note with the five section 82/10 reasons) in one layout, with the embedded Sarabun. `"4"` is **A4 portrait** (210 × 297 mm), the page for
documents sent as PDFs: the content flows from the top, with no blank rows, and grows downwards. `"5"` is **A5 landscape** (210 × 148 mm), a small form whose
table keeps its full height. The page size is part of the version, because a document records only its version. Both are opt-in (`o.TemplateVersion = "4"`);
`"1"` to `"3"` stay as they were and the default stays `"1"`. A debit note (ใบเพิ่มหนี้) uses the credit note layout, with its reason printed as text (the five section 82/10 reasons are for credit notes only).

**Templates `"6"` (A4 portrait) and `"7"` (A5 landscape)** are `"4"` and `"5"` with a longer payment line: Cash and Transfer plus **Card** (บัตร), **Mobile banking** (แอปธนาคาร) and **Wallet** (อีวอลเล็ต). `TaxPaymentMethod` gains `Card = 3`, `MobileBanking = 4`, `Wallet = 5` (serialised by name). Versions `"1"` to `"5"` never change, because issued receipts re-render from their snapshot, so issuing a receipt whose `Payment.Method` is Card, MobileBanking or Wallet under a version before `"6"` is refused (`ValidationFailed`, `payment.method` / `NotAllowed`) rather than printed with nothing ticked: move to `"6"` or `"7"` first. Mapping a charge to a receipt is yours; `Themia.ETax` does not depend on `Themia.Payments`, so map `Charge.PaidMethod` (QrPromptPay to Transfer, Card to Card, MobileBanking to MobileBanking, Wallet to Wallet) and fall back to your own rule when it is `null`.

- **Data:** line `Quantity` / `Unit` / `UnitPriceSatang` fill the receipt table; on a note, line `OriginalAmountExVatSatang` / `CorrectAmountExVatSatang`
  fill the original-value and correct-value columns (the difference is the line amount); `Payment` fills the payment line;
  `TaxNoteReference.ReasonKind` ticks the reason. All optional: a missing value prints an empty cell.
- **Overflow:** lines never shrink the type. A page takes new lines until it is full; the next lines continue on a further page, every page but the last ends with a
  carried-forward subtotal (ยอดยกไป) that the next page opens with (ยอดยกมา), and middle and last pages use a compact header. The counts are fixed constants:
  on A4 a receipt holds 32 lines on one page (a credit note 30) and then 38 per middle page and 34 on the last (32); on A5 6 / 12 / 9 (credit note 4 / 12 / 5).
  A Chromium test proves each count fits. A description that wraps uses more height and can add a page; it is never clipped, so keep descriptions to about one line.
- **Logo:** set `TaxDocumentTemplateOptions.Logo` (a `TaxDocumentLogo` of PNG or JPEG bytes, one logo for every seller) or register an `ITaxDocumentLogoSource` (per seller;
  keep old logos while documents issued with them may still be rendered). The logo prints top-left; without one no logo box is printed. `TaxDocumentService` records the
  logo's SHA-256 on the document, and copies and the ORIGINAL send print exactly that image; if it is gone the render throws `TaxDocumentLogoException` and the sender
  fails the document with `logo_unavailable`. A document issued without a logo never prints one.
- **Numbers:** the document number is whatever the number source prints, for example `RTX-6910-000001` (`TaxDocumentNumberOptions.YearStyle`, `Themia.ETax.Data`).

## Discount on a receipt/tax invoice (template versions 4 to 7)

A purchase paid partly or fully with credit prints on one document: purchase, less the discount, the remaining amount, VAT on the remaining amount, total. Set
`TaxDocumentSnapshot.Discount` (`Description`, `AmountExVatSatang` >= 0 and at most the sum of the lines) and keep the lines at the full purchase ex-VAT.
`Totals.ExVatSatang` is the remaining amount (sum of the lines minus the discount); `VatSatang`/`InclVatSatang` follow from it, so a discount equal to the lines gives a
total of zero. Themia does not derive the amounts. To keep the printed total equal to the cash paid, split the cash and take the discount as the difference:

```csharp
var net = VatMath.Split(cashPaidSatang, rateBasisPoints);                                      // remaining ex-VAT, VAT, total = cash paid
var discount = VatMath.Split(orderTotalSatang, rateBasisPoints).ExVatSatang - net.ExVatSatang; // lines = Split(orderTotal).ExVatSatang
```

Splitting the credit on its own can land a satang off the cash paid, and the validator accepts that. Full-form receipts only; notes, the abbreviated form and the
frozen template versions 1 to 3 refuse a discount (`NotAllowed`, field `discount`). A build older than the one that added the field cannot read a stored snapshot
that carries it: upgrade every consumer before the first discounted document is issued.

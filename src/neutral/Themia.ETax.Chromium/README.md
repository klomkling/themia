# Themia.ETax.Chromium

Opt-in legacy HTML/Handlebars/Chromium rendering for:

- `Themia.ETax` templates `"1"` to `"7"` (`TaxDocumentRenderer`, `services.AddThemiaETaxRendering()`)
- `Themia.ETax.Withholding` templates `"1"` and `"2"` (`ChromiumWithholdingPdfRenderer`, `services.AddThemiaETaxWithholdingChromiumRendering()`)

Apps that render exclusively with Typst (`tax/v2`, `taxnote/v2`, `taxabb/v1`, `wht/v1`) should **not** reference this package — doing so pulls `Themia.Pdf`, `PuppeteerSharp`, and `Handlebars.Net` into the dependency graph.

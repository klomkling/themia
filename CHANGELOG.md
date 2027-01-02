# Changelog

All notable changes to the **Themia** packages are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
All Themia packages share a **single version** (single-version monorepo); each
released version tags the whole set.

**Versioning policy (pre-1.0).** Following [SemVer](https://semver.org/spec/v2.0.0.html)'s allowance
that anything may change before 1.0, Themia uses a milestone-based scheme while in `0.x`:

- **MINOR** (`0.x.0`) — a new module/package or a phase boundary (e.g. `0.5.0` = Identity module).
- **PATCH** (`0.x.y`) — backwards-compatible additive features **and** fixes within a milestone.
- **MAJOR** — reserved; breaking changes pre-1.0 are flagged **(breaking)** here and in
  [MIGRATION.md](MIGRATION.md).

At `1.0` this switches to strict SemVer (every backwards-compatible feature → MINOR).

Categories: **Added**, **Changed**, **Deprecated**, **Removed**, **Fixed**, **Security**.
Breaking changes are prefixed **(breaking)** and cross-referenced in [MIGRATION.md](MIGRATION.md).

- **Scope:** this file lists *notable* changes only. The exhaustive per-PR list lives in the
  auto-generated [GitHub Releases](https://github.com/klomkling/themia/releases).
- **Archiving (à la Serenity):** to keep this file readable, entries from **past years** are
  moved out to `docs/changelog/changelog-YYYY.md` and replaced here by a one-line link under
  [Older releases](#older-releases). The current (and most recent) year stays inline.

## [Unreleased]

## [0.84.2] - 2027-01-02

### Fixed
- `Themia.Exceptional` & `Themia.Modules.Identity.AspNetCore`: ignore client-aborted `OperationCanceledException` / `TaskCanceledException` (`HttpContext.RequestAborted.IsCancellationRequested`) in `ExceptionalSerilogSink.Emit` and fail closed with `context.NoResult()` in `RefuseStaleSecurityStampAsync` instead of letting `JwtBearerHandler` log `Error` alerts (#640).

## [0.84.1] - 2026-12-30

### Fixed
- `Themia.Scheduling`: `AddThemiaScheduling` now sets `GenerateInstanceId = true` when `options.InstanceId` is `"AUTO"` (case-insensitive) instead of binding literal `"AUTO"` on Quartz 4.10.1, preventing clustered nodes from colliding on `quartz.qrtz_scheduler_state` (coord `#0281`, #638).

## [0.84.0] - 2026-12-29

### Added
- `Themia.Modules.Identity`: added `IExternalUserNamePolicy` and `IUserService.RenameAsync` (coord `#0268`, #633).
- `Themia.Scheduling`: added idempotent PostgreSQL migration `Quartz4SchemaUpgradeMigration` (`202612290001`) upgrading `quartz.qrtz_*` from Quartz 3.18.1 to 4.10.1 (#636).

### Changed
- **(breaking)** Upgraded **Quartz** to `4.10.1` across `Themia.Quartz`, `Themia.Scheduling`, `Themia.Modules.Scheduling`, and `Themia.Modules.Export` (#636): `IJob.Execute` and `ExecutionHistoryPlugin` lifecycle methods now return `ValueTask` with `CancellationToken`.
- Upgraded `Microsoft.Extensions.*` to `11.0.1`, `Serilog` to `11.0.1` (`Serilog.Sinks.File` `8.0.0`), and `Microsoft.CodeAnalysis.PublicApiAnalyzers` to `5.6.0` (#636).
- Combined safe `net10.0` dependency updates: `aspnetcore` `10.0.16`, `IdentityModel` `8.26.0`, `efcore` `10.0.16`, `Npgsql` `10.0.4`, `AWSSDK.S3` `4.1.100.2` / `AWSSDK.Core` `4.1.100.4`, `Testcontainers` `4.17.0`, `xunit.runner.visualstudio` `4.0.2`, `Serilog` `4.4.2`, `Serilog.Sinks.Console` `6.1.2` (#634).

### Fixed
- `Themia.Quartz`: avoided inline `style` attribute writes under CSP `style-src 'self'` (coord `#0274`, #632).
- `Themia.Pdf.Typst.Tests`: wrote `FakeTypst` script atomically via temp file + fsync + rename to eliminate Linux `ETXTBSY` flake (#631).
- CI: listed explicit `PackageReference` items in Dependabot manifest (#620) and added `Microsoft.Extensions.DependencyModel` coverage (#636).

### Security
- Pinned `System.Text.Json` `11.0.1` and `Microsoft.Extensions.DependencyModel` `11.0.1` (direct ref in `Themia.Logging.csproj`) to clear `GHSA-mr7c-36pq-2g89` and `GHSA-jhxf-6qff-p2jg` (#636).

## [0.83.0] - 2026-12-27

### Removed
- **(breaking)** Dropped **SQL Server** support across Themia (#618): removed all 11 `*.SqlServer` packages and 6 `*SqlServer*` test projects, `FluentMigrator.Runner.SqlServer`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.Data.SqlClient`, `Testcontainers.MsSql`, and the transitive `System.Security.Cryptography.Pkcs` pin. Themia is now **`net10.0` + PostgreSQL-only**.
- **(breaking)** Removed enum members `DatabaseProviderNames.SqlServer`, `SequenceEngine.SqlServer`, `AuditEngine.SqlServer`, `MigrationEngine.SqlServer`, internal `AlertSqlFlavor.SqlServer`, and internal `MigrationLock.TextKey`/`TextKeyPrefix`. Fork from tag `v0.82.0` for the last release supporting SQL Server on `net10.0`.

## [0.82.0] - 2026-12-27

### Removed
- **(breaking)** Dropped **MySQL and MariaDB** support across Themia (#616): removed all 10 `*.MySql` packages and 3 `*MySql*` test projects, `MySqlConnector`, `FluentMigrator.Runner.MySql`, `Testcontainers.MySql`, `Testcontainers.MariaDb`, and MySQL/MariaDB branches across migrations, dialects, and tests. Fork from tag `v0.81.0` for the last release supporting MySQL/MariaDB on `net10.0` (with `MySqlConnector 3.1.0`).
- **(breaking)** Removed enum members `DatabaseProviderNames.MySql`, `SequenceEngine.MySql`, `AuditEngine.MySql`, `MigrationEngine.MySql` (`Postgres = 0`, `SqlServer = 2` remain pinned), and internal `AlertSqlFlavor.MySql`.

## [0.81.0] - 2026-12-27

### Changed
- **(breaking)** Dropped `net8.0` target framework across all 96 multitargeted packages; Themia now targets **`net10.0` only** (#614). Fork from tag `v0.80.1` for the last release supporting `net8.0` (includes `MySqlConnector 3.1.0` fix for `CVE-2026-160212`).
- Removed redundant explicit `PackageReference` items flagged as `NU1510` on `net10.0` (`Themia.Audit`, `Themia.AspNetCore.DataProtection`, `Themia.Exceptional`).
- Collapsed conditional `net8.0`/`net10.0` pins in `Directory.Packages.props` (`System.Security.Cryptography.Pkcs` → `10.0.13`, `Microsoft.AspNetCore.TestHost` → `10.0.9`), dropped `8.0.x` SDK entries from CI workflows, and removed `.github/dependabot-nuget/Manifest.Net8.csproj`.

## [0.80.1] - 2026-12-27

### Security
- **`MySqlConnector`** bumped `2.6.2` → `3.1.0` to remediate **CVE-2026-160212** (CVSS 4.0: 9.1, improper TLS certificate validation / MITM relay affecting `2.4.0`–`3.0.0`, #612).
- Aligned `Microsoft.Extensions.*` packages from `10.0.9` → `10.0.16` as required by `MySqlConnector 3.1.0` (`Logging.Abstractions` / `DependencyInjection.Abstractions >= 10.0.16`).

## [0.80.0] - 2026-12-27

### Added
- `Themia.ETax.Chromium` (new opt-in legacy package, `net8.0;net10.0`): holds `TaxDocumentRenderer` (same `Themia.ETax` namespace), `AddThemiaETaxRendering`, `ChromiumWithholdingPdfRenderer`, `AddThemiaETaxWithholdingChromiumRendering`, and all embedded `.hbs` templates for legacy tax (`"1"`–`"7"`) and withholding (`"1"`, `"2"`) rendering.
- `Themia.ETax` / `Themia.ETax.Withholding`: `ILegacyTaxDocumentPdfRenderer` and `ILegacyWithholdingPdfRenderer` seams so `Themia.ETax`, `Themia.ETax.Typst`, and `Themia.ETax.Withholding` have zero references to `Themia.Pdf`, `PuppeteerSharp`, or `Handlebars.Net`.
- `Themia.Pdf.Typst`: new `taxabb/v1` module (`/themia/taxabb/v1/taxabb.typ`, 9 chars <= `varchar(10)`) for Thai Revenue Code §86/6 abbreviated tax invoice / receipt — no buyer card, ex-VAT line/subtotal labels, statutory VAT-included statement on the Grand Total bar, payment-method row, and `CancelledCopy` watermark.
- `Themia.ETax`: `TaxDocumentTypstData.ForTaxAbbreviatedV1` (strips `"buyer"` PII, overrides `titleTh`/`titleEn`, keeps empty payment boxes and `CancelledCopy`, refuses notes/`Full`/`Discount`/`LogoSha256`/`WithheldSatang > 0`) and 3-arg `ITaxDocumentTemplateCatalog.StoredVersionFor(configuredVersion, kind, form)` default interface method.
- `Themia.ETax.Typst`: `TypstTaxDocumentTemplateCatalog.AbbreviatedVersion` (`"taxabb/v1"`), standalone permutation-safe `AddThemiaETaxTypst()` sharing one `TaxDocumentTemplateOptions` instance via internal `AddThemiaETaxCoreTemplateServices()`.

### Changed
- **(breaking)** `Themia.ETax`: removed `ProjectReference` to `Themia.Pdf`, `PackageReference` to `Handlebars.Net`, embedded `tax-document.*.hbs` templates, `TaxDocumentRenderer`, and `AddThemiaETaxRendering` (moved to opt-in `Themia.ETax.Chromium`). `AddThemiaETaxDocuments` drops its `Action<ThemiaPdfOptions>? configurePdf` parameter and resolves `ILegacyTaxDocumentPdfRenderer` lazily, failing closed when no renderer is registered. `TaxDocumentService` constructor now validates all 4 issuable `(kind, form)` pairs (`(TaxInvoiceReceipt, Full/Abbreviated)`, `(CreditNote, Full)`, `(DebitNote, Full)`) while keeping `HasLogoSlot` validation on the 3 `Full` pairs. See [MIGRATION.md](MIGRATION.md).
- **(breaking)** `Themia.ETax.Withholding`: removed `PackageReference` to `Handlebars.Net` and embedded `withholding-certificate.*.hbs` templates (moved to opt-in `Themia.ETax.Chromium`). Replaced `WithholdingCertificateRenderer(IVersionedPdfRenderer[, ITypstPdfRenderer])` constructors with `(ITypstPdfRenderer)` and `(ITypstPdfRenderer?, ILegacyWithholdingPdfRenderer?)`. `AddThemiaETaxWithholdingRendering()` drops `Action<ThemiaPdfOptions>? configurePdf` and registers via explicit factory lambda, failing closed when no backend supports the configured version. See [MIGRATION.md](MIGRATION.md).
- **(breaking)** `Themia.ETax.Typst`: `AddThemiaETaxTypst()` no longer requires `AddThemiaETaxDocuments` or Chromium to be registered; legacy template versions (`"1"`–`"7"`) fail closed (`Supports(_) == false`) on Typst-only hosts. See [MIGRATION.md](MIGRATION.md).

## [0.79.3] - 2026-12-26

### Added
- `Themia.Payments`: `HostedCheckoutUrl` strict HTTPS + plain ASCII DNS host allowlist validator (`IsValidHost`, `IsAllowed`, `TryValidate`) closing open-redirect and parser-differential bypasses (credentials, empty-userinfo `@`, WHATWG backslash `\`, non-default/malformed ports, trailing/leading/double dots, `%2e`, IP/hex/numeric-TLD literals, subdomains/suffixes, wildcards, IDN/fullwidth/ideographic-dot homographs, and control characters).
- `Themia.Payments.Beam`: `BeamOptions` hosted checkout host defaults (`PlaygroundCheckoutHost`, `ProductionCheckoutHost`, `CheckoutHostFor`), optional replacement `CheckoutHosts`, environment-isolated helpers (`EffectiveCheckoutHosts`, `IsAllowedCheckoutUrl`, `TryValidateCheckoutUrl`), and startup `BeamCheckoutHostsValidator` (never echoing raw values).

## [0.79.2] - 2026-12-25

### Added
- `Themia.ETax.Withholding`: pure, deterministic, zero-I/O RD Version 2.0 (16/06/2568) withholding e-Filing writer, validator, and filename generator for PND3, PND3A, and PND53 (`WithholdingEFilingWriter`, `WithholdingEFilingHeader`, `WithholdingEFilingPayeeEntry`, `WithholdingEFilingItem`, `WithholdingEFilingAddress`, `WithholdingEFilingOptions`, `WithholdingEFilingResult`, #607). Preserves `/` in `HouseNo`, `Soi`, `MooNo`, and `RoomNo`; defaults to UTF-8 without BOM (opt-in `EmitUtf8Bom`); rejects negative tax amounts; keeps `WithholdingFilingCsv` and `WithholdingCertificateSnapshot` untouched.

### Fixed
- SMTP outcome test server timing race (#606, test-only).

## [0.79.1] - 2026-12-23

### Fixed

- `Themia.Exceptional` alert store: on MySQL the alert job could fail with `Deadlock found when trying to get lock`
  when two instances ran together, leaving a sent batch claimed so it was re-sent after the lease (a duplicate alert).
  The cleanup and fail-exhausted scans took REPEATABLE READ gap locks that cycled with another instance marking a
  batch sent. Every alert-state write now runs at READ COMMITTED, a deadlock victim is retried (up to 3 times; all
  statements are idempotent), and migration `202612220001` adds `IX_ExceptionAlertState_App_Status_Claimed` so
  fail-exhausted range-scans instead of reading the whole table. `IExceptionAlertSqlDialect` gained a default
  `IsDeadlock(Exception)` (false), overridden by the three in-box dialects.
  MySQL READ COMMITTED writes need `binlog_format` ROW or MIXED when binary logging is on (the MySQL 8 default is ROW).

## [0.79.0] - 2026-12-21

### Security

- **(breaking)** `Themia.Modules.Storage` `TenantStorage` masks its logged exceptions and no longer logs blob keys,
  which are caller-chosen and can hold file names or e-mail addresses. Its warnings and errors carry the storage object
  id (`ObjectId`) instead, and `Key` reads `(masked)`. `IncludeExceptionDetail` restores both. The constructor gained
  an optional `IOptions<ExceptionLogDetailOptions>` parameter (binary break for code compiled against the old
  signature). See [MIGRATION.md](MIGRATION.md).

## [0.78.0] - 2026-12-20

### Security

- **(breaking)** `Themia.Mediator` `LoggingBehavior` and `Themia.AspNetCore` `ProblemDetailsMiddleware` no longer log
  the original exception. They log a `MaskedException` (original type name and stack trace, inner exceptions likewise,
  no message and no `Data`), because exception messages routinely carry personal data. The level rule, the rethrow and
  the client response are unchanged. `Themia.Exceptional` files a masked exception under the original type. Restore the
  old behaviour with `services.Configure<ExceptionLogDetailOptions>(o => o.IncludeExceptionDetail = true)`
  (coord #0280). See [MIGRATION.md](MIGRATION.md).
- **(breaking)** `CachingBehavior`, `CacheKeyIndex` and `TenantGuardBehavior` mask their logged exceptions the same way.
  A cache key embeds the serialized request, so it is now logged (and pushed as the `CacheKey` log property) as an
  opaque tag, `hmac:<16 hex>`: equal only within one process run and not recomputable. The same option restores both
  the exception and the raw key. Each constructor gained an optional
  `IOptions<ExceptionLogDetailOptions>` parameter (binary break for code compiled against the old signature).

## [0.77.0] - 2026-12-13

### Added

- **(breaking)** `Themia.Conversations`: `IConversationDataSubject.ListPersonMessagesAsync` lists the text messages one person posted, across every room of the tenant, in pages
  (coord 0278). Policy action `ConversationAction.ReadPersonMessages = 14`, separate from `ListPersonData`: it returns message bodies unmasked and is not audited, so grant it
  to the data-subject-request actor only. New types `PersonMessagesPage`, `PersonMessagesResult`, `PersonMessage`, `PersonMessagesOutcome`. The list reads exactly the rows
  `ErasePersonAsync` redacts (messages with text; a file-only message has no body to export). Rooms under legal hold or being purged are listed while their rows exist.
  **Source-breaking for every implementer of `IConversationDataSubject`** (a host fake or wrapper included): add the one new member `Task<PersonMessagesResult> ListPersonMessagesAsync(ConversationActor actor, string tenantId, PersonRef person, PersonMessagesPage page, CancellationToken cancellationToken = default)`. **Behaviour change for "allow everything except ..." access policies**: they now grant `ReadPersonMessages` and must deny it; see MIGRATION.md.

## [0.76.0] - 2026-12-12

### Added

- `Themia.Telegram` (new package, `net8.0;net10.0`, coord 0279), part 1: `TelegramOptions`, `AddThemiaTelegram`,
  `ITelegramInitDataValidator` (Mini App `initData` check: HMAC-SHA256 with the bot token, typed `TelegramInitDataOutcome`, never
  throws, no logging, nothing handed back unless valid) and `ITelegramWebhookVerifier` (constant-time check of
  `X-Telegram-Bot-Api-Secret-Token`, fails closed), registered by `AddThemiaTelegramWebhook`, which also requires a webhook secret at
  start when Telegram is enabled.
- `Themia.Telegram`, part 2: `ITelegramBotClient.SendMessageAsync` (`AddThemiaTelegramClient`), one `sendMessage` attempt per call that
  never retries or sleeps, with a typed `TelegramSendOutcome` (`Sent`, `Disabled`, `Transient`, `RecipientUnreachable`, `Terminal`),
  Telegram's own `RetryAfter`, and `MigratedToChatId` when a group became a supergroup. The status code decides the outcome, so an
  unreadable reply to an accepted message is still `Sent`. The bot token sits in the URL, so the client's handler turns off
  `System.Net.Http` activity and loggers.
  Part 1 follow-ups: `TelegramInitDataResult.Hash` (the verified signature, to key a replay store on) and a null `BotToken` or
  `WebhookSecret` now fails start with the options message instead of a `NullReferenceException`.
- `Themia.SecondFactor`: `ISecondFactorFreshness.IsFreshStrong(MfaProof?)` (coord 0270), a check-only answer to "is this a fresh strong
  proof" using the rule the service applies itself (strong, not from a recovery code alone, within `StrongAuthMaxAge`, two minutes of
  future skew). Registered by `AddThemiaSecondFactor`; reads no store and writes nothing. `true` does not prove the proof belongs to
  the current user or session, and the proof is not consumed.
- `Themia.SecondFactor.PostgreSql`: `AddThemiaSecondFactorPostgresStores` registers the stores, ceremony purge and the schema and
  reset-function probes without opening a database connection (coord 0275), and `SecondFactorPostgresSchema.Migrate(connectionString,
  options)` applies the schema. `AddThemiaSecondFactorPostgres` runs `Migrate`, then registers the stores. A caller that uses the
  stores-only method must run `Migrate` to completion before the host starts and on every boot or deploy: at host start the probes
  throw `SchemaVisibilityException` when a table is missing, or when either admin-reset function is missing or lacks the pinned
  `search_path` (see Changed).

### Changed

- `Themia.SecondFactor.PostgreSql`: host start now also checks the two admin-reset functions, `second_factor_reset_user` and
  `second_factor_break_glass_reset`, in the schema that holds `second_factor_audit`. It throws `SchemaVisibilityException` when
  either is missing (or has another signature), does not run with `search_path = pg_catalog, <schema>, pg_temp`, or is shadowed by
  another copy that the connection's `search_path` resolves first; the message names the function, and for the unpinned case prints
  the `ALTER FUNCTION` that repairs it. This applies to both `AddThemiaSecondFactorPostgres` and
  `AddThemiaSecondFactorPostgresStores`. `Migrate` does not repair a function whose migration is already recorded, so a database whose
  functions were replaced by hand (for example `CREATE OR REPLACE FUNCTION` without the `SET` clause) now stops the host until
  repaired. A connection or query fault still only logs a warning. See MIGRATION.md (0.76.0) for the query to run before upgrading.

### Fixed

- `Themia.Data.Migrations` (SQL Server and MySQL): a connect timeout while opening the migration-lock connection is now retried like the
  other transient open failures (`LockConnectRetries`, `LockConnectBackoff`). Both drivers raise a driver-specific exception for it
  (SQL Server error -2, MySqlConnector `UnableToConnectToHost`) that the runner did not recognise, so one slow handshake failed the
  migration at once. On MySQL the same code also covers a refused or unreachable host, which is retried too. A command timeout while
  taking the lock (SQL Server reports it as the same error -2) is still not retried, and neither is a lapsed lock wait.
  `IMigrationEngineAdapter.IsTransientConnectFailure(Exception)` is a new default interface member (default `false`), consulted for the
  open phase only; existing adapters and test doubles keep compiling and behave as before.

## [0.75.0] - 2026-12-11

### Added

- `Themia.Content`: an optional hand-entered effective date on a page (coord 0269). `ContentPage.EffectiveDate` and
  `ContentPageRevision.EffectiveDate` (`DateOnly?`, null means no date). `ContentPageSave.EffectiveDate` is a `ContentDateChange?`:
  null keeps the stored date, `ContentDateChange.Set(date)` stores one, `ContentDateChange.Clear` removes it. Revert restores the
  date of the target version, so reverting to a version saved without one (including any saved before this release) clears it.
  Admin PUT accepts `effectiveDate` (omitted keeps, `null` clears, `yyyy-MM-dd` sets); the public read returns it. Adds a nullable
  `effective_date` column to `content_pages` and `content_page_revisions`. `IContentPageImporter` does not carry the date: imported
  pages have none. A custom `IContentPageDialect` must bind the new parameters or the date is not stored.
- `Themia.Pdf.Typst`: `dossier/v1` module, an evidence dossier of titled sections holding field pairs, tables, text and
  captioned photos. All strings come from the caller.

### Changed

- **(breaking)** `Themia.Notifications`: the SMTP email sender now returns `NotificationOutcome.Failed`, where it used to
  throw, when the message was provably not accepted: the connection or TLS handshake failed, the server answered with a
  4xx/5xx refusal, or every recipient was refused (coord 0263). A partial recipient refusal, a dropped connection and any
  other unknown shape still throw. **A caller that ignores the result, or retries only in a `catch`, must now also check
  `result.Succeeded`.** `Failed` means "not accepted, safe to send again", and the cause may be temporary; custom
  `IEmailSender` implementations should follow the same contract. Known limit, unchanged: on .NET 8 `SmtpClient` reports
  success when the connection drops instead of the server's final reply.
- `Themia.ETax.Data` and `Themia.ETax.Withholding.Data`: every guard trigger function now pins `search_path`, so a caller's schema cannot
  change what the guard's comparisons mean, and immutable columns and the replacement id are compared by their stored value (a column of an
  extension type such as `ltree` keeps working). A value that is equal but stored differently (a `citext` case change, a `json`
  whitespace change) now counts as a change. A database that already ran the guard keeps its old functions: call `ApplyImmutability` again (and
  `ApplyRetentionPurge`, if used) in a new migration.

## [0.74.4] - 2026-12-11

### Added

- `Themia.ETax.Data` and `Themia.ETax.Withholding.Data`: an opt-in retention purge (coord 0272). `ApplyRetentionPurge(migration, map,
  minimumRetentionYears)` lets the guard delete rows older than a retention period of at least 5 years, only inside
  `TaxDocumentRetentionPurge` / `WithholdingCertificateRetentionPurge` (`CountAsync` then `PurgeAsync`, in the caller's transaction),
  with one append-only audit row per deleted row in `themia_etax_retention_purges`. Without the opt-in nothing can be deleted, as before.
  Opting in requires the issue date and source event columns in `ImmutableColumns` and freezes a legacy row's issue date.
- `TaxDocumentTableMap.SourceEventIdColumn`, and `IssueDateColumn` on both table maps.
- `Themia.Pdf.Typst`: `contract/v1` module (title, meta lines, preamble, numbered sections, signature lines, annex table)
  on A4 portrait. All strings come from the caller; the module holds no legal text.
- `Themia.Pdf.Typst`: `audit-appendix/v1` module, the signature evidence pages appended after a signed document
  (signature image, evidence lines and document digests per signer).
- `Themia.ETax.Withholding`: `ConfigureThemiaETaxWithholdingTemplates` chooses the template version new certificates are issued under
  (default unchanged, "2"), so an app can opt into `wht/v1`. With `wht/v1` and no Typst renderer, resolving
  `WithholdingCertificateService` throws before a number is consumed. Adds `WithholdingCertificateRenderer.Supports`.
- `Themia.ETax.Withholding`: `WithholdingCertificateService` is now registered through a factory, so `ValidateOnBuild` no longer
  checks its dependencies at host start; a missing store or number source surfaces at the first resolve.
- `ProblemLogLevel.For(exception, mappings)` in `Themia.AspNetCore`.
- New package `Themia.Logging.Abstractions` (`net8.0;net10.0`) with `IExceptionLogLevel`. `Themia.AspNetCore` implements it
  and `AddThemiaProblemMapping` registers it.

### Changed

- **`LoggingBehavior` can log a client error as `Warning`.** It asks the registered `IExceptionLogLevel` and logs
  `Error` when there is none. `AddThemiaProblemMapping` registers one that follows `ProblemDetailsMiddleware`: a status
  below 500 (a Themia 4xx exception, `IProblemMappable`, or a mapping) is a `Warning`; unmapped and 5xx stay `Error`.
  **An app that never calls `AddThemiaProblemMapping` sees no change.** **A mapping on a broad base type lowers the
  pipeline log too:** if you map `ArgumentException` to 400, an `ArgumentNullException` raised by a bug in a handler is
  a `Warning` and raises no alert. Narrow the mapping to your own exception types if those must alert.
- `Themia.Mediator` and `Themia.AspNetCore` now depend on `Themia.Logging.Abstractions`.

### Security

- **`Themia.Pdf.Typst`: typst can no longer download packages.** A document importing `@preview/...`, also through a
  computed path, made the renderer fetch it from `packages.typst.org`. The renderer now points typst at a refused
  proxy, so such an import fails the render.
- Pin `Microsoft.Bcl.Cryptography` and `System.Text.Json` to 10.0.16 (GHSA-jhxf-6qff-p2jg, denial of service; the graph
  resolved 10.0.2 and 10.0.9).

## [0.74.3] - 2026-12-09

### Added

- `Themia.Pdf.Typst`: the new immutable module `/themia/report/v1/report.typ` prints a titled A4 report of tables from
  JSON of final display strings (title, optional subtitle, issuer, red banner, meta lines; per section a heading, a table
  with per-column alignment and width, an optional total row and notes). The header repeats on every page and free text is
  printed literally, never parsed as Typst markup. It replaces a Chromium HTML print for reports such as a commission payout
  (coord #0267, the Chromium exit).
- `Themia.Pdf.Typst`: the new immutable module `/themia/quotation/v1/quotation.typ` prints a priced A4 document (quotation or
  order confirmation): title, meta line, party boxes, a line-item table with summary rows, free-text blocks and footnotes. Every
  value is a final display string (no arithmetic or rounding in the module) and every label comes from the caller. No C# builder.
- `Themia.Pdf.Typst`: the new immutable module `/themia/wht/v1/wht.typ` prints the Thai withholding tax certificate (50 ทวิ)
  on one A4 page in the look of Chromium template v2: the 13-digit tax id boxes, 18 income lines, funds line, payer
  conditions, cancelled watermark and replacement-copy mark. Display strings only; no arithmetic.
- `Themia.ETax.Withholding`: template version `wht/v1` (`WithholdingTemplates.TypstVersion`) prints with Typst through a new
  `WithholdingCertificateRenderer(IVersionedPdfRenderer, ITypstPdfRenderer)` constructor. The existing constructor and the
  Chromium versions "1" and "2" are unchanged. `CurrentVersion` stays "2": this release adds the print path only, so a
  certificate is issued under `wht/v1` only when the app asks for it. `IsSupported("wht/v1")` is static and true even where no
  Typst renderer is registered; printing then throws `InvalidOperationException` naming `AddThemiaTypst`. The stored id is 6
  characters, so an adopter `template_version` column needs at least that width. `Themia.ETax.Withholding` now references
  `Themia.Pdf.Typst` (coord #0267, the Chromium exit).

## [0.74.2] - 2026-12-06

### Fixed

- `Themia.ETax`: `TaxDocumentSender` now logs a store failure during a run and a sent-but-unmarked document at `Error` with an
  exception, so an alert sink such as `ExceptionalSerilogSink` no longer drops them. The exception holds a fixed message, the
  document id and the original exception type name only: no inner exception and no original message (PII).

## [0.74.1] - 2026-12-05

### Changed

- `Themia.Notifications.Line`: HTTP 501 and 505 are no longer retried, and are reported as `Rejected` instead of
  `TransientFailure`. The docs now state the worst-case call time and the effect of a host-wide resilience handler.

## [0.74.0] - 2026-12-05

### Added

- `Themia.Notifications.Line` (new package): LINE Messaging API sender. Pushes a text message with an
  optional link under a retry key, probes whether a user is reachable, returns typed results, retries
  server errors and timeouts up to a cap, and keeps user ids and tokens out of logs and HTTP traces
  (coord #0264).

## [0.73.5] - 2026-12-04

### Fixed

- `Themia.ETax`: a shutdown while the mailer was still sending could email the document twice. A send in flight now gets
  `TaxDocumentSendOptions.ShutdownGrace` (new, default 5 seconds) to answer and be recorded, no new send starts once the run
  is cancelled, and a failed result is recorded (and alerted) despite the cancellation. The host must cancel the job token on
  shutdown and wait for `RunOnceAsync`. Delivery stays at-least-once: no answer within the grace, or a killed process, can
  still send twice.

## [0.73.4] - 2026-12-04

### Added

- `Themia.Content`: a page can carry a `category`, a plain-text `summary` and a `sortOrder`, and
  `IContentPageService.ListPublishedByCategoryAsync` lists published pages by category.
  `MapThemiaContentPublicEndpoints` serves it as `GET {prefix}?category=&lang=&page=&limit=`.
- Three columns and an index on `content_pages` (migration `202612040001`).

A host that already maps its own `GET` at the public content prefix gets an ambiguous-match error; move one of
the two. A custom `IContentPageDialect` must add the columns to its selects and implement
`SetPageListingSql`, `ListPublishedByCategorySql` and `CountPublishedByCategorySql`; until then, setting or
listing these throws `NotSupportedException`.

### Fixed

- `Themia.ETax`: a shutdown that cancelled the sender just after the mailer accepted lost the `Sent` mark, so the
  document was emailed again. `ITaxDocumentStore.MarkSentAsync` is now called with `CancellationToken.None`.
- `Themia.Content`: a slug ending in a line break (`"terms\n"`) passed the slug rule; it is now refused. A page
  already stored under such a slug can no longer be read or saved through the service.
- `Themia.Conversations`: the default masker could hide a harmless guest message on a busy machine, because its 100 ms regex timeout is wall-clock.
  All its patterns now run without backtracking (linear time) with no timeout, and it refuses text over 8000 characters; a refusal hides the body, as before.

## [0.73.3] - 2026-12-03

### Security

- `MapThemiaLocalStorage` no longer renders stored documents on the API's origin. A download link whose signed
  value carries no disposition is now served as `attachment` unless the stored type is JPEG, PNG, WebP or GIF.

### Added

- The Local provider honours `PresignedUrlRequest.ContentDisposition`: it is signed into the link (`cd`) and
  sent as `Content-Disposition`; an edited, removed or added `cd` is refused with `403`. The value must be
  printable ASCII.
- `IStorageUrlService.GetDownloadUrlAsync` and `ITenantStorage.GetDownloadUrlAsync` overloads that take a
  `contentDisposition`, and `LocalUrlSigner.Sign` / `TryVerify` overloads that cover it. An implementation of
  either interface that does not override the new method throws `NotSupportedException`.

### Changed

- **(breaking)** Every non-image Local download link, PDF included, now downloads instead of opening in the browser. To keep a
  file **the host generated itself** opening inline, use the new overload with `"inline"`. Never use `inline`
  for user uploads. See [MIGRATION.md](MIGRATION.md#0733).
- **(breaking)** The Local provider now throws `ArgumentException` for a download `ContentDisposition` outside
  printable ASCII; before, it ignored the value.
- `Themia.Storage` and `Themia.Storage.AspNetCore` must be on the same version: an older endpoint refuses
  (`403`) a link that carries `cd`.
- `Themia.Conversations` no longer warns at startup that the local provider cannot force a download.

## [0.73.2] - 2026-12-03

### Added

- `IConversationCloser.CloseAsSystemAsync(actor, tenantId, conversationId)` (`Themia.Conversations`): a host job closes a room without joining it as a
  participant. A separate interface, so an adopter's own `IConversationService` keeps compiling; registered by `AddThemiaConversations`. The actor must be
  `ConversationActorKind.System` with a `UserRef` naming the job (anything else throws `ArgumentException`), and the host's `IConversationAccessPolicy` is asked
  for `ConversationAction.Close` with that actor, so the default policy still denies. An unknown or foreign id answers `Refused`. No participant is created and
  no message is posted. `IConversationService.CloseAsync` still refuses a system actor.
- Document attachments (`Themia.Conversations`): `application/vnd.openxmlformats-officedocument.*` DOCX, XLSX and PPTX (a package with no VBA project or ActiveX part, checked by exact
  main part with no decompression; this is a shape check, not a malware scan), and UTF-8 `text/plain` and `text/csv` can now go on `AllowedAttachmentContentTypes`. They are stored byte for byte and served as
  downloads under the extension of the stored type (`x.exe` sent as DOCX is `x.docx`). Legacy `.doc/.xls/.ppt`, macro types and password-protected Office files
  (OLE2) are refused. `MaxAttachmentBytesByContentType` adds a smaller cap per type, enforced before the file is buffered. The defaults are unchanged.

### Changed

- `ConversationOptions.Validate` now refuses an `AllowedAttachmentContentTypes` entry the package cannot verify (it used to refuse every upload of it at runtime), so a
  host that allow-listed such a type fails at startup instead. Entries match in any case but are not trimmed: `" application/pdf "` now fails at startup. The defaults and the types in use by known hosts are unaffected.

## [0.73.1] - 2026-12-02

### Added

- `TypstTaxDocumentRenderer` (`Themia.ETax.Typst`): the concrete `ITypstTaxDocumentRenderer` that prints stored `tax/v2` (receipt) and
  `taxnote/v2` (credit/debit note) documents through `ITypstPdfRenderer`, reusing `TaxDocumentTypstData.ForTaxV2` / `ForTaxNoteV2`.
  `AddThemiaETaxTypst` registers it (TryAdd, so an app's own renderer wins); it needs `AddThemiaTypst` and an `ITaxDocumentLogoSource`
  (`AddThemiaETaxDocuments`), and a missing one fails at first resolution of `TaxDocumentService` with a message naming the call. A logo
  the snapshot records but the source no longer holds is a `TaxDocumentLogoException` (permanent failure). Golden tests pin the whole
  `TypstDocument` (main source, data JSON, creation timestamp, file names and byte hashes) for 16 fixtures on net8.0 and net10.0, a
  matrix test proves every combination the catalog accepts at issue time can be printed, and real-Typst tests (`TYPST_PATH`) cover
  every payment method, the discount, a logo and a retried send with identical bytes.

## [0.73.0] - 2026-12-02

### Added

- `Themia.ETax.Typst` (new package): `TypstTaxDocumentTemplateCatalog` (family id `tax/v2`; a receipt is stored as `tax/v2`, a credit or
  debit note as `taxnote/v2`, which is exactly 10 characters, the stored column width, so a longer id such as `taxnote/v10` needs a
  column change; versions "1" to "7" answer through `LegacyTaxDocumentTemplateCatalog`), `CompositeTaxDocumentRenderer` (routes by the
  stored version: Typst ids to an `ITypstTaxDocumentRenderer`, the rest to the Chromium `TaxDocumentRenderer`) and
  `AddThemiaETaxTypst()`, which works in either order with `AddThemiaETaxDocuments` and does not call it. The Typst renderer itself follows
  once the Typst data builder is released; until then an app registers its own `ITypstTaxDocumentRenderer`.
- `Themia.ETax`: `ITaxDocumentTemplateCatalog` says what each stored template version prints, at issue time: `IsSupported`,
  `StoredVersionFor(configured, kind)`, `PrintsForm`, `PrintsPaymentMethod`, `PrintsDiscount`, `HasLogoSlot`. The default,
  `LegacyTaxDocumentTemplateCatalog`, answers for versions "1" to "7" exactly as before, so nothing changes until an app registers
  another catalog. A configured family id can store a different module per kind (a receipt "tax/v2", a credit or debit note
  "taxnote/v2": both fit the `varchar(10)` column). `TaxDocumentService` has a constructor taking the catalog; it checks every
  kind's stored version against the catalog and the renderer when built, refuses a form, payment method or discount the stored
  version does not print BEFORE a number is allocated, and stamps the per-kind version. The sender still asks only the renderer
  (`Supports`), so rows issued under "1".."7" keep printing whatever catalog is registered.
- `Themia.ETax` (behaviour change): `ConfigureThemiaETaxTemplates` no longer rejects an unknown `TemplateVersion` at registration, because the catalog may be registered after it; a blank id still throws there. An unknown version now fails with `InvalidOperationException` when `TaxDocumentService` is first resolved (startup if resolved eagerly).
- `Themia.ETax`: `ITaxDocumentPdfRenderer` (`Supports(version)` + `RenderForSellerAsync`) is the seam `TaxDocumentSender`
  and `TaxDocumentService` render through, so an app can change the snapshot-to-PDF step without forking the lease, retry
  and evidence logic. `TaxDocumentRenderer` (Chromium) implements it and `AddThemiaETaxRendering` registers it as the
  default unless an adopter registered one first. The sender refuses a version the renderer does not support as
  `template_unsupported`, and `TaxDocumentService` throws at construction when the renderer cannot print the configured
  `TemplateVersion`. **(breaking)** `TaxDocumentSender` and `TaxDocumentService` constructors now take
  `ITaxDocumentPdfRenderer` instead of `TaxDocumentRenderer`; callers passing a `TaxDocumentRenderer` only recompile.
- `Themia.ETax`: `TaxDocumentTypstData.BuyerLines(snapshot)` returns the lines the Typst buyer card prints (name, address, grouped tax id with branch), so a preview shows the buyer as the PDF will.
- `Themia.ETax` / `Themia.Pdf.Typst`: `TaxDocumentTypstData.ForTaxNoteV2(snapshot, marker)` and the new immutable module
  `/themia/taxnote/v2/taxnote.typ` print credit and debit notes in the `tax/v2` look. A full cancellation prints derived
  values (original = the credit total, correct = 0) and the cash refunded. It takes an optional seller `logo` (same rules as
  `ForTaxV2`) and uses the spaced budget `A4PortraitSpaced`: 8 rows alone, 8 + 10, 20 in the middle, every row and gap 1.5x
  as in `tax/v2`. It throws `NotSupportedException` for a tax invoice / receipt, the abbreviated form and undefined values.
- `Themia.ETax`: `TaxDocumentTypstData.ForTaxV1(snapshot, marker)` builds the `data.json` and creation timestamp for the
  `Themia.Pdf.Typst` module `tax/v1` from a `TaxDocumentSnapshot`, so apps share one deterministic mapping. It throws
  `NotSupportedException` for credit/debit notes, the abbreviated form, a logo, a replacement reference and the
  cancelled marker, which `tax/v1` cannot print.
- `Themia.Pdf.Typst`: new immutable module `/themia/tax/v2/tax.typ`, the owner's Stitch layout for the full tax
  invoice / receipt (Sarabun, repeated headers across pages, replacement reference, `CancelledCopy` watermark). Same data
  JSON as `tax/v1` plus an optional `logo` file name (max 16 mm high, 13 mm on later pages, 40 mm wide, every page); every
  stacked line and table row is 1.5x as far apart as in `tax/v1` (larger cell padding in the item table and totals),
  so a page holds fewer rows: 9 alone, 9 + 11, 20 in the middle (`TaxDocumentPageSize.A4PortraitSpaced`). `tax/v1` is unchanged.
- `Themia.ETax`: `TaxDocumentTypstData.ForTaxV2(snapshot, marker, logo)` builds the data for `tax/v2`. It accepts a
  replacement reference, `CancelledCopy` and an optional `TaxDocumentLogo` (carried in the new
  `TaxDocumentTypstData.Files`, which the caller must pass to `TypstDocument`; a missing or mismatching logo throws
  `TaxDocumentLogoException`). It throws `NotSupportedException` for credit/debit notes, the abbreviated form and
  undefined kind, form or marker values.

## [0.72.3] - 2026-12-01

### Added

- **`Themia.Modules.Identity`: `IRefreshTokenService.RevokeAllInScopeAsync` (coord #0254).** One call that ends every live
  refresh-token session of one scope, for incident response. `RevokeAllRequest` names an explicit `RevokeScope`
  (`CurrentTenant` or `Platform`; there is no "all tenants" value), a `Reason`, the requester, optional `ExceptUserIds` and an
  optional `StampRotation.Rotate` that also rotates the security stamps so access tokens die within the stamp-cache window.
  Works in pages of at most 500 users, each page committed on its own, so it is resumable and idempotent after a failure;
  returns `RevokeAllResult(SessionsRevoked, StampsRotated)` and raises `IIdentityEventObserver.OnSessionsRevokedInScopeAsync`.
  Must not be called inside an open transaction. The default interface method throws `NotSupportedException`, so custom
  `IRefreshTokenService` implementations keep compiling. `RefreshTokenService` gains a constructor taking `ITenantContext`,
  the observers and the stamp `IMemoryCache`; the old constructor stays, and DI uses the new one.

## [0.72.2] - 2026-11-30

### Fixed

- **`Themia.SecondFactor.PostgreSql`: the break-glass reset functions can no longer be pointed at the caller's own tables (coord #0253).** `second_factor_reset_user` and `second_factor_break_glass_reset` kept the migration session's `search_path` (`SET search_path FROM CURRENT`), which never named `pg_temp` and usually held `"$user"`. A caller with only EXECUTE could create a temp table (or a schema named after their role) called `second_factor_audit`, and the function wrote the audit row there: a factor wipe with no audit trail. New migration `202611300001` runs `ALTER FUNCTION ... SET search_path = pg_catalog, <schema of the real tables>, pg_temp` on both. The schema is read from the catalog, not configuration, so apps that migrate into a non-`public` schema (for example `identity`) keep working. `ALTER` keeps each function's identity, owner and grants (no second copy). Chosen over re-creating the bodies with schema-qualified names so the plpgsql is not copied into a format string; with `pg_catalog` first and `pg_temp` last the unqualified table names can only resolve to the real schema. Upgrade: nothing to do beyond running the migration; it must run as the function owner and fails loudly if the tables or functions are not found. Runbook: a `SECURITY DEFINER` wrapper must call `second_factor_break_glass_reset` (actor `db:<session_user>`) or derive the actor, never pass a caller-supplied actor to `second_factor_reset_user`.

## [0.72.1] - 2026-11-29

### Fixed

- **`Themia.Content.AspNetCore`: the public page endpoint no longer returns the editor id (coord #0252).** `GET {prefix}/{slug}` served the stored `ContentPage` to anonymous callers, including `updatedBy` (the id of the admin who last saved), `isPublished` and `createdAt`. It now returns `slug`, `language`, `title`, `markdown`, `currentVersion` and `updatedAt` only; the admin routes are unchanged. A client that read `isPublished` or `createdAt` from the public route must read them from the admin route instead. Apps that mount `MapThemiaContentPublicEndpoints` should bump.

## [0.72.0] - 2026-11-27

### Added

- **Themia.Modules.Identity: `IProofAuthTokenIssuer` and `SessionProofs.From` (coord #0246).** An app-channel session finished with `IProofAuthTokenIssuer.CompleteSessionAsync(..., SessionProofSnapshot proof)` now stores the proof on the new session, so `amr` and `auth_time` appear in the first token and survive refresh and `RenewSessionAsync`. `GuardedAuthTokenIssuer` implements both interfaces, and the new one is registered with the same scoped instance as `IAuthTokenIssuer`. With no `ISessionProofStore` registered the call throws before the ticket is spent; a proof that cannot be stored burns the ticket, revokes the new refresh token and throws; a request that already carries a proof, or a proof dated in the future, is an `ArgumentException`. The proof is asserted by the caller: pass only what your own verification established. `SessionProofs.From(SecondFactorResult, SessionRestriction)` builds the snapshot for a Themia-verified factor (a recovery code is never strong); the second-factor bridge now uses it too. `IProofAuthTokenIssuer` always resolves `GuardedAuthTokenIssuer`, so an app that replaced `IAuthTokenIssuer` with its own type must replace `IProofAuthTokenIssuer` as well.

### Fixed

- **Themia.Modules.Identity:** a refresh that races `RevokeAllForUser`, a family revoke or `RevokeAllForUserExcept` now answers `Invalid`. Before, it could mint a session the revoke missed (coord #0245).
- **Themia.Conversations:** a legal hold that `ILegalHoldPort` reports after a purge has claimed a conversation now stops the purge. The check runs before any file is deleted and again before the rows are deleted, in both the room purge and the retention sweep. The conversation moves to LegalHold, and erasure answers Deferred (the sweep counts it as held). Behaviour change: a conversation held late now stays LegalHold instead of being purged. A hold that lands during the file deletes keeps the messages, not the files already deleted.

## [0.71.0] - 2026-11-25

### Added

- **`Themia.Conversations`: room-scoped purge, `IConversationDataSubject.PurgeConversationAsync` / `PurgeConversationBySubjectAsync` (coord #0244).** Deletes one conversation (messages, participants, read markers, events, attachment rows and stored files) and returns `ConversationPurgeResult` (`Outcome`, `MessagesDeleted`, `AttachmentsDeleted`, computed `Held` and `Failed`; counts only, no text). Outcomes: `Purged`, `NotFound` (idempotent: a repeat call returns the tombstone's counts), `Deferred` (legal hold from the row or `ILegalHoldPort`, or an upload younger than `AttachmentUploadGrace`), `Failed` (a file could not be deleted; the room stays `Purging` and a retry resumes), `Refused`. It shares one purger with the retention sweep, so a tombstone and a `Purged` event are written as for a sweep. The by-subject overload never creates a room. New policy action `ConversationAction.PurgeConversation` (separate from `Erase`; a policy that does not know it denies). The tombstone records no actor: keep who asked in your own audit.

### Changed

- **Adopter signal:** `IConversationDataSubject` gained two members, so an adopter's own fake or implementer of it stops compiling until it adds them.
- `PostAsync` and attachment staging now refuse a room whose retention state is not Active or LegalHold (a `Purging` room answers `Closed`), so nothing is written into a room being deleted.

## [0.70.0] - 2026-11-21

### Added

- **`Themia.Exceptional.AspNetCore`: `ExceptionalDashboardOptions.AllowAnonymousAssets` (default `false`, coord #0240).** When set, `GET {mount}/dashboard.css` is answered without calling `Authorize` or the browser-access cookie check, for hosts that proxy the dashboard into a sandboxed frame whose stylesheet request carries no credential. Only the exact stylesheet path is exempt (any other spelling, the pages, the detail view and the actions stay gated), and the body is the constant stylesheet. Trade-off: anyone can then confirm the dashboard's mount point by requesting that path.

### Tests

- `Themia.Quartz`: hostile-name tests for the History, Executions, Calendars and Scheduler views and a quote-name case for the Jobs trigger page.

### Changed

- `Themia.Quartz`: a layout view rendered without a page model now throws an `InvalidOperationException` naming the view and the model type, instead of an `InvalidCastException`.

### Fixed

- **fix: encode names in Quartz dashboard views (`Themia.Quartz`).** Job, trigger and group names were written into the dashboard pages without HTML encoding. Anyone who can set those names (job registration code, or any user of an app that lets users name scheduled jobs) could run script in the browser of an administrator who opens `/admin/jobs`. Names are now encoded in every view. Upgrade if untrusted input can reach a job, trigger or group name.
- **fix: encode the `emptyIfNull` helper output (`Themia.Pdf`).** The built-in helper wrote its value without HTML encoding, so a template using it on user-supplied text (names, addresses) emitted that text as markup. It now encodes like `{{value}}`. A template that relied on `emptyIfNull` to pass an HTML fragment through must switch to `{{{value}}}` for trusted fragments.
- **`Themia.Quartz`: the `/admin/jobs` dashboard runs under a strict CSP (`script-src 'self'; style-src 'self'`) (coord #0236).** The views no longer carry inline `<script>`, inline `style=` attributes, `javascript:` links or event-handler attributes. Per-page data moves to a JSON block (`<script type="application/json" id="page-data">`, `<`, `>` and `&` escaped) read by static scripts under `Content/Scripts/pages/`; styles became classes in `Site.css`.

### Tests

- `Themia.Modules.Identity`: a refresh with a token that was never revoked is refused and left unconsumed once its user is soft-deleted (`RefreshTokenService` user lookup), with a positive control that an undeleted user still rotates.
### Changed

- **(breaking default) `Themia.Exceptional.AspNetCore`: `ExceptionalDashboardOptions.EnableActions` now defaults to `false` (coord #0235).** The `POST {guid}/protect`, `/delete` and `/hard-delete` routes were mapped by default under the same `Authorize` as the read-only list and detail, so an app that never set the option gave delete and hard-delete to everyone who could read the dashboard. They are now opt-in. An app that relies on the buttons must set `EnableActions = true`; an app that already sets it explicitly is unaffected. See [MIGRATION.md](MIGRATION.md#0700).

## [0.69.0] - 2026-11-18

### Added

- `Themia.Conversations`: `IConversationDataSubject.ListPersonAttachmentsAsync` lists the attachments a person owns or sent, metadata only (coord #0229, for a data-subject access request). It reads through the same predicate `ErasePersonAsync` deletes by, so an export and an erasure cannot drift. New `ConversationAction.ListPersonData` is checked by the access policy; `PersonAttachmentsResult` carries an outcome (`Listed`, `Refused`, `Invalid`) so a refused call is never an empty list. **(breaking for implementers of `IConversationDataSubject`, see [MIGRATION.md](MIGRATION.md#0700))**

## [0.68.0] - 2026-11-18

### Added
- **Challenges: `ChallengeVerifyResult.ChallengeId` (coord #0230).** A `Verified` result (from `VerifyAsync`,
  `VerifyByTokenAsync` and the handle path; a `PeekAsync` result carries none, the code stays live) now carries the id of the accepted challenge, so a caller that keeps no
  state between issue and verify can call `RefundAsync(result.ChallengeId!.Value)` after a successful sign-in and
  not be rate-limited by its own issue window. It is `null` for every other outcome by design: a failed guess must not
  be able to refund a charge. Additive; no migration.
- **Identity: `IExternalLoginLinkService.LinkReplacingHolderAsync` (coord #0233) (breaking for implementers).** Links an
  external identity to a claimant and, in the same transaction, takes it from a named holder (for example a stub the
  caller vetted). A compare-and-swap: it moves the link only while the holder is still the expected one, answers
  `LinkedToAnotherUser` (nothing written) to anyone else, a platform-partition holder, or the loser of a race, and never
  throws on that race. Both `OnBeforeLinkExternalLogin` (claimant) and `OnBeforeUnlinkExternalLogin` (holder) are consulted
  before the transaction opens; after commit both users are announced. The holder's sessions are not revoked: call
  `IRefreshTokenService.RevokeAllForUserAsync`. See MIGRATION.

## [0.67.2] - 2026-11-18

### Fixed

- `Themia.Challenges`: `PurposeOptions.MaxLiveChallenges` above 1 is now enforced (coord #0231). Issuing past the cap voids the oldest live challenges so only the newest N stay verifiable; before, only 1 was honoured and six issued codes all verified at a cap of 2, widening the guess budget per scope to `MaxAttempts` x live codes. No API change. Purposes that set a cap above 1 and issue more than that many codes within the TTL now see the oldest codes stop verifying (see MIGRATION).

## [0.67.1] - 2026-11-18

### Fixed

- `Themia.Analyzers`, `Themia.SourceGenerator`, `Themia.Generators.Abstractions`: build against Roslyn 5.0.0 again (coord #0234). 0.66.0 and 0.67.0 referenced 5.12.0, which no released .NET SDK can load (`CS9057`: no THEMIA rule ran, the source generator did not run, consumers failed with `CS1061` on `ApplicationGeneratedServiceRegistration`). The pin is now a floor set by the oldest supported SDK (`eng/floor-sdk.txt`, 10.0.100), Dependabot ignores `Microsoft.CodeAnalysis.CSharp`/`.Analyzers`, and the `Analyzer flow` CI job builds a consumer on that SDK and fails on `CS9057`/`CS8032`. No API change.

## [0.67.0] - 2026-11-18

### Added

- `Themia.Challenges`: `IChallengeHandles.VerifyByHandleAsync(handle, purpose, code, tenantId)` verifies a code against the one challenge a sender-held handle (the `ChallengeId` the issue call returned) names, and `PurposeOptions.RequireHandle` makes `VerifyAsync`/`PeekAsync` throw for a purpose so no scope-keyed verify is left (coord #0232). Nothing is charged until the handle resolves; the charge is a per-handle `VerifyWindow` bucket (reserved purpose `__themia_handle_verify__`), and only the handle's own row loses an attempt. Closes the lockout where a stranger who knows an address spends the owner's `VerifyWindow` and attempt budget. Additive: no schema change, `IChallengeService` unchanged.

### Known issue

- 0.66.0 and 0.67.0 are not usable: the analyzers and the source generator reference Roslyn 5.12 (`Microsoft.CodeAnalysis.CSharp` bumped by Dependabot), and no released .NET SDK ships a compiler that new (10.0.403/10.0.404 run 5.9). Every build reports `CS9057`, no THEMIA rule runs, and a consumer of the source generator fails with `CS1061` on `ApplicationGeneratedServiceRegistration`. Fixed in 0.67.1; do not use 0.66.0 or 0.67.0. (An earlier note here told adopters to update the SDK; there is no SDK to update to.)

## [0.66.0] - 2026-11-17

### Added

- `Themia.Analyzers` THEMIA105 (Warning, category `Themia.Privacy`): flags exception text passed to a logging call (`ex.Message`, `ex.ToString()`, an `InnerException` message, or the exception object itself used as a template argument, in `ILogger` extension methods, `ILogger.Log`, `[LoggerMessage]` methods and `LoggerMessage.Define` delegates). A library exception message can carry personal data. The exception argument and `ex.GetType().Name` stay allowed. It ships in the same analyzer package as THEMIA101-104, so an app that references a Themia data package gets it on the next bump. See `docs/analyzers/THEMIA105.md`.
- `Themia.Conversations`: `IConversationOversightAttachments.OpenAsync` (coord #0228), an audited download URL for a file in a room staff are not in. Same gate and order as `IConversationOversight.ReadAsync` (member with a user reference, policy `OversightRead`, audit port present, one transaction with the audit row), and the URL is signed only after the audit row committed; no audit, no URL. Registered by `AddThemiaConversationAttachments`. `OversightRead.AttachmentId` (init-only) is set on these entries. `ConversationAction.OversightRead` now also grants file opens through this call. No HTTP endpoint in this release.

### Changed

- Log templates that carried exception text no longer do: `Themia.Mediator` `LoggingBehavior` drops `{ErrorMessage}` (the exception object is still the log's exception), and `Themia.MultiTenancy` `TenantResolutionMiddleware` logs `{ExceptionType}` instead of `{Reason}` for an identifier that cannot be bridged. Dashboards or alerts keyed on those properties need the new names.

## [0.65.0] - 2026-11-16

### Fixed

- `Themia.Conversations` attachments (coord #0221-#0224): a post whose staged upload was swept before the commit is now rejected (`AttachmentRejected`) instead of attaching a deleted object; unpaired surrogates are dropped from stored file names; a misconfigured image processor logs one warning (exception type only) while the rejection stays; the name a masker returns goes through the same character filter, length cap and extension as a client's name.

### Changed

- `ExternalIdentity.DisplayName` is documented as not stored or logged by Identity (coord #0226), and a three-engine test now guards it: after `ResolveOrProvisionAsync` with a marker name, the marker appears in no text column of any Identity table (found through the engine catalog) and in no log output. No behaviour change.

### Added
- `Themia.ETax`: an optional `TaxDocumentDiscount` on `TaxDocumentSnapshot.Discount` for a tax invoice/receipt whose purchase was partly or fully paid with credit (coord #0227). The lines keep the full purchase ex-VAT; `Totals.ExVatSatang` is the sum of the lines minus the discount, and VAT is worked out on that remaining amount. Template versions 4 to 7 print purchase / less / remaining / VAT / total, and a document without a discount renders as before. Full-form receipts only; credit and debit notes, abbreviated receipts and the frozen template versions 1 to 3 refuse it (`NotAllowed`, field `discount`). The field is omitted from the stored JSON when absent.

## [0.64.0] - 2026-11-16

### Changed

- **`Themia.Modules.Identity.Abstractions`: `IPlatformUserReader` remarks.** The sign-in flows detect the reader with `is IPlatformUserReader` on the registered `IUserService`, so a decorator that wraps `IUserService` hides it and platform users keep the pre-hook copy. A wrapper must implement `IPlatformUserReader` and forward to the inner service. New conformance test on every engine (incl. SQL Server): the reader finds a platform user from any tenant scope and never a tenant's user.

### Added

- **`Themia.Modules.Identity.Abstractions`: `IPlatformUserReader.FindPlatformUserByIdAsync`**, a read of a tenant-less user by id regardless of the ambient tenant; implemented by `UserService`. Used by the sign-in flows to re-read a platform user after the success hook.

### Fixed

- **`Themia.Modules.Identity(.AspNetCore)` / `.ExternalAuth.AspNetCore`: the session is minted from a fresh read of the user after the sign-in success hook** (coord #0225). A hook that changes the account (granting a role rotates the security stamp) left the access token carrying the stamp read before the hook, so with `ValidateSecurityStampOnEachRequest = true` the first request answered 401 `invalid_token`. The password, one-time-code, external and second-factor-completion paths now re-read the user by id after the hook, apply the same active / lockout / tenant gate again (a hook that deactivated the account now denies the login), and mint the session from that copy. No public API change. A platform user (no tenant) is invisible to the tenant-scoped `FindByIdAsync`, so it is re-read through the new `IPlatformUserReader` (`UserService` implements it; only a tenant-less row can match). An external-login host that registers no `IUserService`, or whose user service does not implement `IPlatformUserReader`, keeps minting from the resolved user.

## [0.63.2] - 2026-11-15

### Fixed

- **`Themia.Conversations`: the attachments migration (`202611150001`) is idempotent step by step.** It returned early when the staging table existed, but on MySQL (non-transactional DDL) the collation pins and both indexes come after `CREATE TABLE`, so a run that died there and was rerun recorded the version without them. Each step now checks its own state. Integration tests on PostgreSQL, MySQL and SQL Server upgrade a database from the previous version with rows in it, replay, and finish a partially applied run.

### Added

- **`Themia.Conversations`: attach files to a post and download them** (coord #0182, item 2). New `IConversationAttachments` (`PostAsync` with `AttachmentUpload` files, `OpenAsync` returning a presigned URL of `AttachmentDownloadLifetime`, default 60 s, served with an attachment disposition); `AddThemiaConversationAttachments()` registers it and fails startup without an `IStorageProvider` or `IImageProcessor`. A separate interface, so adopter fakes of `IConversationService` still compile. Files must match `ConversationOptions.AllowedAttachmentContentTypes` (default jpeg, png, webp, pdf; no wildcard, no SVG) and their magic bytes; images are re-encoded through `Themia.Imaging` (EXIF and GPS dropped), a corrupt image rejects the message. `PostOutcome` gains `AttachmentRejected` and `QuotaExceeded`; `ConversationMessage.Attachments` lists the files. The per-conversation quota is re-checked under the counter lock, so parallel posts cannot pass the cap together. Migration `202611150001` adds `conversation_attachments.file_name` and the staging table `conversation_attachment_uploads`: a key is committed there before its object is written and removed in the post transaction, so erasure and purge reach every object, and the retention sweep deletes stale entries (`AttachmentUploadGrace`, 1 h). The stored file name keeps only the leaf of the client's name, drops control and Unicode format characters (a right-to-left override cannot disguise an extension) and always ends in the extension of the stored type (`.pdf`, `.jpg`, `.png`, `.webp`), so a PDF sent as `x.html` downloads as `x.pdf`; file names go through `IConversationMasker` for guest viewers. A cancelled or dropped call after the post transaction committed keeps the stored message's files. `Themia.Conversations` now references `Themia.Imaging`.
- **`Themia.Conversations.AspNetCore`: HTTP surface for Conversations** (coord #0182, item 5). New package (net8.0;net10.0): `AddThemiaConversationsHttp()` and `MapThemiaConversations(prefix)` map the guest link exchange, message list, post (JSON, or multipart with files when `IConversationAttachments` is registered), read mark and attachment download. The host supplies `IConversationActorResolver` (startup fails without it) and may set `ConversationHttpOptions.ClientKey`; the default is the remote address with a startup warning. Guests get a `__Host-` cookie per conversation (`HttpOnly`, `Secure`, `SameSite=Strict`) whose key the store re-proves on every call. Every `POST` needs `X-Requested-With: themia`; the order is CSRF, caller, rate limit, body size, parse, validation, service. Built-in per-node limits for exchange, unproven guest requests and posts (see the package README for their limits). `GuestSessionKey.Reveal()` exposes the key for the cookie.
- `Themia.Storage` / `Themia.Storage.S3`: `PresignedUrlRequest.ContentDisposition` is signed into S3 download URLs.

## [0.63.1] - 2026-11-14

### Security

- **`Themia.Exceptional.AspNetCore` browser access hardening** (api-review security of #472, notes N1-N7). The dashboard cookie is bound to `ExceptionalOptions.ApplicationName` and the dashboard mount, so a cookie from another app sharing a Data Protection key ring no longer unprotects (existing 15 min cookies are invalidated once). `{prefix}/session` refuses `Sec-Fetch-Site: cross-site` when `SameSite` is Strict. `{prefix}/ticket` requires the `Authorize` predicate before `MintUser`. The session cookie is no longer set when the redeem fails, and a non-ASCII `return` falls back to the prefix. Dashboard HTML sends `X-Frame-Options: DENY` and (unless the host set one) `Content-Security-Policy: frame-ancestors 'none'`; an app that frames the dashboard must now allow it itself. Startup fails without an `IChallengeService`. `ticket=` is masked in captured URLs.

## [0.63.0] - 2026-11-14

### Added

- **`Themia.Exceptional.AspNetCore`: opt-in browser access to the dashboard** (coord #0216). `ExceptionalDashboardOptions.BrowserAccess` adds `POST {prefix}/ticket` (60 s single-use `Themia.Challenges` ticket) and `GET {prefix}/session` (redeems it for a 15 min `__Secure-themia_dash` cookie, `AuthorizeUser` re-checked on every request). Fixes Telegram alert links answering 404 in a browser. `SameSite` defaults to Strict; set Lax when web and API are on different registrable domains. Requires `AddExceptionalDashboardPurpose()` on `ChallengeOptions`. `Themia.Exceptional.AspNetCore` now references `Themia.Challenges`. Unset = no change. See `docs/exceptional-browser-access.md`.
- `ExceptionalOptions` default redactor now also masks `ticket` values.

## [0.62.1] - 2026-11-14

### Added

- **`Themia.Conversations`: `IConversationNotifications.DrainAsync` batches unread messages into one debounced notification per recipient** (coord #0182). New `IConversationNotificationSubscriber` port (ids and counts only, at-least-once, `BatchId` for dedupe), per-recipient cursor and lease in the new `conversation_notify_cursors` table (migration `202611140001`, applied by the existing migration run), `ConversationOptions.NotifyDebounce` (2 min) and `NotifyLeaseDuration` (5 min). Locks only the cursor row (`SKIP LOCKED` on PostgreSQL and MySQL 8, `UPDLOCK, READPAST` on SQL Server); `MarkRead` and posts are not blocked. Marks `conversation_events.delivered_at` once every recipient is covered. The purge deletes cursor rows with the conversation. The three dialects gain `CursorClaimTableHint` and `CursorClaimRowLockClause` (default-throwing on `IConversationDialect`, so a custom dialect compiles and fails only if the drain runs).

## [0.62.0] - 2026-11-14

### Added

- **`Themia.SecondFactor`: README with the recipe for importing existing TOTP secrets without re-enrolling, and an integration test that runs it** (coord #0203). `IMfaMethodStore.AddAsync` with the stored secret, its protection scheme and `LastUsedStep` plus a protector that still reads the old scheme; documented limits: the import does not check length and a secret under 16 bytes throws when used at sign-in, so screen lengths first (80-bit legacy secrets must re-enrol), and one `TotpOptions` applies to all users. No code change in the package.
- **`Themia.ETax.Withholding`: `WithholdingFilingCsv.Build` writes the monthly PND3 / PND53 CSV an accounting office keys a return from** (coord #0164). One file per form per month, one line per income row (payee tax id, name, address, date paid, income type, amount, rate, tax withheld), with row count and total paid / withheld as control figures. It is not the Revenue Department's e-filing layout: apps do not file themselves. Only Issued certificates count (a cancelled one and its replacement are never both in the file), every snapshot is checked against its stored hash, text cells that start like a formula are defused, and `ToUtf8Bytes()` adds a byte order mark so a spreadsheet reads the Thai text. A digit-only payee tax id or certificate number is written as the text formula `="0105556123456"` so a spreadsheet keeps its leading zero (PND53 ids start with 0).
- **(breaking) `Themia.Payments`: `RefundCreation.Amount`, the refund amount as the provider answered it** (coord #0211). A trailing
  optional `Money? Amount = null`; null means the provider echoed none (or one that could not be read) and is "not
  confirmed", never zero. A caller that must not mark a refund Succeeded on an answer it cannot reconcile compares
  `Amount` with what it asked for only when it is set. `Themia.Payments.Beam` fills it from the `amount`/`currency`
  of the refund answer when both are present and valid, and never throws on a malformed echo (the refund is already
  made, a refusal would invite a retry). `Themia.Payments.TwoCTwoP` leaves it null: the Payment Process refund
  answer carries no amount. The two-argument constructor is kept, so existing `new RefundCreation(id, status)` calls
  and gateways built against it bind unchanged. The echo field names are
  not yet confirmed against Beam's sandbox; until then expect null.
  A source and binary break, see [MIGRATION.md](MIGRATION.md#0620): `Deconstruct` on `RefundCreation` now has three outputs instead of two (a
  `var (id, status) = creation;` must become `var (id, status, _) = creation;`), and record equality now includes
  `Amount`, so two creations that differ only in `Amount` are no longer equal.

## [0.61.1] - 2026-11-14

### Added

- **`IRefreshTokenService.IsSessionLiveForRotationAsync`** adds a member with a default (it calls `IsSessionLiveAsync`), so a custom implementation keeps compiling and behaving as before. The default `RefreshTokenService` overrides it to resolve the owner in any tenant. For the refresh flow after a token-hash match only: it must never be called with a caller-supplied user id.

### Deprecated

- **`ExceptionAlertCandidate.Message` is obsolete.** It has been always empty since the alert digest stopped carrying the exception message, and nothing reads it. It will be removed in the next MINOR release; a custom `IExceptionAlertStore` that sets it can stop, and one that reads it was already getting an empty string. Setting or reading it now raises CS0618, which fails a build that treats warnings as errors.

### Fixed

- **The first value masked after a process start is no longer replaced by `***` when it did not need masking.** The compiled masking regexes in `Themia.Exceptional` are JIT-compiled on their first match, and that time counted against the 100 ms match timeout, so on a cold start the first call could time out and the whole value was dropped (fail closed, no leak). Each masker now runs its patterns once when it is first used. A value that really defeats a pattern is still replaced whole; a test now pins that.

- **A refresh of a tenant user is no longer refused when the refresh scope has no ambient tenant (0.61.0 regression).** A refresh carries no JWT. With the default `RuntimeTenantAccess` the flow runs the rest of the refresh inside `BeginScope(user.TenantId)`, so that setup was not affected; with `PerTenantModel` or a fixed/custom `ITenantContext` the ambient tenant stays empty, 0.61.0's post-rotation liveness check resolved the owner in the ambient tenant only, a live, just-rotated tenant session read as dead and the refresh returned `Invalid`. The flow now asks `IsSessionLiveForRotationAsync`. A revoked, expired or stamp-changed session is still refused. The 0.61.0 MIGRATION note missed this case and is corrected.

## [0.61.0] - 2026-11-14

### Added

- **`Themia.Payments.Beam`: `BeamOptions.BaseAddress` points the client at a fake Beam server for end-to-end stacks.** Nullable and off by default, so nothing changes until it is set; when set it wins over the address for `Environment`. Validated on start: only with `Environment = Playground` (an override with Production is refused), a bare origin with no user info, path, query or fragment, and `http` only for a loopback host (`localhost`, `127.0.0.0/8`, `::1`), `https` otherwise. The failure message never echoes the address. The merchant id and API key are sent to the override, so set it only for an environment you control. Requested in coord #0214.
- **A federated login that proved MFA at the identity provider is no longer challenged again** (coord #0203). Set `OidcProviderConfig.TrustsFederatedMfa` (off by default, so nothing changes until you opt in) and `OidcExternalAuthProvider` checks the verified id_token's `amr` and `auth_time` with `FederatedMfaVerifier` (issuer is the provider's own; max age `FederatedMfaMaxAge`, default 15 minutes) and exposes only the verified result as `ExternalIdentity.VerifiedSecondFactor`. `ExternalAuthenticationFlow` then treats a Verify/Enrol requirement as met, issues no ticket, and stores the proof (known `amr` values, strong, the IdP `auth_time`) under the new session before the access token is minted, so the token and a later refresh both carry it. A policy `Denied` still wins; without an `ISessionProofStore` registered the proof is ignored and the policy decides as before. The claims count only when the sign-in is bound to the attempt: the client must send a fresh random nonce per attempt (never a constant) in `ExternalAuthRequest.Nonce` and the PKCE `code_verifier` in `ExternalAuthRequest.CodeVerifier`, both kept in the client's own session; without either the proof is dropped with a warning and the app's own second-factor policy applies (sign-in itself still works). The library only sees that a verifier was sent: the client must use PKCE with `S256`, and the identity provider must require PKCE for the client (or reject a `code_verifier` when the authorize request had no `code_challenge`), else a made-up verifier passes. `AmrClaims.IsKnown` is new. Internal: `SessionProofClaims` moved to `Themia.Modules.Identity.Tokens.AspNetCore` and the proof-first issue sequence is shared as `AuthTokenIssuer.IssueWithProofAsync`.

### Fixed

- **The Telegram alert client no longer shows up in HttpClient tracing, which carried the bot token.** The token is part of the request path, and `url.full` on the `System.Net.Http` activity (net10) and the `HttpHandlerDiagnosticListener` events (net8) included it, so an app with OpenTelemetry HttpClient instrumentation exported it. The named client now uses a `SocketsHttpHandler` with a null `ActivityHeadersPropagator`; replacing its primary handler undoes that, and the `System.Net.Http` EventSource still reports the path to an attached EventPipe session (see `docs/exception-alerts.md`).
- **Telegram exception alerts no longer carry the exception message** (owner decision 2026-11-11). The digest is now application, environment, type, count, first/last seen and the admin link; the masked message line is gone, and the alert queries no longer read the `Message` column. `ExceptionAlertCandidate.Message` stays for compatibility but is always empty. If you relied on the message text in the alert, open the admin link instead. Docs: [docs/exception-alerts.md](docs/exception-alerts.md).
- **`System.Formats.Cbor` is pinned to 9.0.24** (transitive via Fido2 4.0.1, advisory GHSA-vmv3-wvjp-wqpj). A fresh restore no longer fails the build with NU1902 under `TreatWarningsAsErrors`. `dotnet pack` promotes a centrally pinned transitive dependency to a direct dependency, so the `Themia.WebAuthn` nuspec now requires `System.Formats.Cbor` 9.0.24 or later and apps that use it restore the patched version without pinning it themselves.
- **`Themia.Conversations`: `PostAsync` asks the access policy again once it holds the conversation row lock** (coord #0210). The first check still runs before the transaction; a second one runs after the `last_seq` update, so a post that raced an app transaction which changes the caller's standing and locks the same row (a reassignment) is refused and rolled back (the sequence stays dense) instead of landing after the change. One extra `CanAsync` call per post, while Themia holds its connection and the row lock: the policy needs its own connection, must read only the app's own tables, and on SQL Server needs `READ_COMMITTED_SNAPSHOT` or must lock the conversation row before it writes rows the policy reads. Not closed: a first post that opens the room before the app stores its own map row (the app's transaction takes no conversation lock then; lock by subject instead of the map join), and `Join`/`Close`, which take no lock (a stale one writes no message and every later read and post asks the policy again).
- **(breaking) Second-factor reset no longer reads a revoke of nothing as success, and a refresh no longer mints a token for a session that just ended.** `RevokeSessionsResetObserver` throws when `RevokeAllForUserAsync` revoked nothing and the target is not visible in the tenant scope (a user with no active sessions is still fine). `AuthenticationFlow.RefreshAsync` refuses the rotation when the session has no proof row and is no longer live, so a token without the restricted-session claim is not issued for a session revoked between rotation and the proof read. A custom `IRefreshTokenService` must therefore implement `IsSessionLiveAsync` for refresh too, not only for `RenewSessionAsync`. The break-glass runbook now says to keep the role `NOLOGIN` and the gate's coverage limits. See [MIGRATION.md](MIGRATION.md#0610) (a custom `IRefreshTokenService`).

## [0.60.0] - 2026-11-10

### Added

- **(breaking) `IClaimService.ReplaceRoleClaimsAsync(roleId, claimTypes, desired)` replaces a role's claims of the given types atomically** (coord #0209). One transaction deletes the stored rows of those types that are not desired, inserts the missing ones and collapses duplicate rows of a kept pair; claims of other types are untouched. Every holder's security stamp rotates once, and only when something changed. The first statement updates the role row (`LastModifiedAt`), so two concurrent replaces of one role are serialized and the result is exactly one caller's set, never a union. `claimTypes` must not be empty; an empty `desired` revokes every claim of those types; a reserved type, a null value, or a desired type outside `claimTypes` throws. **Breaking for implementers:** anything that implements `IClaimService` (a test fake) must add the member; see [MIGRATION.md](MIGRATION.md#unreleased). Known limit: `role_claims` has no unique index, so rows added by other paths can still duplicate; a replace collapses them. On SQL Server and MySQL the default collation is case-insensitive, so a replace of `"perm"` also matches and removes rows typed `"Perm"`; PostgreSQL does not.

## [0.59.0] - 2026-11-10

### Added

- **Themia.Exceptional retention sweep (coord #0207).** `ExceptionalOptions.Retention` (`Enabled` default off, `Days` 30, `SweepInterval` 1 day, `BatchSize` 1000 up to 4000, `MaxBatchesPerSweep` 100) registers a hosted service that deletes stored exceptions whose `CreationDate` is older than `Days`, in batches, never touching protected rows. No lease and no schema change: each batch is a plain delete, so several instances only delete rows the other already removed. `Days` must be longer than `RollupPeriod` and is validated on start. Bind it in the options callback: `config.GetSection("Exceptional:Retention").Bind(o.Retention)` (env `Exceptional__Retention__Enabled`, `__Days`, `__SweepInterval`). The sweep logs counts at Information and, on failure, only the exception type name at Warning. The three engine dialects implement the new `IExceptionRetentionSqlDialect` (`PurgeBatchSql`); a custom dialect must implement it too before `Retention.Enabled` is turned on, otherwise start fails with a clear message.
- **Exception alerts to Telegram (`Themia.Exceptional`).** Upgrade note: the migration builds `IX_Exceptions_App_LastLog` on `Exceptions` with a plain `CREATE INDEX`, which blocks writes on PostgreSQL (and builds offline on SQL Server Standard) while it runs; on a very large table apply it in a quiet window. Opt-in `AddThemiaExceptionalAlerts(o => ...)` runs a hosted job (default every minute; never in the Serilog sink or the request path) that sends one plain-text digest per run through `IAlertChannel` (one implementation: Telegram `sendMessage` via `IHttpClientFactory`). Triggers: a never-seen `ErrorHash`; a hash quiet for `QuietPeriod` (default 24h) that returns; `DuplicateCount >= CountThreshold` (default 50) in one rollup. Off by default; options are validated when enabled. Alert state lives in the new `ExceptionAlertState` table (migration `AddExceptionAlertState`, also adds `IX_Exceptions_App_LastLog`), so alerts are idempotent across restarts and instances; delivery is at-least-once. Digest carries application, environment, type, a masked and truncated message, count, first/last seen and an admin link; never stack trace, request data, IP or tenant. The bot token is never logged (the named HttpClient drops the default HTTP loggers). Hourly message cap, retries on transient errors only with backoff, Telegram 429 `retry_after` honoured. A custom `IExceptionalSqlDialect` must also implement the new `IExceptionAlertSqlDialect` to use alerts. Docs: [docs/exception-alerts.md](docs/exception-alerts.md).
- **Second-factor PR C (coord #0203): the restricted-session gate, the admin reset and the break-glass reset. This closes the bridge: an app may turn `AddThemiaIdentitySecondFactor` on once it also calls `AddThemiaRestrictedSessionGate()` and marks the endpoints below.**
  - **Gate.** `AddThemiaRestrictedSessionGate()` (Identity.AspNetCore) wraps the registered `IAuthorizationMiddlewareResultHandler` (call it after any custom handler of your own). After an endpoint's own policy passes, a token that carries the new reserved claim `sf_restr` (`RecoveryOnly` or `UpgradeDue`, written only while the session is restricted) is refused with a 403 problem, `code: second_factor_restricted`, unless the endpoint carries `[AllowRestrictedSession]`. It works for `[Authorize]`, roles, named and inline policies, and an app `FallbackPolicy`. The token claim is only a hint: the gate re-reads the session row, so an enrolment lifts the restriction on the next request. A missing or unparsable `sid` or user id, a session that is no longer live, a missing row or a failing store all refuse (fail closed). Unrestricted tokens never touch the database. **Consumers must mark `[AllowRestrictedSession]` on:** the second-factor enrol endpoints, sign-out, the user's own methods list, and the `/me` and boot endpoints a client needs to show the enrol screen. Everything else is refused for a restricted session.
  - **Admin reset.** `AddThemiaIdentitySecondFactorAdmin()` (or `AddThemiaSecondFactorAdmin()` with your own `IMfaActOnPolicy`) enables `ISecondFactorAdminService.ResetAsync`. Checks, in order: the actor's fresh strong proof, not yourself, a non-blank reason of at most 500 characters, then `IMfaActOnPolicy` (Identity: target in the actor's tenant and `RoleLevelPolicy.CanActOn` on both levels (strictly lower, or Level1 on Level1)). One transaction under the per-user locks deletes the target's methods, unused recovery codes, pending enrolments and user state and writes the `admin.reset` audit row; then every `ISecondFactorResetObserver` runs (Identity revokes the target's refresh tokens). Host start fails without an act-on policy and at least one observer; there is no default that allows. A failed revocation returns `SessionsNotRevoked` and does not undo the reset; repeat the call.
  - **Break-glass.** Migration `SecondFactorResetMigration` adds the SQL functions `second_factor_reset_user` and `second_factor_break_glass_reset` (`REVOKE`d from `PUBLIC`; audit actor `db:<session_user>`). Runbook: [docs/second-factor-admin-reset-runbook.md](docs/second-factor-admin-reset-runbook.md).
  - `IMfaMethodStore.AddAsync` in the PostgreSQL store now takes the per-user advisory lock, so an enrolment cannot commit between a reset's delete and its audit row.
- **Known limit.** A reset revokes refresh tokens, not access tokens already issued: they live until they expire. Tighten `AccessTokenLifetime` if that window matters; rotating the security stamp on reset is a candidate follow-up.
- **`PaymentEvent.RefundId` (coord #0206).** A Beam `refund.succeeded` / `refund.failed` webhook now carries the provider's refund id from the signed body, so an app matches the event to its refund row without parsing `RawJson`; `null` for every other event. `PaymentEvent.Amount` is already the refunded amount for a refund event. Optional init member, non-breaking.

### Fixed

- **`Themia.Payments.Beam`: `GetChargeAsync` now sets `Charge.PaidMethod` (coord #0205).** A charge read back by id, by reference or through its payment link carries the method it was paid with once it is `Succeeded` (`CARD`/`CARD_INSTALLMENTS` → `Card`, `QR_PROMPT_PAY` → `QrPromptPay`, `ALIPAY`/`WECHAT_PAY` → `Wallet`), the same mapping the webhook already used. It stays `null` while unpaid, failed, or for a type the adapter does not map. Additive: `Charge.PaidMethod` already existed.

- **`ISessionSecondFactorEnrolment` refuses a session that is not live (F2 of the second-factor reset work).** `ConfirmTotpEnrolAsync` / `CompletePasskeyEnrolAsync` did not check that the `sid` session was still live, so a stale access token (session revoked by an admin or break-glass reset, expired, or not the caller's) could still enrol a new factor. They now ask `IRefreshTokenService.IsSessionLiveAsync` and return `NotAvailable` without calling the service or lifting any restriction; a live session with no proof row (a sign-in that needed no second factor) still enrols with no proof. This must be in place before an app enables `AddThemiaIdentitySecondFactorAdmin`.

### Changed

- **Themia.Exceptional stored data is now masked by credential shape (coord #0208).** Behaviour change of stored data and of `DefaultRedactor` output. A JWT, `Bearer`/`Basic` value, `Authorization` header value or `key=secret` pair (keys matched by suffix: token, secret, password, passwd, pwd, api key, access key, credential) is replaced by `***` in `Message`, every `Detail` field (message, stack trace, inner exceptions, `Data` entries), `Url` and `RequestBody`, and under any key in `DefaultRedactor`. `DefaultRedactor` also masks keys containing `passwd`, `pwd`, `access-key` or `credential`. `ErrorHash` is computed from the masked message, so message-only groups (no stack trace) re-hash once on upgrade. Opt out of the stored-text masking with `ExceptionalOptions.MaskCredentialValues = false`; that flag does not change `DefaultRedactor`, and a custom `Redactor` replaces `DefaultRedactor` entirely. Over-masks by design: `auth:`/`token:` followed by a value masks it (`https://auth:8080` becomes `https://***`) and "Basic validation" becomes "***". Known residual: an opaque random string in free text with no key or JWT shape is not detected, and a host-supplied `RequestContext` log property is stored as given.

## [0.58.0] - 2026-11-09

### Added

- **New package `Themia.Modules.Identity.SecondFactor`: bridges Identity to the multi-method `Themia.SecondFactor` layer, with the proof kept per session (coord #0203 PR B2). Do not turn it on in any app until the framework gate (PR C) ships (it has: see Unreleased, `AddThemiaRestrictedSessionGate`).** The bridge (`ISecondFactorBridge`, `AddThemiaIdentitySecondFactor()`) verifies or enrols a factor against a pending second-factor ticket and completes the ticket with a proof stored on the session (`identity.session_second_factor`, keyed by the session id `sid`; migration `SessionSecondFactorMigration`, EF and Dapper both). The proof is carried through mint, rotation and renew and reaches the access token as `amr` and `auth_time` (now reserved claim types). A session with no row reads as no second factor (fail closed): sessions open at upgrade must sign in again before acting on second-factor-protected operations. A recovery code opens a `RecoveryOnly` session and a mandatory upgrade or spare opens an `UpgradeDue` one; both can enrol a strong method while fresh and nothing else, and a recovery-code proof is always stored Weak so it never passes the fresh-strong gate. **Nothing in the framework refuses a restricted session on other endpoints yet:** that gate (an authorization policy or filter refusing `RecoveryOnly` and `UpgradeDue` everywhere except enrol) is PR C, and until it ships no app may turn the bridge on, or a restricted session would reach every endpoint an ordinary session can. Also new: `MfaSecondFactorPolicy`, `ISessionProofReader`, `ISessionSecondFactorEnrolment`, `ISessionProofStore`, `ISecondFactorProofCompletion`, `ISecondFactorTicketService.PeekAsync` (an existing implementer of the interface must add it) and `MfaProof.RecoveryCodeOnly` as a required parameter. `IAuthTokenIssuer` refuses a `SessionRequest` that carries a `Proof` (`ArgumentException`): only the second-factor completion sets one. `AddThemiaSecondFactor` now fails options validation when another `ITotpReplayStore` or `IWebAuthnChallengeStore` is registered in place of the second-factor layer's. `IdentityAnonymiser` gained a repository constructor parameter. `Themia.Framework.Core` now lets `Themia.Modules.Identity.SecondFactor` use the internal `TenantContextAccessor.BeginScope` (same version required, as for the other Identity packages).
- **`Themia.Payments`: `PaymentEvent.PaidMethod` and `PaymentEvent.SourceId`, filled for Beam charge webhooks** (coord #0201). `BeamMapping.ToPaidMethod` maps the Beam payment method conservatively; a method string it does not recognise leaves `PaidMethod` null.

### Changed

- **(breaking) Second-factor and session APIs from 0.57.x changed shape.** Each is checked against the v0.57.2 source; see [MIGRATION.md](MIGRATION.md#0580). (1) `ISecondFactorTicketService` has a new member `PeekAsync`: anything that implements it (a fake, a wrapper) stops compiling until it adds it. (2) `MfaProof` has a new required constructor parameter `RecoveryCodeOnly` (`new MfaProof(strength, at)` no longer compiles; `SecondFactorResult.ToProof()` builds one from a result). (3) `IssueOutcome` has a new member `SecondFactorDenied`, returned by `IAuthTokenIssuer.StartSessionAsync` when the second-factor policy denies the user: an exhaustive `switch` stops compiling and a non-exhaustive one silently misses it. (4) `amr` and `auth_time` are reserved claim types: a `SessionRequest.AppClaims` entry of either type now throws `ArgumentException` (it did not before). (5) `SessionRequest` gained an optional `Proof` parameter (source-compatible, binary-incompatible for a prebuilt consumer) and `IAuthTokenIssuer` refuses a request that carries one; `AddThemiaSecondFactor` fails options validation when another `ITotpReplayStore` or `IWebAuthnChallengeStore` is registered in place of the second-factor layer's.
- **CI: the build gate keeps running when reviewdog cannot be installed**, and reviewdog is pinned to v0.21.2 instead of latest.

## [0.57.2] - 2026-11-08

### Added

- **`Themia.ETax`: `TaxDocumentBuyerBlock.Lines(buyer, templateVersion)` and `Lines(buyer, options)` return the buyer block exactly as the PDF prints it** (coord #0204), so an app preview, tick or hash cannot drift from the printed document. The lines follow the browser's white-space rules per template family (the address keeps its line breaks on templates 1 to 3 and joins on one line on 4 to 7) and the tax id and branch wording the template prints. Full form only: an abbreviated document prints no buyer block. Apps hash `templateVersion + Lines` at confirmation, recompute at issue and refuse on a mismatch. The branch and tax-id wording moved into one internal helper shared by both render models; rendered output is unchanged and no template was edited.

## [0.57.1] - 2026-11-07

### Fixed

- **Data layer: a versioned instance (`IVersionedEntity`, e.g. `User`) goes back to its pre-transaction version when a transaction the caller opened with `BeginTransactionAsync` ends without a commit.** The save moves the instance to `loaded + 1` before the commit, so a rollback, a dispose without commit or a commit that threw left it one ahead of its row: re-saving that instance after a concurrent writer landed matched the winner's version and overwrote it. EF and Dapper now record each instance's version before its first save in any transaction and restore it when the transaction does not commit; an EF scope that rolls back also clears the change tracker (as `ExecuteInTransactionAsync` already did), so the next load reads the row and a service call such as `SetActiveAsync` cannot re-write rolled-back values from the tracked instance. A save that fails inside a transaction the caller still commits restores only its own entries (the earlier saves are committed). A Dapper `SaveChangesAsync` that opens its own transaction and fails midway now restores the instances of the operations that ran. The bump stays in the same `UPDATE` as the write (a post-commit bump would reopen a lost-update window). Not covered: an instance after a bulk `UpdateWhereAsync` stays behind its row (fails closed), and observers notified inside a caller transaction that later rolls back still hear about the write.

## [0.57.0] - 2026-11-07

### Added

- **Identity: `IUserPasswordHashService.SetPasswordHashAsync` (coord #0202).** Writes a password hash the caller already computed (`null` clears it), through the same pass as `SetPasswordAsync`: it rotates the security stamp, voids the user's live password-reset links, lifts a lock and announces `UserMutation.Password`. For an app that keeps its own hash and mirrors it into Themia, where `SetPasswordAsync` would hash the plaintext again. A separate interface, resolved as the same scoped instance as `IUserService` (a replaced `IUserService` that does not implement it fails at resolve time), so existing `IUserService` implementers do not break. Inside the caller's transaction, save your own writes first so nothing else is pending (a lost race discards the whole unit of work's pending changes and the retry still reports success), call it last before committing, and roll back on any non-success result: the stamp-cache eviction and the announcement happen before the commit. A hash the configured `IPasswordHasher` cannot parse (bcrypt under Argon2id) never verifies and counts as a failed login attempt.

## [0.56.0] - 2026-11-06

### Fixed

- **`Themia.Framework.Data.Sequences`: `ITransactionalSequenceAllocator` no longer deadlocks on MySQL at the first use of a key.** Ten callers allocating a brand-new key at once while the first seeder rolled back could fail with error 1213 ("Deadlock found when trying to get lock"); the victim loses its whole caller transaction, so it could not be retried in place. On MySQL the first-use seed row (`next_value = 1`) now commits on its own short connection, cloned from the caller's connection with `AutoEnlist=false`, with a bounded retry on 1213/1205 for that seed only. A key that already exists costs one plain `SELECT` and no side connection, so allocating the same key twice in one transaction behaves as before. Gap-freeness is unchanged: the counter `UPDATE` and its row lock stay in the caller's transaction, and the seed row is always the value an unseeded key starts at. Postgres and SQL Server are unchanged (25 runs each of the same rollback test: 0 failures). Two behaviours to know: a first caller that rolls back now leaves the seed row at 1 instead of removing it, so `EnsureSequenceAsync(key, startValue)` must run before the first allocation of a key; and a `tx.Connection` that is not a `MySqlConnection` (a wrapper or profiler) keeps the in-transaction seed.

### Added

- **Identity: `User.ConcurrencyVersion` (coord #0195 note 6 residual).** A stale full-row save of a user (loaded before an erasure, a security-stamp rotation or a lockout) now fails instead of writing old values back: it could restore erased PII, revive a rotated stamp or lift a lockout. `IUserService` mutators return the new `UserMutationOutcome.Conflict` (nothing written; reload and decide again). Backed by a new framework opt-in, `IVersionedEntity` (portable `long` counter, identical on EF Core and Dapper, SQL Server and PostgreSQL), and migration `202611060001` (`identity.users.concurrency_version bigint NOT NULL DEFAULT 0`). Set-based `UpdateWhereAsync` on a versioned entity also bumps the counter, so a bulk write followed by an `Update` of an earlier load in the same scope now throws `ConcurrencyException`. `IIdentityAnonymiser` retries up to four lost races (login attempts bump the version). Raw SQL against `identity.users` does not bump the version. **Known residuals:** (1) A wrong guess that starts a lock still moves the version (a stale full-row save loaded before the lock must not lift it); every other login write (the failure counter below a lock, a right guess clearing it, a re-hash) leaves it alone through `IBulkUpdateSetters.WithoutVersionBump()`. The cost: a stale full-row save (a profile edit, say) that was loaded before a wrong guess was charged writes the old failure count back, so it can erase the guesses charged between its load and its save; it cannot lift a lock that has started. `SetPasswordAsync`, `SetActiveAsync` and `DeleteAsync` reload and retry up to four times on a lost race (hashing once, voiding the reset links on every pass), re-checking the tombstone and re-asking the hook on every pass, and answer `Conflict` only after the fifth loss; the other mutators answer `Conflict` at the first loss, and the caller reloads and retries. (2) Dapper writes `loaded + 1` back to the entity before the commit, so after a rolled-back transaction the same instance conflicts with itself (fails closed; reload it). (3) The login-failure gate can still write `access_failed_count` onto a tombstone (a counter, no personal data). (4) Dapper's soft-delete `Remove` bumps the version without checking it, where EF checks. (5) MySQL is not exercised: Identity migrations support PostgreSQL and SQL Server only. (6) After a failed or rolled-back unit of work, reload the entity; never re-`Update` a held instance. The data layer moves the instance to `loaded + 1` before the transaction can still roll back, and two known paths leave it there: a Dapper unit of work with several operations where an earlier one succeeded and a later one failed, and an EF transaction opened with `BeginTransactionAsync` and rolled back by hand (a lost race, the common failures and a rolled-back `ExecuteInTransactionAsync` are restored). A stale instance saved again could then match a concurrent winner's version and overwrite it (without a winner it fails closed). `UserService` reloads the user for every mutator, so Identity is not exposed; a proper fix (bump the version only after commit) is a separate row. (7) `SetPasswordAsync`, `SetEmailAsync` and `SetPhoneNumberAsync` void the user's live reset tokens in their own statement before the checked save, so a call that answers `Conflict` leaves the user row unchanged but the reset links already spent; the user requests a new link. After a `Conflict` the EF unit of work detaches the losing entries, so reloading in the same scope reads the current row. See [MIGRATION.md](MIGRATION.md).

## [0.55.0] - 2026-11-06

### Fixed

- **`Themia.Modules.Identity`: erasure now voids live reset/invite links (follow-up to coord #0195).** `IIdentityAnonymiser` nulled the password hash but announced only `UserMutation.Anonymised`, so an observer that voids outstanding links on the password mutation never ran and a reset link stayed redeemable against the erased row for the rest of its TTL. Erasure now announces `UserMutation.Password | UserMutation.Anonymised` to `IUserLifecycleHooks.OnUserMutatedAsync` and to every `IIdentityEventObserver`. A consumer that matches the value exactly (`== UserMutation.Anonymised`, or a `switch` on it) no longer matches; test with `HasFlag`. See MIGRATION.md. Two hardening changes ship with it: `SetPasswordAsync`, `SetActiveAsync`, `SetEmailAsync` and `SetPhoneNumberAsync` now answer `UserNotFound` for an erased user instead of writing onto the tombstone, and `OnUserMutatedAsync` observers now run before the lifecycle hook (a hook that throws after commit used to skip them; observers swallow their own failures, a hook's still propagates).
  **Known residual (own row, planned):** a mutator that loaded the user before erasure committed and saves after it writes the stale row back, restoring personal data, the active flag or a password hash onto the tombstone, because `User` has no concurrency token. The fix is a schema change and ships separately.
- **`Themia.Modules.Identity`: a password, email or phone change now voids the user's live password-reset tokens (coord #0198).** `IUserTokenService` reset tokens (`identity.user_tokens`) survived `SetPasswordAsync`, so an old reset mail could set the password again until it expired. `UserService` now consumes every unconsumed, unexpired `PasswordReset` token of that user, and only that user and purpose, before it writes the change: a failure leaves the old value and no live link, and the reset flow (consume the presented link, then `SetPasswordAsync`) still works while killing its sibling links. It needs no app wiring, unlike a call from an observer after commit. `UserService` has a new constructor taking the token repository; DI picks it, and the constructors that omit it keep their old behaviour (no voiding). `EmailConfirm`, `PhoneConfirm`, `TwoFactor` and `SecondFactorTicket` tokens are untouched.

## [0.54.0] - 2026-11-05

### Added

- **`Themia.ETax`: abbreviated tax invoice as a snapshot form (coord #0196).** `TaxDocumentSnapshot.Form` (`TaxDocumentForm.Full` | `Abbreviated`) on a `TaxInvoiceReceipt`. `Full` is the default and is omitted from the stored JSON, so a full snapshot keeps its bytes and hash; `Abbreviated` is written as `"form":"Abbreviated"` and is refused on a credit or debit note. An abbreviated document renders with a dedicated single-sheet template under whatever template version it records: the title is exactly `ใบกำกับภาษีอย่างย่อ`, the buyer block is not printed (the snapshot still needs a buyer, so a placeholder name keeps a later credit note valid), and there is no payment or withholding row. `ITaxDocumentNumberSource.NextNumberForFormAsync(tx, sellerId, kind, form, issueDate, ct)` is a new default interface method that `TaxDocumentService` now calls; its default delegates to `NextNumberAsync`, so an existing source keeps working and an abbreviated document shares the full series until the source overrides it.

## [0.53.0] - 2026-11-05

### Added

- **`Themia.Challenges`: `IChallengeService.InvalidateLiveAsync(ChallengeScope, ct)` (coord #0195).** Voids every live challenge of exactly one scope (key, purpose and tenant; a platform scope is a different scope from any tenant's), numeric and opaque-token alike, in one statement, and returns how many it voided (0 when none; a second call returns 0). It is not an attempt and charges no rate-limit window, and it needs no dialect or schema change: it runs the existing `InvalidateLiveForScopeSql`, with the same classified deadlock retry as the other autocommit statements. While the scope has no newer link, a voided challenge answers `Consumed` through `VerifyAsync` and `PeekAsync`; once a newer link has been issued, the old secret is treated as a wrong guess and charged to the newer link. Through `VerifyByTokenAsync` it answers `NotFound`. Use it when something else invalidates outstanding links, a password change being the usual case; `InvalidateSiblingsOnVerify` only voids siblings when one is redeemed. It throws for a purpose that was never configured. The caller's token cancels it, and a failure is the caller's to handle: from an `IIdentityEventObserver` pass `CancellationToken.None`, because the observer dispatcher swallows every exception, a cancelled request token included, so the caller never sees the failure. A link whose issuance has not committed when the statement runs may stay live, and a link redeemed just before the call can still complete its own action.

### Changed

- **(breaking) `IChallengeService` has a new member.** Anything that implements the interface (a fake or a wrapper in a test or an app) stops compiling until it adds `InvalidateLiveAsync`; `ChallengeService` is the only implementation in Themia.

## [0.52.0] - 2026-11-04

### Added

- **`Themia.Modules.Identity`: `IOtpLoginFlow.VerifyAsync(challengeId, code, SessionRequest session, ct)` (coord #0191).** The one-time-code login with every check and hook of the plain overload (the one-time-code login switch, `OnBeforeLogin`, active, lockout, tenant, the confirmed-phone binding on the Themia user, `OnLoginSucceeded`, observers), minted on an app channel like `IAuthTokenIssuer.StartSessionAsync`: `OnSessionIssuedAsync` carries the channel and the access token carries `sid`. An app that checked the code itself with `IOtpChallengeService` and then called the issuer skipped all of those; this overload is the supported way. The session is checked before the code is read (null, a bad channel, or non-empty `AppClaims`, which this overload does not support, throw and spend nothing); `ExpectedTenant` must equal the challenge's tenant, decided before any hook or the policy (a mismatch is `InvalidCredentials`, so a wrong tenant can never earn a ticket). A user who owes a second factor gets a ticket, and `ISecondFactorCompletion.CompleteAsync` finishes it on the same channel (`OnLoginSucceeded` and `OnSessionIssued` once each); `IAuthTokenIssuer.CompleteSessionAsync` refuses and burns that ticket. The new overload takes its `CancellationToken` with a default like the plain one; the optional-parameter analyzers RS0026/RS0027 are suppressed on the two overloads with a comment, since they differ by a required `SessionRequest`.

### Changed

- **`AuthenticationFlow` observers get a grace after a client abort (coord #0193).** Once a refresh outcome is
  decided (`ReuseDetected`, `Invalid`, replay inside the grace, success, a hook deny after the rotation), and for
  login and logout events, the `IIdentityEventObserver` event is raised on a token that is signalled 10 seconds
  after the abort (per observer, never on a live request) instead of at it. The reuse owner lookup falls back to no
  owner rather than skipping the event. Family revocation after a detected reuse is no longer cancellable by the
  caller (it has no timeout of its own beyond the provider's), and an abort during the post-rotation ciphertext
  cleanup no longer turns a committed rotation into an exception. Not guaranteed: an abort during the login-succeeded
  hook and token issue (no login was decided), a refresh's principal factory or hook past the grace, or the rotation
  commit can still skip the event. Events raised by other classes (external login, user mutations) are unchanged.
- **Identity: a client abort no longer skips what records a decided outcome.** `AuthenticationFlow.LogoutAsync` runs the revoke (reads
  included), the owner lookup, the logout hook and the event on a token that follows the caller's only 10 seconds after an abort, so a
  disconnect during a logout neither leaves the session valid nor drops the audit row; an owner lookup that fails or is cancelled raises
  the event without an owner instead of throwing. The login-failed hook and its event, in `AuthenticationFlow`, `OtpLoginFlow` and
  `SecondFactorCompletion`, get the same grace, and `OtpLoginFlow` and `SecondFactorCompletion` raise their observer events on it.
  `RefreshTokenService.RevokeAsync` (all sessions), `RevokeAllForUserAsync` and `RevokeAllForUserExceptAsync` no longer take the caller's
  token for their UPDATEs. The failure state written for a wrong password (`UserService.VerifyPasswordAsync`) or a wrong one-time code, and
  the lockout event (whose observers then receive `CancellationToken.None`, so no 10 second bound), are no longer cancellable by the caller. A refresh reuse event is raised in the token owner's tenant scope, like the
  other refresh events. The pinned test `Logout_still_revokes_when_owner_resolution_is_cancelled` now asserts that the logout is still
  revoked and reported, and the event raised without an owner, instead of an `OperationCanceledException`.
- **(breaking) `IOtpLoginFlow` has a new member.** Anything that implements the interface (a fake or a wrapper in a test or an app) stops compiling until it adds `VerifyAsync(Guid, string, SessionRequest, CancellationToken)`; `OtpLoginFlow` is the only implementation in Themia. For a one-time-code second-factor ticket made through the channel overload, `SecondFactorContext.Provider` and `SecondFactorCompletionResult.Provider` are now the channel (they were null for `SecondFactorMethod.Otp`); a policy that reads `Provider` must check `Method` too. A ticket in flight when an app rolls back to an older build completes without the channel label (tickets live 5 to 15 minutes); accepted.
- **`Themia.Challenges`: `PurposeOptions.InvalidateSiblingsOnVerify` (coord #0192).** Off by default, which is today's behaviour. With `MaxLiveChallenges` above 1 a resent link does not void the earlier one, so after one link is redeemed (a password reset, say) an older mail stays redeemable until it expires and can change the password again. Turn the option on for single-use link purposes (password reset, invitation, e-mail verification): a successful `VerifyAsync` or `VerifyByTokenAsync` then voids every other live challenge of the same purpose, key and tenant, in the same transaction as the consume. Two sibling links redeemed at the same moment give exactly one `Verified`; the other answers `Consumed` (a deadlock between them is reported the same way, so the user requests a new link). A peek, a wrong code and a resend void nothing. Through `VerifyByTokenAsync` a voided link is no longer live, so it answers `NotFound`. With the option on, a mail scanner or link preview that fetches a link through `VerifyByTokenAsync` also voids the user's newer links; redeem by POST. A sibling that expires within the duration of one request can dodge the void, so two `Verified` are possible at that instant. Who sets it: Propertiezy, on its password-reset and invite purposes (`Program.cs`); ezy-assets (`MaxLiveChallenges` is 1 everywhere) and opsezy (no purpose options) do not need it.
- **`IChallengeDialect.IsDeadlock(DbException)`**, a default interface member that returns `false`, implemented by the PostgreSQL (`40P01`, `40001`), MySQL (`1213`) and SQL Server (`1205`) dialects. A custom dialect that does not override it gets no deadlock handling and every error propagates, as before.
- **`Themia.Challenges.MySql`: the connection no longer retries a single command that belongs to a transaction.** InnoDB rolls the whole transaction back on a deadlock, so re-running only the failed statement continued a transaction that no longer existed. `IssueAsync` now re-runs its whole supersede-and-insert transaction (up to 30 attempts, jittered backoff, no second charge of the rate-limit counters) when the dialect classifies the failure as a deadlock; this also closes a latent case where a deadlock on the insert could leave the old challenge live beside the new one under `MaxLiveChallenges` 1. The rate-limit counter increment (`IncrementWindowSql`, one autocommit batch: an idempotent seed insert that may commit on its own, then the counting update) is re-run the same way, and counts once because only the update that lost the deadlock is rolled back (on MySQL the connection already retries it, so this applies once that bound is exhausted): on SQL Server a 64-way burst on one key could fail with error 1205 there (the `ConcurrentIssues_ForTheSameKey_ShouldNotLoseACount` test failed 2 runs in 5 once more tests ran beside it), and a double-tapped "send code" could throw to the user. Neither retry runs inside an ambient `System.Transactions` transaction, which the deadlock already doomed. Statements outside a transaction on MySQL are retried exactly as before.

### Fixed

- **`IUserService.VerifyPasswordAsync`: the access failure counter is now atomic.** Charging a wrong guess, locking at the
  threshold and clearing the state on success are now compare-and-set updates against the failure state each guess read,
  instead of a read-modify-write of the whole user row. A right guess is checked against the state it read too, so it is
  refused when the account locked while it was being judged. A locked or inactive account still answers without hash work,
  and a successful sign-in now writes the user row once, even when nothing changed. No API, schema or option changes.
- **`Themia.Challenges`: the `MaxAttempts` bound now holds under parallel guesses.** The attempt counter was incremented
  without a bound and a correct guess could consume a row after concurrent guesses had spent its budget, so guesses sent at
  the same moment were answered beyond the cap. `RecordAttemptSql` and `ConsumeSql` now carry `attempts < @MaxAttempts`, and
  a guess refused by the budget is answered `AttemptsExhausted` (or `Consumed`/`NotFound` when the row is gone). **A custom
  `IChallengeDialect` must add the same condition and accept the `@MaxAttempts` parameter** to get the bound; without it the
  dialect keeps the old, unbounded behaviour. The bound applies to `VerifyAsync` and `VerifyByTokenAsync`; a correct
  `PeekAsync` is still neither charged nor consuming (documented on `IChallengeService.PeekAsync`).

## [0.51.0] - 2026-11-01

### Added

- **`Themia.Conversations`: retention sweep, legal hold and per-person erasure.** `IConversationRetention.SweepAsync(tenantId, SweepOptions)` marks closed conversations past `retention_until` as `Expired` (one set-based `UPDATE`) and purges expired ones in batches, returning a `SweepResult` (`SweepOutcome` `Completed`, `HoldPortMissing`; counts of expired, purged, held and failed). A purge asks `ILegalHoldPort` just before it claims the conversation (`Expired` to `Purging`), deletes the attachment files outside any transaction, then in one transaction writes the tombstone, deletes the children and the conversation (which frees the subject key) and raises a lifecycle event. A failed file or database step leaves `Purging`; the next sweep resumes it and asks the hold port again. Conversations that fail or are held do not use up the batch. `PlaceHoldAsync` and `ReleaseHoldAsync` (`HoldOutcome`, `HoldResult`) put a conversation on and off `LegalHold`; a `Purging` conversation answers `PurgeInProgress`.
- **`IConversationDataSubject.ErasePersonAsync(actor, tenantId, PersonRef)`** erases one person (`PersonRef.ForMember`, `ForPartner`, `ForGuest`) across a tenant's conversations: their attachment files are deleted first, then per conversation, under the conversation row lock, their attachment rows and guest sessions are deleted, their messages redacted and the participant anonymised. Sequence numbers and the other participants are untouched; a second call is a no-op. Conversations under hold or being purged are deferred and listed in the `ErasureResult` (`ErasureOutcome` `Erased`, `PartiallyErased`, `Deferred`, `Refused`, `Invalid`); a file that cannot be deleted lists the conversation as failed with its rows untouched. There is no request queue in the package: the app calls again after a hold lifts.
- **`IConversationLifecycleSink`** (default no-op) receives `Purged`, `ParticipantErased`, `HoldPlaced` and `HoldReleased` inside the transaction of the change, with ids and counts only. A sink that throws rolls the change back. `ConversationEvent` is unchanged.
- **`ILegalHoldPort`** has no default. Without one, or with `ConversationOptions.NoLegalHoldPort` set, the sweep marks `Expired` but purges nothing and answers `HoldPortMissing`. A port that throws counts as held-or-unknown.
- **`Themia.Conversations`: `IConversationOversight`**, staff reading a conversation they are not a participant of (`ReadAsync(actor, tenantId, conversationId, afterSeq, limit)` returning an `OversightPage` with an `OversightReadOutcome` `Listed`, `Refused`, `AuditPortMissing`, `AuditFailed`). It needs the new policy action `ConversationAction.OversightRead` and a `Member` actor with a user reference (partner, guest and system actors are refused in the package). It does not join the reader or move a read marker. **Every read is audited or nothing is returned**: `IConversationReadAudit.RecordAsync(connection, transaction, OversightRead, ...)` has no default and runs in the read transaction; the page is returned only after the commit. The entry carries ids, the reader's kind and user reference, a count and the read time, never text. Deduplication and audit retention belong to the app's port.
- `Themia.Conversations` now references `Themia.Storage` (`IStorageProvider.DeleteAsync` for attachment files).

### Changed

- **(breaking) New enum members:** `ConversationRetentionState.Purging = 3`, and `ConversationAction.Hold = 8`, `ReleaseHold = 9`, `Erase = 10`, `OversightRead = 11`. A policy that allows by an exhaustive `switch` needs the new cases (the default policy still denies everything). `Erase` is tenant-wide: the target's `ConversationId` is `null`.
- Predicates that read `retention_state <> 2` are now `IN (0, 1)`, so a `Purging` conversation cannot be reopened or joined; `OpenAsync` answers `PendingPurge` for it. No migration: `retention_state` is a smallint.
- **`PostAsync` re-checks that the participant has not left** under the counter lock. A post that resolved its participant and then waited while an erasure committed used to leave an unredacted message behind; it now answers `Refused` and rolls the counter bump back. The same applies to a participant who left in the meantime.
- **`MySqlConversationDialect` pins `UseAffectedRows=false`** on its connections (affected-row counts decide the claim and erase steps and must count matched rows). A test pins it.

### Needs a human look

- The oversight read shows message bodies as they are shown to a member participant (through the masker, unmasked by default). Allow `OversightRead` narrowly in your policy. Your `IConversationReadAudit` must let failures propagate: a port that catches its own SQL error and carries on can leave the transaction aborted (PostgreSQL); the read then answers `AuditFailed` and returns nothing. It must be safe for concurrent use. The state check and the page select are not locked together, so a purge that claims the room in between can leave a partial page (audited with its count).
- Purge and erasure delete files outside the transaction. A hold that lands after the files were deleted but before the database transaction defers the conversation with its files already gone; a hold placed between the port's answer and the claim is not seen. Do not run two sweeps of one tenant at the same time.
- Erasure and purge delete personal data for good. Decide `Hold`, `ReleaseHold`, `Erase` and `OversightRead` in your policy before you wire them, and check what your `ILegalHoldPort` treats as held.

## [0.50.0] - 2026-10-31

### Added

- **`Themia.Modules.Identity`: `IIdentityAnonymiser`**, the GDPR/PDPA erasure of a user that keeps the row. `AnonymiseAsync(userId)` returns an `AnonymiseResult` (`AnonymiseOutcome` `Anonymised`, `AlreadyAnonymised`, `NotFound`, `Refused`). It blanks the e-mail, phone, names and credentials to a tombstone (`anonymised-{id:N}`), deactivates the user, rotates the security stamp, and deletes the user's claims, external logins, user tokens, refresh sessions and one-time codes (including codes for the old phone number). The row stays so foreign keys held by app tables still resolve. Calling it again reports `AlreadyAnonymised`. The new hook `IUserLifecycleHooks.OnBeforeAnonymiseAsync` can veto it (asked once; a veto is `Refused` with the hook's reason and code), and `UserMutation.Anonymised = 512` is raised for observers. App-owned data (profiles, documents) is yours to erase.

### Changed

- **Refresh sessions now follow the security stamp.** `identity.refresh_tokens` gets a nullable `security_stamp` column (migration `202610310002`, PostgreSQL and SQL Server) that records the user's stamp when a session is issued. Renewing a session whose stamp no longer matches the user's revokes its family and returns `Invalid` (a replay inside the refresh grace after a stamp change is `Invalid` too, not `ReuseDetected`, so it does not raise the theft path). In practice:
  - A password reset (`SetPasswordAsync`) or a change of active state (`SetActiveAsync`, deactivation or reactivation) ends every older refresh session of the user. Before, those sessions kept refreshing.
  - Role and claim edits (`RoleService.ChangeMembershipAsync`, `ClaimService.ChangeAsync`) rebind the affected users' live sessions to the new stamp, so nobody is logged out by them; the next access token carries the new roles and claims as before.
  - `ISessionRevoker.RevokeAllForUserExceptAsync` rebinds the kept session to the user's current stamp. Change a password with `SetPasswordAsync` first and `RevokeAllForUserExceptAsync` (with the caller's `sid`) after it; in the other order the kept session ends at its next refresh.
  - A password rehash at login (`NeedsRehash`) no longer rotates the security stamp: the password did not change, so other devices stay signed in.
  - The stamp swap is conditional on the previous stamp and the rebind is one set-based `UPDATE` bound to the stamp actually swapped from. A swap that loses a race swaps again from the current stamp (up to three times, then the rotation is forced and nothing is rebound).
  - `IsSessionLiveAsync` (and so `IAuthTokenIssuer.RenewSessionAsync`) also requires the stamp to match.
- **`RoleService` and `ClaimService` have a new constructor overload** that takes `IRepository<RefreshToken, Guid>? refreshTokens`; the existing constructors are kept and do not rebind sessions. Containers using the default registration pick the new one. A hand-built `RoleService`/`ClaimService` should be given the repository, or its role and claim edits will end the affected sessions at their next refresh (the safe direction).
- **(breaking) New enum member** `UserMutation.Anonymised`. It is a `[Flags]` value (512): code that treats `UserMutation` as a closed set, or an exhaustive `switch` without a discard, needs a case for it.
- **New migration `202610310002`** adds one nullable column and backfills every refresh row that is not revoked with its user's current stamp. Rows from before the migration are bound at the backfill; a session issued by an older node during a rolling deploy has `NULL` and is accepted once, then bound when it next rotates.

### Needs a human look

- The anonymiser deletes credentials and sessions and blanks identifying columns for good: check what your `OnBeforeAnonymiseAsync` hook refuses (a user who owns open invoices, the last admin of a tenant) and erase your own tables around it.
- Stamp binding changes who stays signed in after a password reset or reactivation. Apps that call `RevokeAllForUserAsync` after a reset keep working; apps that relied on sessions surviving a reset do not. A change-password handler must write the new password, then call `RevokeAllForUserExceptAsync`.
- The backfill is one `UPDATE` over the unrevoked rows of `identity.refresh_tokens`; on a very large table run it in a quiet window.

## [0.49.0] - 2026-10-31

### Added

- **`Themia.Modules.Identity` / `.AspNetCore`: second factor for staff (coord #0185).** `ISecondFactorPolicy` is asked after the primary check succeeds and before anything is issued, in all three Themia login flows (password, one-time code, external). The default policy asks nobody. A login that owes a factor returns `LoginOutcome.SecondFactorRequired` / `ExternalLoginOutcome.SecondFactorRequired` with a `PendingSecondFactor` (user, stage `Verify`|`Enrol`, single-use ticket, expiry): nothing is issued and it is not counted as a failed login. `ISecondFactorCompletion.CompleteAsync(ticket, expectedUserId, expectedStage)` finishes the login after the app's own verify/enrol, repeating the original gates in the ticket's tenant scope. Tickets are an ASP.NET Core data-protection payload plus a single-use `TokenPurpose.SecondFactorTicket` user token (Verify 5 min, Enrol 15 min). Persist the data-protection keys in production. See the Identity README.
- **`Themia.Modules.Identity`: `IAuthTokenIssuer` (coord #0186)**, the guarded way for an app to mint a session outside the Themia flows: `StartSessionAsync`, `CompleteSessionAsync` (the only completion path for an app-channel ticket) and `RenewSessionAsync` (access token only; the session must be a live family of this user and tenant, via the new `IRefreshTokenService.IsSessionLiveAsync`, a default interface method that answers false). It reloads the user, checks active/lockout/tenant, asks the policy with `SecondFactorMethod.Custom`, sets `sid`, refuses reserved app claim types, and revokes the refresh row if the access token cannot be issued. `IIdentityEventObserver.OnSessionIssuedAsync`.
- **`Themia.Modules.Identity`: refresh reuse grace (coord #0188).** `IdentityModuleOptions.RefreshReuseGrace` (default off, at most 2 minutes). Within the grace, presenting a just-rotated refresh token again returns the same successor instead of revoking the family (`RefreshOutcome.ReplayedWithinGrace`; `IIdentityEventObserver.OnRefreshReplayedAsync`); the request that loses the rotation race gets it too. A replay after the grace, after the successor has rotated again, or for a revoked/expired family still revokes it. The successor is stored sealed (AES-GCM under a key derived from the rotated token's own raw value, so there is no server secret) in the new nullable column `identity.refresh_tokens.successor_ciphertext` (migration `202610310001`, PostgreSQL and SQL Server like all Identity migrations). Inside the window a captured token and the user's own token yield the same successor; keep it to seconds.

### Changed

- **(breaking) New enum members:** `LoginOutcome.SecondFactorRequired`, `ExternalLoginOutcome.SecondFactorRequired`, `SecondFactorMethod.Custom` and `RefreshOutcome.ReplayedWithinGrace`. An exhaustive `switch` without a discard stops compiling until it handles them; `LoginResult.Succeeded` and `RefreshValidationResult.TryGetSuccess` keep their meaning (a replay inside the grace is a success). The sources of the consuming apps were checked: none switches on these enums.
- **`IUserTokenService.ConsumeAsync` is now one conditional `UPDATE`** (`... WHERE consumed_at IS NULL AND expires_at > now`, decided on the affected-row count) for **every** purpose: password reset, e-mail and phone confirmation, two-factor and the new second-factor ticket. Before, two parallel consumes could both succeed. An expired token that loses the race reports `Expired`, a consumed one `AlreadyConsumed`.

- **Signatures first shipped here:** `ISecondFactorCompletion.CompleteAsync(ticket, expectedUserId, expectedStage)` and `IAuthTokenIssuer.CompleteSessionAsync(userId, ticket, expectedStage, request)` take the user and stage the app verified, and refuse and burn a ticket that is not for exactly that user and stage. They are new in this release, so no released caller changes.

### Fixed

- A just-rotated refresh token raced by a parallel request no longer revokes the user's whole family when the grace is on (see above).

### Needs a human look

- The second-factor seam and `IAuthTokenIssuer` decide who gets a session: review the policy you register (key it on user, role or tenant, never on the free channel label), call `CompleteAsync`/`CompleteSessionAsync` only after your own factor check and pass the user and stage you verified, and revoke existing sessions (`RevokeAllForUserAsync`) when a policy starts to cover a user.
- Code that mints sessions with `IRefreshTokenService`/`IAccessTokenService` directly bypasses the seam: move it to `IAuthTokenIssuer` or call the policy yourself.
- The atomic consume changes `IUserTokenService.ConsumeAsync` for all purposes.
- New migration `202610310001` (one nullable column). A deployment that never enables the grace leaves it empty.

## [0.48.0] - 2026-10-31

### Added

- **`Themia.Storage.Configuration`:** `AddThemiaStorageFromConfiguration` now wraps the public S3/R2 slot with `PurgingStorageProvider` when an `ICdnPurger` is registered (`AddThemiaStorageCloudflarePurge`, in any registration order), so deleting a `public/` key purges its public URL; private keys are never purged and a Local public slot is not wrapped. Do not wrap the public slot yourself when you use the binding. It also registers the `LocalUrlSigner` that `MapThemiaLocalStorage` verifies with, built from `Storage:Local:SigningKey` (`TryAdd`: a signer you register yourself is kept; one built from a different key makes every presigned link 403).

### Changed

- **`Themia.Storage.Configuration`:** `Storage:Local:SigningKey` must be at least 32 characters; a shorter value stops the host at start (the message names the key, never the value).

### Needs a human look

- `LocalUrlSigner` registration: it verifies presigned download/upload tokens for private files. Confirm that every app mapping `MapThemiaLocalStorage` uses the same `Storage:Local:SigningKey` as its provider, and drop an app-side signer registration built from another key.

## [0.47.0] - 2026-10-30

### Added

- **`Themia.Conversations` (+ `.PostgreSql`, `.MySql`, `.SqlServer`):** the schema and types of the per-object conversations package, first part (coord #0182; design in `docs/superpowers/specs/`). One migration creates the whole schema (conversations, participants, messages, attachments, guest sessions, events, tombstones) with the tenant bound into every key (children reference their parent on `(tenant_id, conversation_id, ...)`), a byte-exact collation on the compared string columns on MySQL and SQL Server, one participant per person per conversation, and a SQL Server clustering on `(conversation_id, seq)`. Also `ConversationOptions` (caps and retention, 180 days default pending counsel review), `IConversationAccessPolicy` with a default that denies everything, and `AddThemiaConversations` / `AddThemiaConversations<Engine>`. **No store yet:** nothing posts or reads a message in this release; the store, guests, retention and the ASP.NET Core endpoints follow.
- **`Themia.Conversations`: the store** (second part). `IConversationService` with `OpenAsync` (`Opened | Reopened | PendingPurge | Refused`), `JoinAsync`, `PostAsync` (`Posted | Duplicate | Closed | InvalidMessage | Refused`; dense `Seq` under concurrent posters, idempotent on the client message id), `ListAsync`, `MarkReadAsync` (monotonic, clamped to the last message) and `CloseAsync` (idempotent, retention date per subject type); `IConversationEventSink` with a default sink that writes the event row in the post transaction. Every call takes the `Actor`; the participant is resolved inside the transaction. `IConversationDialect` gains `IsDeadlock`, `LimitClause` and `IncrementLastSeqAsync` (implemented by the three engine packages). `ConversationAction.Join` added. Tested on real PostgreSQL 16, MySQL 8.4 and SQL Server 2022.
- **`Themia.Conversations`: guests** (third part; adds a `Themia.Challenges` dependency). `IConversationGuests.InviteAsync` (`Invited | Reinvited | Invalid | Refused | LimitReached | RateLimited`) adds a guest by e-mail, E.164 phone or LINE id (HMAC-SHA256 under a versioned pepper; `MaxGuestsPerConversation`) and issues a one-time link token through `Themia.Challenges` (purpose `conversation-guest`, register it with `ChallengeOptions.ConfigureConversationGuestPurpose`). `IGuestAccess.ExchangeAsync` turns the token into a guest session (default 7 days, `SessionLifetime`); a guest actor is built with `ConversationActor.ForGuest(GuestSessionKey)` and the store re-proves the session by its key hash inside every call. Read-time masking through `IConversationMasker` (default regex) hides contact details and shows staff by role label to guests, and hides the body if the masker fails. `AddThemiaConversationGuests` fails the host at start when the challenge purpose is missing. **Changed (unreleased API of the store part):** `ConversationActor.ParticipantId` is replaced by `GuestSession`; `ConversationMessage` gains `SenderLabel`.

## [0.46.0] - 2026-10-30

### Added

- **`Themia.Payments` / `Themia.Payments.TwoCTwoP`:** `Charge.PaidChannel` (nullable string) carries the provider's own codes behind `PaidMethod`, for logging and reconciliation; the 2C2P gateway fills it from the inquiry as `paymentScheme=MA channelCode=VI agentCode=OCBC` (absent parts left out; a value that is not a short alphanumeric code is dropped so it cannot forge a log line). An app can now see which codes left `PaidMethod` null. Never branch on it. Not verified against the 2C2P sandbox.
- `Themia.Storage.Configuration`: `AddThemiaStorageFromConfiguration(configuration)` reads one documented `Storage`
  key set and registers `IStorageProvider` and `IStorageUrlService`. Private files are always Local: a value that
  would move them (`Storage:Private:Provider=S3`, `Storage:Provider=S3`, a typo) stops the host at start, with no
  escape hatch. The public slot is Local (default) or S3/R2 (`Storage:Public:Provider`), and the S3 side is
  public-only. Unknown keys under `Storage:S3`, `Storage:Local`, `Storage:Public` and `Storage:Private` and keys
  that would be dead configuration are refused. Env names and the key table are in the package README.
- **`Themia.Payments.TwoCTwoP`: `TwoCTwoPRefundNotificationVerifier`** opens 2C2P's asynchronous refund notification (`notifyResponse=` JWS around a JWE): signature checked with the 2C2P certificate before decrypting with the merchant key, pinned algorithms, strict form parsing, a 64 KiB cap, keys loaded once. A `Verified` event (`RefundSucceeded` / `RefundFailed` / `Other`, status mapped like the poll, never succeeded for an unknown status or a `respCode` other than `00`) is a nudge to call `GetRefundsAsync`, not a state to write. New option `RefundNotifyUrl` (https, needs the refund keys, default `null`) sends `notifyURL` in the refund request. Not verified against the 2C2P sandbox: leave `RefundNotifyUrl` unset in production until it is. Registered as itself, so `IPaymentWebhookVerifier` stays the payment webhook's.

### Deprecated
- Storage keys accepted by `AddThemiaStorageFromConfiguration` with a startup warning, removed in the first release after
  every adopting app has switched (announced here):
  `Storage:Provider` (use `Storage:Public:Provider`; `Split` becomes `S3`), `Storage:Local:UploadsDirectory` (use
  `Storage:Local:RootPath`), `Storage:DownloadBaseUrl` (use `Storage:Local:PresignedBaseUrl`).
  `Storage:S3:BucketName` is not accepted at all: it is `Storage:S3:PublicBucketName` now.

### Fixed
- `LocalStorageOptions` (and so `LocalStorageProvider`) refuses a `PublicRootPath` inside `RootPath`'s `blobs` or
  `content-types` directory, and a `RootPath` inside the public root's: either made one file reachable as a private
  and a public key, so the anonymous public route could serve a private object. A deployment that runs such a layout now stops at
  start; move one root.
## [0.45.1] - 2026-10-30

### Fixed

- **`Themia.Payments.TwoCTwoP`:** `Charge.PaidMethod` (0.45.0) read the wrong code list. The payment inquiry documents `paymentScheme` and `channelCode` as values of 2C2P's "Payment Scheme / Process by" list, not of the payment-channel group codes, so a MasterCard (`MA`), JCB, UnionPay, TrueMoney or LINE Pay payment came back `null` and only `VI` worked. The mapping now follows that list's own `Type` column (every Card code is `Card`, every Wallet code `Wallet`), reading `paymentScheme` first, and keeps the group codes as a fallback; mobile banking stays `null` because the documentation does not say what the inquiry returns for it. Not verified against the 2C2P sandbox (coord audit of the adapter against developer.2c2p.com, 2026-10-30).
- **`Themia.Payments.TwoCTwoP` README:** 2C2P does send a refund notification for asynchronous refunds (some 123 payments and wallets; this package does not receive it), refunds are for settled transactions only, and `invoiceNo` is documented as 50 characters with 20 for QR (this package keeps its 20 limit).

## [0.45.0] - 2026-10-29

### Added

- **`Themia.ETax`:** `TaxPaymentMethod` gains `Card`, `MobileBanking` and `Wallet`, printed by new template versions `"6"` (A4 portrait) and `"7"` (A5 landscape), which are `"4"` and `"5"` with a longer payment line; versions `"1"` to `"5"` are unchanged, and issuing a receipt with one of the new methods under them is refused with a `payment.method` validation error instead of printing a receipt that ticks nothing (coord #0181).
- **`Themia.Payments` / `Themia.Payments.TwoCTwoP`:** `Charge.PaidMethod` (nullable `PaymentMethod`) names the method the shopper paid with; the 2C2P gateway fills it from the payment inquiry's `channelCode` / `agentCode` (card, Thai QR PromptPay, Thai wallet QRs; anything else `null`), so card receipts stop saying Transfer (coord #0181). `PaidMethod` can be `null` (not paid yet, `MobileBanking` is not mapped, or an unknown code), so an app must choose its own fallback for the receipt. Not verified against the 2C2P sandbox.

## [0.44.0] - 2026-10-29

### Added

- **`Themia.Payments` / `Themia.Payments.TwoCTwoP`:** `IRefundStatusGateway.GetRefundsAsync` lists a charge's refunds as `RefundRecord`s; the 2C2P gateway implements it through the Payment Maintenance refund status inquiry (`processType` `RS`), since 2C2P sends no refund webhook (coord #0177). `RefundAsync` now also sends its idempotency key as `userDefined1`, which comes back as `RefundRecord.IdempotencyKey` so a caller can match a record to the refund it sent. Not verified against the 2C2P sandbox.

### Security

- **`MySqlConnector`** bumped 2.6.0 to 2.6.2 to clear GHSA-473q-m89c-ghf8 (affects 2.6.0 and below 2.6.1). It reaches adopters through `Themia.Framework.Data.Sequences`, `Themia.ETax.Data`, `Themia.ETax.Withholding.Data` and every `*.MySql` engine package, and failed their Security Scans (coord #0179). No API change.

## [0.43.0] - 2026-10-28

### Fixed

- **`Themia.Storage.S3`:** uploads to Cloudflare R2 failed because the SDK's default checksum trailer was dropped only for `http` endpoints. The checksum is now requested only when the service requires it for every `ServiceUrl`, and an upload to a `ServiceUrl` is sent as one plain body (no aws-chunked streaming signature, payload unsigned over `https`) because R2 rejects `STREAMING-AWS4-HMAC-SHA256-PAYLOAD`; a stream that cannot seek is spooled to an OS-named, delete-on-close temporary file first so Content-Length is known, refused with `InvalidOperationException` above the new `S3StorageOptions.MaxSpooledUploadBytes` (100 MiB default) (coord #0178). Real AWS keeps the SDK defaults.

## [0.42.1] - 2026-10-27

A fix for `Themia.Payments.TwoCTwoP`: `PresentationMode.HostedPage` is honoured for a PromptPay-only charge.

### Fixed

- **`Themia.Payments.TwoCTwoP`:** a PromptPay-only charge with `PresentationMode.HostedPage` returned `NextAction.ShowQr` (and called Do Payment) instead of the hosted-page `Redirect`; it now honours `HostedPage` and calls Do Payment only for the in-page QR. The README also states that a refund is sent once, `RefundId` is `null`, there is no refund webhook, and `refund_outcome_unknown` must not be retried automatically.

## [0.42.0] - 2026-10-27

2C2P refunds and an in-page PromptPay QR for `Themia.Payments.TwoCTwoP` (neither verified against the 2C2P sandbox yet), and a behaviour change to the SMTP attachment allow-list.

### Added

- **2C2P refunds** (`Themia.Payments.TwoCTwoP`): `RefundAsync` now refunds through the Payment Maintenance API (full or partial; XML in a JWE inside a JWS, `RSA-OAEP` + `A256GCM` + `PS256`) when `TwoCTwoPOptions.MerchantPrivateKeyPem` and `ProviderPublicCertificatePem` are set; with neither it still refuses with `refund_not_supported`. A refund is sent once and never retried; an unknown outcome throws `refund_outcome_unknown`. Not yet verified against the 2C2P sandbox. See the package README.
- **2C2P in-page PromptPay QR** (`Themia.Payments.TwoCTwoP`): a charge that allows only `PaymentMethod.QrPromptPay` now calls 2C2P's Do Payment API after the payment token and returns `NextAction.ShowQr` (QR PNG and expiry) instead of `NextAction.Redirect`, so a shopper inside an app (e.g. LINE LIFF) never leaves the page. Charges that allow cards or other methods are unchanged. If Do Payment or the QR image is unavailable or not trusted, the charge still succeeds with the hosted-page `Redirect`. Not yet verified against the 2C2P sandbox. See the package README.

### Changed

- **(breaking)** `SmtpEmailOptions.AllowedAttachmentContentTypes`: a list given in configuration (or added in code) now REPLACES the default instead of adding to it. Empty (the default) still allows `application/pdf` only; once any type is listed, only the listed types are allowed, so `application/pdf` must be listed again if it is still wanted. Before, `application/pdf` could not be removed. See [MIGRATION.md](MIGRATION.md).

## [0.41.0] - 2026-10-25

Email attachments for `Themia.Notifications`.

### Added

- **`Themia.Notifications`: email attachments (`NotificationMessage.Attachments`).** `EmailAttachment(fileName, contentType, content)` is checked on construction (file name non-blank, at most 255 characters, no path separator, quote, control, bidi-override or other format/separator/private-use character, no unpaired surrogate, so no header injection through `Content-Disposition` and no name that displays as something else; content type a plain `type/subtype`; content not empty). `NotificationMessage.Attachments` copies the list and takes at most `NotificationMessage.MaxAttachments` (10). `SmtpEmailSender` writes a `multipart/mixed` message (alongside the `multipart/alternative` part when `PlainTextBody` is set) with base64 parts and an RFC 2231/2047-encoded name for non-ASCII names, and enforces two options, as `ArgumentException` (never retried, nothing written): `SmtpEmailOptions.AllowedAttachmentContentTypes` (default `application/pdf` only) and `SmtpEmailOptions.MaxAttachmentBytes` (default 7 MiB in total, so the base64 message stays under the 10 MB many providers accept). A message without attachments is byte-identical to before. Decorators around `IEmailSender` pass the message through unchanged. Attachment bytes are never logged (`EmailAttachment.ToString()` prints name, type and length only). Direct sends only: the notifications module's outbox stores text columns and does not carry attachments, and `NotificationRequest` has no such property.

## [0.40.0] - 2026-10-25

The seller logo on the paged e-tax templates (versions "4" and "5") becomes a host concern: a document records which logo it was issued with and is always re-rendered with it.

### Added

- **`Themia.ETax`: the seller's logo as a host option for the paged templates ("4" and "5").** `TaxDocumentTemplateOptions.Logo` (setting it with a template version that has no logo slot throws at registration) is the one logo of every seller; an adopter with several sellers or a rebrand registers an `ITaxDocumentLogoSource` instead (`GetCurrentAsync(sellerId)` for new documents, `FindAsync(sellerId, sha256)` for documents already issued). `TaxDocumentLogo.Sha256` is the lowercase hex SHA-256 of the image. `TaxDocumentService` stamps the hash of the logo a document is issued with into `TaxDocumentSnapshot.LogoSha256`, and `TaxDocumentRenderer.RenderForSellerAsync` (used for copies and the ORIGINAL send) prints exactly that image. A document issued without a logo prints no logo box, whatever the host holds later. A missing or different logo throws `TaxDocumentLogoException`, `RenderWithLogoAsync` checks the hash too, and the sender fails such a document at once with `logo_unavailable` instead of retrying. A caller-supplied `LogoSha256` is rejected. The snapshot schema stays 1 and the field is omitted when null, so documents without a logo are byte-identical to before; a document WITH a logo cannot be read by a 0.39 reader (`UnmappedMemberHandling.Disallow`), so an app rollback to 0.39 breaks only those.

## [0.39.0] - 2026-10-25

The receipt / tax invoice and credit / debit note templates (A4 portrait and A5 landscape), the `RTX-6910-000001` number shape for `Themia.ETax` documents, and the second template version of the 50 bis withholding certificate. No new packages and no migration. Two behaviour changes for adopters, both in [MIGRATION.md](MIGRATION.md): a new credit note must carry `TaxNoteReference.ReasonKind` **(breaking)**, and new withholding certificates are issued under template version 2.

### Added

- **`Themia.ETax.Data`** — `TaxDocumentNumberOptions.YearStyle` (`Gregorian`, the default, or `BuddhistEraTwoDigit`): with `Period = Monthly` the
  sequence number source prints `RTX-6910-000001` (the adopter's prefix, Buddhist-era two-digit year, month, counter), one gapless run per
  seller, kind and month, drawn in the issue transaction. The run key stays Gregorian, so switching the style never restarts a run. Default
  output is unchanged. Same shape `Themia.ETax.Withholding.Data` got in #309.
- **`Themia.ETax`** — template versions **4** and **5**: the combined receipt/tax invoice (ใบเสร็จรับเงิน/ใบกำกับภาษี) and the credit note (ใบลดหนี้) in the designer's
  layout, **`"4"` on A4 portrait** (the page for PDFs: content flows from the top with no blank rows) and **`"5"` on A5 landscape** (a small form; the page size is part
  of the version because a document records only its version). Opt-in through `TaxDocumentTemplateOptions.TemplateVersion` (versions 1 to 3 are unchanged and the
  default stays `"1"`). Sarabun embedded, 9 pt base. A page takes lines until it is full (A4: 32 per page for a receipt, 30 for a credit note; A5: 6 and 4), then the document
  continues on a further page with a carried-forward / brought-forward subtotal and a compact header; the type never shrinks, and the pages are `min-height` so
  an overflowing page runs onto another instead of hiding content. Prints seller and buyer name, address, grouped 13-digit tax id and branch, number, date,
  quantity / unit price / amount, VAT shown separately, the total in figures and Thai words, original/copy marking, payment method and date, the receiver
  signature line, and for a credit note the original invoice number and date, original / correct / difference values, VAT on the difference and the five section 82/10
  reasons. New `TaxDocumentRenderer.RenderWithLogoAsync` and `TaxDocumentLogo` (PNG/JPEG up to 256 KB) fill an optional logo slot; with no logo no box is printed.
  A debit note prints in the credit note layout (ใบเพิ่มหนี้, "Debit total") with its reason text. `TaxDocumentTemplates.IsSupported` now accepts `"4"` and `"5"`.
- **`Themia.Pdf`** — `PdfPaperFormat.A5` and `PdfRenderOptions.Landscape` (default `false`): an A5 page, or A5 turned on its side (210 × 148 mm).
  Existing renders are unchanged.
- **`Themia.ETax`** — data for the A5 receipt/tax invoice and credit note, all optional and additive (schema version stays 1): `TaxDocumentLine`
  `Quantity`, `Unit`, `UnitPriceSatang` and, on notes, `OriginalAmountExVatSatang` / `CorrectAmountExVatSatang`; `TaxDocumentSnapshot.Payment`
  (`TaxPayment`: `TaxPaymentMethod` Cash/Transfer and a date, receipts only); `TaxNoteReference.ReasonKind` (`TaxNoteReason`: the five section 82/10
  cases, with stable codes from `TaxNoteReasons.CodeOf`). The validator checks them on new input: **(breaking)** a credit note now **requires** `ReasonKind`, a
  debit note may not carry one, and a `ReasonCode` set beside it must equal its code. New fields are omitted from the stored JSON when null, so an
  already issued snapshot re-serialises to the same bytes and hash (pinned by `SnapshotSchemaStabilityTests`). Callers that issue credit notes must
  now set `ReasonKind`.

### Changed

- **`Themia.ETax.Withholding`** — **(behaviour change)** withholding certificate **template version 2**, closer to the Revenue Department's 50 bis form
  (coord #0164): indented and hanging-indented dividend sub-rows, a dotted write-in line on payer condition (4), tax-id cells drawn as joined
  groups, the income table in its own rounded box, a hanging-indent warning box, italic copy-line captions and the footnote below the frame.
  `WithholdingTemplates.CurrentVersion` is now `"2"`, so **new certificates are issued under version 2**; certificates already issued keep
  rendering byte-identically under version 1 (`IsSupported` accepts `"1"` and `"2"`). Existing tests that pin version 1's markup now name
  version `"1"` explicitly; version 2 has its own golden-hash tests. A custom `IWithholdingCertificateStore` needs no change.

## [0.38.0] - 2026-10-25

A non-consuming check on `Themia.Challenges` (coord #0174). No new packages, no migration, no API removed; the one new member is on `IChallengeService`, see the note under it for adopters who implement that interface themselves.

### Added

- **`Themia.Challenges`** — `IChallengeService.PeekAsync(scope, secret)`: checks a secret exactly as
  `VerifyAsync` does (same lookup, constant-time compare, `VerifyWindow` charge and `MaxAttempts`
  accounting) but never consumes the challenge or extends its expiry, so a caller can inspect the
  principal behind a valid secret (e.g. a password policy) before spending it. `VerifyAsync` stays the
  authorising step. coord #0174.
  - **Adopters who implement `IChallengeService` themselves** (test doubles, wrappers) must add
    `PeekAsync`; mocking frameworks are unaffected.

## [0.37.0] - 2026-10-24

Host-wide switches for the sign-in methods of `Themia.Modules.Identity` (coord #0173). No new packages, no migration, no API removed; every method stays enabled by default, so nothing changes until a host turns one off.

### Added

- `Themia.Modules.Identity`: `LoginMethods` (`[Flags]`: `Password`, `Otp`, `External`) and `IdentityModuleOptions.EnabledLoginMethods`, which defaults to all three and binds from configuration as a list of names, for example `"EnabledLoginMethods": "Password, Otp"`. A method left out refuses exactly like a failed login, with the same response and without touching any account: password login answers the usual 401 and does not run the hooks, the user lookup or the hash; a one-time-code start answers like a phone with no account and sends nothing; a verify fails like a wrong code, so a code issued before the switch cannot be redeemed; external login (every provider together, per-provider switching is not offered) answers the uniform 401, including for a provider name that is not registered. Refresh and logout are never gated, so sessions already issued keep working and can still be ended. The switch is host-wide; there is no per-tenant or per-user control.
- `AuthenticationFlow` and `ExternalAuthenticationFlow` gain a constructor taking `IdentityModuleOptions`. The existing constructors remain and forward default options, so a hand-built instance keeps every method enabled; dependency injection picks the new one.

## [0.36.0] - 2026-10-23

Identity access-token revocation, role levels, non-consuming token validation and session ids for `Themia.Modules.Identity` (coord #0169, #0170, #0171, #0172). No new packages and no API removed. One migration: `AddRoleLevelMigration` adds `identity.roles.level` (default 5, PostgreSQL and SQL Server), so existing roles become `Level5` until the app sets them.

**Heads-up.** Three behaviour changes. (1) `IClaimService.AddUserClaimAsync` / `AddRoleClaimAsync` now refuse reserved claim types, and the principal factory drops stored claims of those types. (2) The role and claim write methods now run in their own transaction, so on the Dapper peer, which does not nest transactions, call them outside an outer transaction or joined connection. (3) `SetActiveAsync`, role assign/remove and claim changes rotate the user's security stamp, which only matters if you turn on `ValidateSecurityStampOnEachRequest`. See [MIGRATION.md](MIGRATION.md).

### Added

- `Themia.Modules.Identity`: opt-in `IdentityModuleOptions.ValidateSecurityStampOnEachRequest` (default `false`) makes the Themia JwtBearer scheme refuse an access token whose security-stamp claim no longer matches the user's stored stamp, or whose user is inactive or deleted. A disable, delete, password change or role change then cuts live access tokens within `SecurityStampCacheDuration` (default 30 s, per-process `IMemoryCache`; `TimeSpan.Zero` disables the cache) instead of at expiry. New `ISecurityStampValidator` / `SecurityStampValidator`. With the option on, tokens minted without the stamp claim are refused, and a login that rehashes the password (cost parameters changed) rotates the stamp once, signing that user's other sessions out. Coord #0170.
- `Themia.Modules.Identity`: shared role levels. `RoleLevel` (`Level1` highest to `Level5`), `Role.Level` (default `Level5`), `IRoleLevelService` (`CreateAsync` with a level, `SetLevelAsync`), `IUserLevelReader.GetLevelAsync` (the highest level among a user's roles, read from the database on every call; `Level5` when none) and the static `RoleLevelPolicy.CanActOn` / `CanGrant`. They sit on new interfaces, so `IRoleService` and `IUserService` implementers are unaffected. New forward-only migration `AddRoleLevelMigration` adds `identity.roles.level smallint NOT NULL DEFAULT 5 CHECK (1..5)` on PostgreSQL and SQL Server; existing roles become `Level5` until the app sets them. Coord #0172.
- `Themia.Modules.Identity`: `IUserTokenValidator.ValidateAsync(purpose, rawToken)` checks a reset/invite/confirm token and returns its owner (`TokenValidationResult`: `Valid`, `NotFound`, `Expired`, `AlreadyConsumed`) without consuming it or touching its expiry, so a password policy that needs the user (for example against their e-mail) can run before `IUserTokenService.ConsumeAsync` spends the link. The value is hashed and matched by exact equality as in consume; the owner is returned only for a valid token whose user resolves in the ambient tenant or as a platform user. On a new interface, so `IUserTokenService` implementers are unaffected. Neither call throttles; rate-limit both at the endpoint. Coord #0171.
- `Themia.Modules.Identity`: a session id. Access tokens minted by the password, one-time-code, external-login and refresh flows now carry a `sid` claim (`SessionClaims.SessionId`) holding the id of the refresh-token family, which stays the same across refresh-token rotation, so it names one sign-in. `SessionClaims.GetSessionId` reads it from `ICurrentUser` or a `ClaimsPrincipal` (`null` for a token minted before this release). New `ISessionRevoker.RevokeAllForUserExceptAsync(userId, keepSessionId)` (implemented by `RefreshTokenService`) revokes the user's active refresh tokens in every other session and returns the count, so a self-service password change can sign out the other devices and keep the caller; it throws, and revokes nothing, when `keepSessionId` is not an active session of that user (blank, malformed, unknown, another user's, revoked or expired), so an app catches it and falls back to revoke-all plus a fresh token pair. On new types, so `IRefreshTokenService` and `ICurrentUser` implementers are unaffected. The access token is now built after the refresh token is issued (it needs the family id). If the stamp check from `ValidateSecurityStampOnEachRequest` is on, a password change also rotates the stamp and ends the caller's access token, so re-issue one in the change-password response. Coord #0169.

### Changed

- `Themia.Modules.Identity`: `IUserService.SetActiveAsync`, `IRoleService.AssignRoleAsync` / `RemoveRoleAsync` and `IClaimService` user-claim and role-claim add/remove now rotate the security stamp (of every holder of the role, for a role claim; in the same transaction as the claim write). A change that alters nothing keeps it. `RoleService` gains a constructor taking `IDataFilterScope`, and `RoleService`, `UserService` and `ClaimService` an optional `IMemoryCache` they evict the user's cached stamp from after the commit, so a rotation in this process is seen at once (other instances wait out `SecurityStampCacheDuration`). The old constructors stay. Cache entries carry `Size = 1`, so a cache with a `SizeLimit` works. These role and claim methods now run in their own transaction (`IUnitOfWork.ExecuteInTransactionAsync`), so on the Dapper peer, which does not nest transactions, call them outside an outer transaction or joined connection; they used to join one. Coord #0170.
- `Themia.Modules.Identity`: claim types Themia sets itself are reserved (`ReservedClaimTypes.IsReserved`: `sid`, `tenant_id` (the claims tenant strategy's default claim type), every `themia:*` claim including the security stamp, tenant and platform markers, the role, name and subject claims in long and short form, and the registered JWT claims). `IClaimService.AddUserClaimAsync` and `AddRoleClaimAsync` now throw `ArgumentException` for one, and `ClaimsPrincipalFactory` drops any stored claim of a reserved type, so rows written earlier can no longer forge or shadow an issued claim (for example a stored `themia:is_platform` or `sid`). Removing a stored reserved claim still works, to clean such rows up. The list is fixed: an app that sets a custom `MultiTenancyOptions.ClaimType` must not store that type as a user or role claim, because only the default `tenant_id` is reserved.

## [0.35.3] - 2026-10-23

Identity lockout policy for `Themia.Modules.Identity` (coord #0168). No new packages, no migration, no API removed; the default lockout behaviour is unchanged.

**Heads-up.** `IUserService.SetPasswordAsync` now also clears the failed-attempt count and any lockout, under every policy including the default.

### Added

- `Themia.Modules.Identity`: `IdentityModuleOptions.LockoutPolicy` (`ResetCountOnLock` default, `KeepCount`, `Progressive`) and `MaxLockoutDuration` (24 h). Until now `AccessFailedCount` was zeroed at lock, so each expired lock gave `MaxFailedAccessAttempts` fresh guesses; `KeepCount` re-locks on the first wrong password after expiry, and `Progressive` also doubles the lock per consecutive lock up to the cap, with no new column or migration (the lock number is derived from the kept `AccessFailedCount`). The default behaves as before (coord #0168). `Progressive` lets someone who knows an account name keep it locked for up to the cap, so it is opt-in. Under `Progressive`, `MaxLockoutDuration` must be at most 365 days (checked at startup).

### Changed

- `Themia.Modules.Identity`: `IUserService.SetPasswordAsync` now also clears `AccessFailedCount` and `LockoutEnd`, so an owner who resets a password is not left locked out by someone else's guesses.

## [0.35.2] - 2026-10-21

Migration-runner fix for `Themia.Data.Migrations`: a dropped lock connection no longer fails a boot or a test run that has applied nothing yet (coord #0167). No new packages, no migration, no API removed; `IMigrationEngineAdapter` gains one member with a default body, so existing adapters keep compiling.

**Heads-up.** `ThemiaMigrations.Run` now retries a transient connection failure up to 3 times (1 s, 2 s, 4 s) before it throws, so a database that is really down fails about 7 s later than before. Set `ThemiaMigrationOptions.LockConnectRetries = 0` to get the old behaviour (see [MIGRATION.md](MIGRATION.md)). An app that wrapped `Run` in its own retry can drop the wrapper.

### Fixed

- `Themia.Data.Migrations`: `ThemiaMigrations.Run` retries opening the migration lock connection, and taking the lock on a session that dropped, when the failure is transient (a socket or stream error, a connect timeout, or, on PostgreSQL, a connection-class server state: SQLSTATE 08xxx, 57P01, 57P03). Nothing has been applied at that point, so the retry is safe; a genuine lock wait timeout and any failure inside a migration still throw at once; so do server errors Npgsql also flags transient (55P03 lock not available, 40001, 40P01, 53300) and a command timeout. `IMigrationEngineAdapter` gained a default `IsTransientFailure` hook for engine-specific classification (the runner no longer trusts `DbException.IsTransient`). Defaults to 3 retries with a 1 s doubling backoff; tune with `ThemiaMigrationOptions.LockConnectRetries` / `LockConnectBackoff`, or set retries to `0` to turn it off. Each retry logs a Warning with the exception type only (coord #0167).

## [0.35.1] - 2026-10-17

Log-hygiene fix for `Themia.Exceptional`: routine log lines no longer carry the caller's IP address or the request's headers, cookies and form. No new packages, no migration, no API removed.

**Heads-up.** Register `ExceptionalSerilogSink` directly on the logger. Behind `Serilog.Sinks.Async` or any batching wrapper it runs on another thread, sees no `HttpContext`, and stores `IpAddress`, `RequestBody` and `RequestContext` empty. A custom sink or enricher that read those three from the log event must read them from the request instead (see [MIGRATION.md](MIGRATION.md)).

### Fixed

- `Themia.Exceptional`: `HttpContextEnricher` no longer puts `IpAddress`, `RequestBody` or `RequestContext` on log events. A host that attaches the enricher to its whole Serilog logger (as the registration docs show) got the caller address and, with `CaptureRequestContext` on, a JSON blob of every request header, cookie, query and form value on every log line of every sink, which breaks a no-PII log policy. `ExceptionalSerilogSink` now reads the three from the current request itself, only while it stores an exception, so the stored `ExceptionEntry` and the dashboard are unchanged and the other sinks never see them. `Url`, `HttpMethod`, `Host` and `StatusCode` are still enriched. The sink gains a constructor taking `IHttpContextAccessor` (the DI registration uses it); the two-argument constructor keeps working but then has no request to read. A custom sink or enricher that read those three properties from the log event must read them from the request instead.

## [0.35.0] - 2026-10-17

Tenant-scope fix for the mounted `refresh`, `logout` and one-time-code endpoints of `Themia.Modules.Identity` (coord #0166). No new packages, no new migration.

**Breaking, for implementers and test doubles.** `IRefreshTokenService.RevokeAsync` now returns `Task<int>` and `IAuthenticationFlow.LogoutAsync` returns `Task<LogoutOutcome>`; the `logout` endpoint answers 401 for an unknown or already-revoked token instead of 204. Change the return type in your own implementations and fakes (see [MIGRATION.md](MIGRATION.md)). `IRefreshTokenService.FindOwnerAsync` is new but has a default implementation (it answers from `ResolveOwnerAsync` with `RefreshTokenOwner.TenantKnown` false), so nothing else needs to change, except that a decorator of `IRefreshTokenService` must forward `FindOwnerAsync` or the owner's tenant is lost and the logout hooks keep the caller's scope. `OtpLoginFlow` and `OtpRecipientResolver` take new constructor arguments, which only matters if you construct them by hand. New opt-in option `IdentityModuleOptions.RejectPhoneNumberHeldInAnotherTenant`; one-time-code login now honours `AllowPlatformLogin`.

### Fixed

- `Themia.Modules.Identity` (coord #0166): under a claims-only tenant strategy the mounted `refresh`, `logout` and `otp/start` / `otp/verify` carry no JWT, so their tenant scope was null and a tenant user's refresh returned Invalid, logout revoked nothing and still answered 204, and an OTP start for a tenant user issued a challenge but sent no code. The refresh-token hash and the OTP challenge id plus code are now the proof. The owner is found without the tenant filter and the rest of the flow (principal factory, hooks, observers, user lookup, token issue) runs in the owner's own tenant scope, which ends with the call. A token or challenge can only ever act as its own user in its own tenant. `RevokeAllForUserAsync(userId)` and the `IUserService` methods stay scoped to the caller, and `RevokeAllForUserAsync` now logs a warning when it revokes nothing because the user is not visible in the caller's scope.
- `IUserLifecycleHooks.OnUserMutatedAsync` and the user-mutation observers now run in the mutated user's own tenant scope (the caller's scope is restored afterwards, even if a hook throws), so a hook that revokes the user's sessions reaches them when a platform admin or an anonymous reset or confirm request mutates a tenant user.
- `OtpRecipientResolver` and `OtpLoginFlow.VerifyAsync` honour `IdentityModuleOptions.AllowPlatformLogin`: with it off a platform user can neither be sent a code nor redeem one (the resolver bypassed the gate that `IUserService.FindBy*` applies).
- A refresh for a deactivated user is refused before the token is rotated (it was only refused afterwards, with the token already consumed).
- Refresh honours `IdentityModuleOptions.AllowPlatformLogin`: with it off, a platform user's refresh token is refused (and not consumed). Sessions opened while the option was on no longer outlive turning it off by the refresh lifetime.
- `LogoutAsync` looks the token owner up once: `FindOwnerAsync` also covers implementations that only know `ResolveOwnerAsync` (its default answers from it with `RefreshTokenOwner.TenantKnown` false), so there is no second fallback lookup.

### Added

- `IdentityModuleOptions.RejectPhoneNumberHeldInAnotherTenant` (default `false`): when on, `SetPhoneNumberAsync` refuses a number an active user in another tenant, or a platform user, already holds, with `UserMutationOutcome.Refused` and refusal code `IdentityModuleOptions.PhoneNumberInAnotherTenantRefusalCode`. Turn it on when you log in by one-time code with no tenant hint: a number active in two tenants is ambiguous and gets no code. New `IOtpRecipientResolver` (default `OtpRecipientResolver`) and `OtpVerifyResult.TenantId`. `OtpLoginFlow` takes the resolver as a constructor argument.
- `LogoutOutcome` (`Revoked`, `NotFound`); `IRefreshTokenService.FindOwnerAsync` / `RefreshTokenOwner(UserId, TenantId, TenantKnown)`; the default implementation answers from `ResolveOwnerAsync` with `TenantKnown` false, so existing implementers compile. The logout hooks and observers run in the token owner's tenant scope when `FindOwnerAsync` reports it, and keep the caller's scope otherwise. A decorator of `IRefreshTokenService` must forward `FindOwnerAsync`.

### Changed

- **(breaking)** `IRefreshTokenService.RevokeAsync` returns `Task<int>` (tokens revoked) and `IAuthenticationFlow.LogoutAsync` returns `Task<LogoutOutcome>`, so a caller can no longer ignore a logout that revoked nothing. The `logout` endpoint answers 204 only when a session was revoked, and 401 (the same generic failure as refresh) for an unknown or already-revoked token. Implementers and test doubles of these two interfaces must change the return type; see [MIGRATION.md](MIGRATION.md).
- **(breaking)** A refresh token presented in another tenant's scope used to be Invalid; it now rotates as its own owner, in the owner's tenant. The old rule made every tenant user's refresh fail whenever the request had no tenant scope.
- OTP challenge ids are now random version-4 GUIDs (122 random bits) instead of time-ordered version-7 ones, because the id now selects a row across tenants. Challenges in flight at upgrade are unaffected.
- The OTP throttles, failure cap and expired-row purge were already keyed on the phone across tenants; the challenge lookup and the guess counter now are too.

## [0.34.0] - 2026-10-17

Passwordless phone-code login for `Themia.Modules.Identity` (coord #0165), opt in; nothing existing changes behaviour. No new packages.

**Heads-up for consumers with exhaustive switches.** `LoginFailureReason` gains two members, `InvalidOtp` (6) and `OtpAttemptsExceeded` (7). A
`switch` over it in an `IAuthenticationHooks.OnLoginFailedAsync` or `IIdentityEventObserver.OnLoginFailedAsync` implementation needs a case
for each, or a default, to stay exhaustive. Neither value is produced unless `AddThemiaIdentityOtpLogin` is called. A new migration also
creates `identity.otp_login_challenges` the next time the Identity migrations run.

### Added

- `Themia.Modules.Identity`: passwordless phone-code login (coord #0165). `IOtpLoginFlow.StartAsync` sends a numeric one-time code to
  a confirmed phone through the application's `IOtpCodeSender`; `VerifyAsync` exchanges it for the same session and refresh tokens as
  password login (through `IAuthenticationHooks`, `IIdentityEventObserver` and `IClaimsPrincipalFactory`). Opt in with
  `AddThemiaIdentityOtpLogin` and `MapIdentityOtpEndpoints` (`otp/start`, `otp/verify`). The code is stored as an HMAC under a required
  `OtpLoginOptions.CodeHashKey`. Guesses are counted and the code consumed in one conditional UPDATE, capped per challenge (5) and per
  phone across challenges in a rolling window (10 per hour), so starting a new challenge never resets the cap. An unknown phone gets a
  decoy challenge indistinguishable from a real one. New table `identity.otp_login_challenges` (additive migration,
  PostgreSQL and SQL Server); new `LoginFailureReason.InvalidOtp` and `OtpAttemptsExceeded`. `CodeLength` is 6 to 9. The host app must add a per-IP rate limiter on the
  endpoints, and the options are read once at registration; see the Identity README.

## [0.33.0] - 2026-10-17

First release of the Thai withholding tax certificate (หนังสือรับรองการหักภาษี ณ ที่จ่าย, form 50 ทวิ) packages (coord #0164), and the Thai baht text
and tax document template 2 that `Themia.ETax` gains with them. `Themia.ETax.Withholding`, `Themia.ETax.Withholding.Data` and
`Themia.ETax.Withholding.Testing` are new packages; nothing existing is changed incompatibly.

### Added
- **`Themia.ETax.ThaiBahtText`** (coord #0164 Q15): the amount in Thai words, moved here from the unreleased `Themia.ETax.Withholding` so that
  receipts, tax invoices and credit notes can use it too. New `ThaiBahtTextEtMode` chooses the "เอ็ด" convention: `Always` (default, the previous
  behaviour) or `TensOnly`.
- **Tax document template version 2** (coord #0158 [27]): template 1 plus the amount in Thai words under the totals (the grand total including VAT; the
  credited or debited amount on a credit or debit note). Template 1 is untouched and keeps rendering issued documents byte-identically (its golden
  hashes are unchanged); template 2 has its own golden hashes. Version `"2"` reads a units digit of 1 as "เอ็ด", version `"3"` is `TensOnly` (หนึ่งร้อยหนึ่ง but ยี่สิบเอ็ด; same layout), so the convention is frozen
  with each issued document. Adopters opt in for new documents with `ConfigureThemiaETaxTemplates(o => o.TemplateVersion = "3")`; the default stays `"1"`.
  `TaxDocumentService` gains a constructor taking `TaxDocumentTemplateOptions` (the old constructor remains).
- **`Themia.ETax.Withholding` (new neutral package, `net8.0;net10.0`; coord #0164 Phase 2):**
  `WithholdingCertificateSnapshot` (withholding certificate, form 50 bis) with a deterministic versioned-JSON serializer and
  SHA-256 hash (same storage rules as the tax invoice snapshot), `WithholdingSnapshotValidator` (parties, catalogue
  agreement, payee kind and filing form against the income type, per-row rate recomputation, totals, characters the embedded
  fonts cannot print), `WithholdingMath.Withhold` in satang/basis points rounding up to the satang (ceiling, the Revenue Department's rule:
  10.115, 10.114 and 10.1101 all become 10.12; not the rule of `VatMath`; #0164 [9]), and the structure of the versioned income-type catalogue
  (`IncomeTypeCatalogue` / `IncomeTypeEntry` with an order-independent `ContentHash` for pinning a shipped version).
  **Themia ships no catalogue content and no rates**: the adopter supplies its own `IncomeTypeCatalogue` and passes the rate per payment;
  Themia ships only what the official form fixes, the numbered lines of its income table (`WithholdingFormRow`) and its seven filing forms.
- **`Themia.ETax.Withholding` issue service (PR-C):** `WithholdingCertificateService.IssueAsync` issues in the caller's transaction,
  idempotent by `WithholdingCertificateKey(SourceEventId, Revision)`, numbered through the app's gapless
  `IWithholdingNumberSource`, with the same duplicate / other-payer (`SourceConflict`) / cancel-for-replacement rules as the tax
  invoice service. The snapshot is copied on entry, so what is validated is exactly what is stored. The app implements
  `IWithholdingCertificateStore`; register with `AddThemiaETaxWithholding(catalogue)`. New package
  **`Themia.ETax.Withholding.Testing`** holds the store conformance tests.
- **`Themia.ETax.Withholding` renderer (PR-B):** `WithholdingCertificateRenderer` prints the official 50 bis layout (both copy lines, payer and
  payee blocks with the 13-digit and old 10-digit tax id boxes, the filing-form boxes, the form's income lines, totals, the tax in Thai words,
  funds line, the four payer conditions, signature and issue date, stamp optional, the tax id footnote) on one A4 page, template `"1"` frozen by
  golden hashes, byte-stable on Chromium (`AddThemiaETaxWithholdingRendering`). Render-time markings, never stored: Copy 1, Copy 2, a
  cancelled watermark and "ใบแทน" (replacement copy of a lost certificate, same number). The snapshot follows the form: lines are the typed
  `WithholdingFormRow` (was a number). The tax in words is `TensOnly`: หนึ่งร้อยหนึ่ง but ยี่สิบเอ็ด, fixed by the template version. The snapshot
  follows the form: `WithholdingPartyKind` (the five kinds the form asks for) replaces the two-value payee kind and is also
  recorded for the payer, optional 10-digit `PayerLegacyTaxId` / `PayeeLegacyTaxId`, and one income per form line.
- **Withholding certificate numbers, series, signature and issue date (coord #0164 [12], [13]):** `WithholdingNumberOptions.Shape` chooses one of four
  shapes with a 6-digit running number (`PrefixYearSeq` `WHT-2569-000123` by default, `SeqSlashYear2` `000010/69`, `YearSeq` `2569-000123`, `PrefixYearMonthSeq` `WHT-6910-000001`, the only shape that accepts `Period = Monthly` (any other shape with Monthly fails at startup, because it prints the year only and two months would print the same number); Buddhist-era
  year by default, Gregorian an option). `IssueWithholdingCertificateRequest.Series` (the form's เล่มที่ as a short code, empty by default) gives each
  series its own gapless run per payer and year and is printed as เล่มที่; `IWithholdingNumberSource.NextNumberInSeriesAsync` carries it. The renderer
  accepts an optional `WithholdingSignatureImage` (PNG or JPEG bytes up to 256 KiB) on the signature line, outside the snapshot hash; the SHA-256 of the
  image used at issue is recorded in an immutable column (`signature_sha256`) and a later `RenderStoredAsync` with any other image is refused with a
  `WithholdingSignatureException`, so an old certificate is never re-rendered with a new signature. The tax in words is printed in parentheses and is `TensOnly`: หนึ่งร้อยหนึ่ง but ยี่สิบเอ็ด, fixed by the template version (not an option). The issue date is set by `WithholdingCertificateService` from its `TimeProvider` (Bangkok date),
  never by the caller, and prints as day / Thai month name / Buddhist-era year. (The layout and golden hashes of the not yet released certificate
  template `"1"` were updated accordingly.)
- **`Themia.ETax.Withholding.Data` (new framework package, `net10.0`; PR-D):** the database helpers for the app's withholding certificate table,
  kept out of `Themia.ETax.Data` so tax-invoice-only apps do not pull the withholding package. `WithholdingCertificateGuards` /
  `WithholdingCertificateTableMap` apply the PostgreSQL immutability trigger and same-payer replacement key (an Issued certificate leaves
  Issued only by cancel-with-replacement, Cancelled is final, the replacement is write-once, no delete or truncate) and, with `ApplyIssueKey`,
  a unique index on (source event, revision) so the idempotency key is a database fact. `SequenceWithholdingNumberSource` allocates gapless
  `{prefix}-{year}-{counter}` numbers (default `WHT-2569-000123`; the shape, prefix, series and Gregorian year style are the adopter's options) per payer and year (`AddThemiaETaxWithholdingSequenceNumbers`). Refusal messages come from the shared guards and
  still say "tax document" / "sent".

### Security
- **Updated `MessagePack` to `3.1.9`** (`GHSA-qhrr-8q5h-9q3h`, published 2026-10-15); `Themia.Caching` depends on it. Apps that pinned `3.1.9` themselves in the
  meantime can drop the pin.

## [0.32.0] - 2026-10-15

First release of the Thai tax invoice / e-Tax packages (coord #0158), and the `Themia.Pdf` additions they print through.
`Themia.ETax`, `Themia.ETax.Testing` and `Themia.ETax.Data` are new packages; nothing existing is changed incompatibly.

### Added
- **`Themia.ETax` core** (new neutral package, `net8.0;net10.0`): `TaxDocumentSnapshot` with a deterministic versioned-JSON
  serializer and SHA-256 integrity hash (store as `text`, not `jsonb`), snapshot validator (totals, VAT arithmetic,
  customer-withheld tax, credit/debit note and replacement references), `TaxDocumentKey` idempotency key keyed by the
  triggering event (`SourceEventId` must be globally unique across sellers), `VatMath` in satang/basis points with
  decimal-baht parity vectors, and `ThaiTaxId` (13 digits, optional mod-11 check) / `ThaiBranchCode`.
- **`Themia.ETax` rendering:** `TaxDocumentRenderer` prints a stored snapshot with its pinned template version
  (template `"1"`, frozen by golden-hash tests; a template change ships as a new version). Embedded Sarabun (Thai, basic
  Latin, Latin Extended) with the SIL OFL 1.1 licence in the package; text with a character the fonts cannot print is
  rejected at Issue with a field-path-only error (`TaxDocumentValidationCode.UnsupportedCharacter`); zero-width
  default-ignorables are accepted. Dates print with the Buddhist-era year (`14/10/2569`), computed without any Thai
  culture so renders are byte-stable across hosts. PDFs are printed untagged and their two date fields pinned, so
  re-renders are byte-identical; `TaxDocumentEvidence.Check` is the resend rule (same renderer version, different
  hash: fail loud). Proven on Chromium by `Themia.ETax.IntegrationTests` (`Category=Integration`, nightly
  `integration.yml`; dispatch it by hand before merging a rendering change).
- **`Themia.ETax` issue and send path:** `TaxDocumentService` (issue inside the caller's transaction: duplicate keys answer
  `AlreadyIssued`/`SourceConflict` before any number is taken, credit/debit-note and replacement preconditions, copies,
  requeue) and `TaxDocumentSender` (leased claim, ORIGINAL evidence, a conditional pre-send re-check so a cancelled
  document is never sent as ORIGINAL, `SendTimeout` shorter than the lease with the lease kept after a timeout, exponential
  backoff, Failed after `MaxAttempts`, alert hook). Ports the app implements: `ITaxDocumentStore` (seller-scoped,
  every transition one conditional write), `ITaxDocumentMailer`, `ITaxDocumentNumberSource`,
  `ITaxDocumentFailureHandler`. Register with `AddThemiaETaxDocuments` (scoped).
- **`Themia.ETax.Testing`** (new package): the abstract `TaxDocumentStoreConformanceTests` every `ITaxDocumentStore` must pass
  (inherit it and override `CreateHarnessAsync`; depends on `xunit.extensibility.core` and `xunit.assert` only).
- **`Themia.ETax.Data`** (new package, `net10.0`, PostgreSQL): the required database guards for an app's own tax document
  table, called from its migration: `TaxDocumentGuards.ApplyImmutability` (snapshot, number, kind, date, seller and key can
  never change, including by setting the snapshot to NULL; no delete or truncate on any row, legacy rows included; a Sent
  document can only become Cancelled together with a replacement id; **hardened 2026-10-15:** a Cancelled document never
  changes state again; the replacement id, once set, cannot change (a Cancelled document with none may still gain one, same seller)) and `ApplySameSellerReplacementKey` (deferred composite foreign key). Parametrised
  by table and column names, idempotent so it adopts existing objects, follows `search_path`, and fails the migration if
  the state column cannot hold the configured state values. Also `SequenceTaxDocumentNumberSource`, gapless numbers over
  `ITransactionalSequenceAllocator` inside the issue transaction.
- **`Themia.Pdf`:** `IVersionedPdfRenderer` / `PdfRenderResult` (the PDF plus the version of the browser instance that printed it;
  `IPdfRenderer` is unchanged, so adopters' own test doubles keep compiling) and `PdfRenderOptions.Tagged` (`null` keeps the
  PuppeteerSharp default; a tagged PDF embeds a per-browser id counter and cannot be byte-reproducible).
- **CI:** a `cancel-stale-ci` workflow cancels queued or running CI for pull requests that fall behind `main`.

### Changed
- Bumped `Microsoft.AspNetCore.TestHost` to `8.0.32` (test-only).

### Security
- **Accepted residual of the ETax guards:** the immutability trigger stops application bugs, not someone with DDL rights. A table owner
  or superuser can disable or drop it, and a mailer that ignores its cancellation token can still deliver after `SendTimeout`
  (the lease is kept for that window). Run the application as a database role that does not own the tax document table (see the
  `Themia.ETax.Data` README for the grant shape) and never as a superuser.
- **Further accepted residuals of `ApplyImmutability`:** the trigger stops any state change out of Cancelled and locks `replaced_by` only
  once it is NOT NULL. A document cancelled while unsent (Issued, OriginalPrepared or Failed to Cancelled needs no replacement) can therefore
  still gain a `replaced_by` later (NULL to a value), kept within the same seller by the deferred composite foreign key. Rows without a snapshot
  (legacy, issued before `Themia.ETax`) are guarded against delete only; they stay updatable until they gain a snapshot.

## [0.31.3] - 2026-10-14

### Fixed
- **(breaking)** **Beam Refund Pre-flight Validation & FailureKind Mapping** (`Themia.Payments.Beam`, coord #0160):
  - In `RefundAsync`, inspect the charge's payment method for full refunds as well as partial refunds via `GetByIdWithPaymentMethodAsync`, pre-flight refusing non-refundable methods (`KPLUS`, `SCB_EASY`, `KRUNGSRI_APP`, `BANGKOK_BANK_APP`, `MAKE`, e-wallets) with terminal `FailureKind.Validation` (`refund_method_unsupported`) rather than letting unserviceable refunds fail asynchronously or indefinitely.
  - Behaviour change for adopters: a full refund whose charge has no `paymentMethod.paymentMethodType` in Beam's response (null or omitted) is now failed closed and refused locally with `FailureKind.Validation` (`refund_method_unsupported`) instead of being posted to Beam. See [MIGRATION.md](MIGRATION.md).
  - Map `INSUFFICIENT_BALANCE` (assumed, not confirmed against Beam) to terminal `FailureKind.Validation` so caller retry queues route to staff settlement rather than retrying indefinitely if received.
  - Updated README documentation for `RefundAsync` call counts (reading the payment method for full refunds brings call count to 3 by charge id and 5 by link id).

### Security
- **Pinned `System.Security.Cryptography.Pkcs` to patched versions** (`GHSA-846f-f764-76mx` [High] and `GHSA-2fmv-rv2c-59x7` [Moderate]).
  Mitigates denial-of-service vulnerabilities in `EnvelopedCms`. Transitive pinning (`CentralPackageTransitivePinningEnabled`) promotes `System.Security.Cryptography.Pkcs` to `8.0.2` on `net8.0` and `10.0.13` on `net10.0` for all packages resolving `Microsoft.Data.SqlClient`. The pins can be dropped once upstream dependencies (e.g. `Microsoft.Data.SqlClient`) update their minimum `Pkcs` dependency floors to patched versions.

## [0.31.2] - 2026-10-13

### Added
- **Payment Presentation Mode (Hosted Page Override)** (`Themia.Payments`, `Themia.Payments.Beam`, coord #0161):
  - Added `PresentationMode` enum (`Auto`, `HostedPage`) and `PresentationMode` property to `CreateChargeRequest` (default `Auto`).
  - Validated defined enum values in `CreateChargeRequestValidator` (rejecting undefined values with `presentation_mode_invalid`).
  - `Themia.Payments.Beam` respects `PresentationMode.HostedPage` to always create a hosted payment link (returning `NextAction.Redirect`) even when a single direct-chargeable method (such as `PaymentMethod.QrPromptPay`) is specified.

## [0.31.1] - 2026-10-13

### Added
- **Chromium Launch Timeout Configuration** (`Themia.Pdf`, coord #0157):
  - Expose `ThemiaPdfOptions.LaunchTimeout` (`TimeSpan`, defaults to 30 seconds) passed to PuppeteerSharp's `LaunchOptions.Timeout` when launching the Chromium browser instance. Enables callers in CPU-starved or cold-start environments (e.g. concurrent runner test suites) to tune timeout thresholds to avoid connection failures.

## [0.31.0] - 2026-10-13

### Added
- **Transactional Audit Recording & Structured Data** (`Themia.Audit`, coord #0156):
  - **(breaking)** Added `RecordOnAsync` to `IAuditRecorder`:
    ```csharp
    ValueTask<Guid> RecordOnAsync(AuditEntry entry, object? payload, DbConnection connection, DbTransaction? transaction = null, CancellationToken cancellationToken = default);
    ```
    Allows callers to record audit entries directly inside their own open connection and transaction without depending on `Themia.Modules.Audit` or data peers.
  - **Pre-serialized & Structured Payloads** (`AuditPayload`):
    - `AuditPayload.FromRawJson(string)` parses and validates raw JSON AST to walk and redact fields without domain POCO deserialization.
    - `AuditPayload.Diff(object? before, object? after)` helper for structured change payloads.
    - Support for `JsonElement` and `JsonDocument` payloads directly in `AuditRecorder`.
  - **Exact JSON Path Redaction Exemptions** (`AuditRedactionOptions`):
    - `AddExemption(string jsonPath)` enables adopters to exempt specific fields by exact JSON path (e.g. `$.after.mobileVerified`) matched by parsed path segments without un-redacting properties elsewhere.

## [0.30.5] - 2026-10-12

### Added
- **`ITransactionalSequenceAllocator`** (`Themia.Framework.Data.Sequences`, coord #0155). Gapless sequence allocation
  inside the caller's open `DbTransaction`. Row-locks (`FOR UPDATE` / `UPDLOCK, HOLDLOCK`) the counter row until the caller
  commits or rolls back, guaranteeing that a rolled-back transaction leaves no number gaps and concurrent callers on
  the same key are strictly serialized. Supports tenant-scoped (`NextInTransactionAsync`) and host-level
  (`NextHostInTransactionAsync`) numbering with race-free lazy seeding on first use across PostgreSQL, MySQL 8.0.13+,
  and SQL Server.

## [0.30.4] - 2026-10-04

### Added
- **`MapThemiaLocalPublicStorage`** (`Themia.Storage.AspNetCore`, coord #0154). Serves a Local provider's public
  container, anonymously, with `nosniff` and `Content-Security-Policy: sandbox; default-src 'none'` (the policy the
  Storage module's public route sends), so a host no longer hardcodes the provider's internal `blobs` directory.
  Mounts at the path of `PublicBaseUrl`, or at an explicit `mount` (needed behind `UsePathBase` or a
  prefix-stripping proxy, and for a CDN-style base url with no path, which is otherwise refused at startup rather
  than mounted as a root catch-all). Public objects only; `Cache-Control` is the host's. GET only: no `HEAD`,
  `Range`, `ETag` or `Last-Modified`. `LocalStorageProvider.PublicBaseUrl` exposes the configured base.

### Changed
- **`LocalStorageProvider`'s constructor now enforces the public-container invariants** that only
  `LocalStorageOptions.Validate()` checked: `PublicBaseUrl` must be an absolute `http(s)` url and `PublicRootPath`
  must differ from `RootPath`. A host that built the provider without calling `Validate()` and had either wrong
  now fails at construction instead of serving private blobs as public ones (equal roots) or handing out
  `file:///` links (relative base url).

### Fixed
- **`S3StorageOptions.Region` is now the signing region for a custom `ServiceUrl`** (`Themia.Storage.S3`, coord
  #0154). It was ignored, so an S3-compatible server configured with its own region (Garage) rejected every
  request with `SignatureDoesNotMatch`. A blank region still keeps the SDK default, which R2 accepts.
  **Upgrade note:** if you set a `ServiceUrl` and left a `Region` in config that the server does not use (for
  example `ap-southeast-1` against R2), requests are now signed for that region and a server that enforces it
  rejects them. Clear `Region`, or set it to the region the server is configured with (`auto` for R2, the
  `s3_region` for Garage).

## [0.30.3] - 2026-10-04

### Added
- **Purge the CDN edge when a public object is deleted** (`Themia.Storage`, new `Themia.Storage.Cloudflare`,
  coord #0153). `PurgingStorageProvider` wraps an `IStorageProvider` (the public slot of a split provider, or the
  single provider): for a `public/` key it builds `GetPublicUrl(key)`, deletes the object, then purges that URL
  through `ICdnPurger`; any other key is only deleted. Any failure of the purge step after the delete (a refusal,
  a transport failure, a timeout, a resilience handler's exception) throws `CdnPurgeException`, meaning "deleted,
  the edge may still serve it"; repeat the idempotent delete. `Themia.Storage.Cloudflare` supplies `CloudflareCdnPurger`
  (`AddThemiaStorageCloudflarePurge`): off by default, its own Zone / Cache Purge token (never logged), and
  `Enabled` with a blank `ZoneId`, or an `ApiToken` that is blank or has whitespace, fails host start. No existing type, option or default changes.
  Under `Themia.Modules.Storage` the purge is best-effort: `TenantStorage.DeleteAsync` logs and swallows a
  provider-delete failure, and this release does not change that.

### Fixed
- **`Themia.Modules.Storage`: the best-effort blob discard of an over-quota upload no longer runs inside the
  database transaction.** `CompleteUploadAsync` deleted the orphaned blob from inside the transaction that then
  rolls back. A decorated provider (the CDN purge above) turns that delete into an HTTP call, so it now runs after
  the transaction has ended. The quota error, the rollback and the best-effort logging are unchanged.
- **`Themia.Modules.Storage`: a refused CDN purge is logged as what it is.** When the provider is a
  `PurgingStorageProvider` and the purge is refused, `TenantStorage.DeleteAsync` (still best-effort, still completing)
  now logs that the blob was deleted and the edge may keep serving it, instead of the old message that promised a
  reconcile sweep, which does not exist for this case.

## [0.30.2] - 2026-10-03

### Added
- **One app, a public storage slot and a private one** (`Themia.Storage`, `Themia.Storage.S3`).
  `SplitStorageProvider` is a single `IStorageProvider` over two backends: a key under `public/` goes to the
  public slot, every other key to the private slot, so listing photos can live on S3/R2 while identity
  documents stay on the Local provider. The key decides the slot; `StoragePutOptions.Visibility` only
  cross-checks a write (a mismatch throws, as a single provider already does), and the key is normalised
  before it is classified, so `public/../x` cannot reach the public slot. Register it with
  `AddThemiaSplitStorage(publicSlot, privateSlot)`, or with the `Func<IServiceProvider, IStorageProvider>`
  overload when the slots come from the options pipeline; the factory form is also resolved at host start,
  so a slot that cannot be built stops the host. New `S3StorageOptions.PublicOnly` lets an S3 slot that
  serves only `public/` keys run with no private bucket. Single-provider configurations are unchanged.
  Things to know: the S3 provider does not normalise keys but the router does, so a key containing `\`, a
  `..` segment or a leading `/` that worked on a bare S3 provider is re-spelled or rejected behind it;
  `LocalStorageProvider`'s constructor does not call `LocalStorageOptions.Validate()`, so call it before
  building a Local slot; `Themia.Modules.Storage` is not supported with the router; the router cannot tell a swapped
  public/private pair from a right one, so name the arguments; with the instance form you dispose the slots you built.
  (coord #0152)

### Fixed
- **(breaking)** **`LocalStorageProvider` refuses a half-configured public container at construction**
  (`Themia.Storage`). Setting only one of `LocalStorageOptions.PublicRootPath` / `PublicBaseUrl` used to construct
  fine and then fail at request time: `GetPublicUrl` looked only at `PublicBaseUrl` and every read and write
  only at `PublicRootPath`, so a `public/` key threw on every operation while `GetPublicUrl` still returned a URL.
  The constructor now throws `ArgumentException` naming the missing half, as `S3StorageProvider` already did for
  its public bucket. Only that pair is checked; the constructor still does not call `Validate()`, so a Local
  provider with no `SigningKey` is unaffected. See [MIGRATION.md](MIGRATION.md).
- **`S3StorageProvider` presigned URLs now use the scheme of the endpoint** (`Themia.Storage.S3`). The SDK
  signs an `https` URL unless `GetPreSignedUrlRequest.Protocol` is set, so a provider pointed at a plain-http
  `ServiceUrl` (MinIO or Garage in development) handed out URLs that could not connect. An `http://`
  endpoint now gets `http`; every other configuration, including S3 and R2, still gets `https`.
- **`S3StorageProvider` built from `S3StorageOptions` can upload to a plain-http endpoint** (`Themia.Storage.S3`).
  Over `http` the AWS SDK's default checksum is a *signed* CRC32 trailer, which S3-compatible servers such as
  Garage reject with `Invalid payload signature`, so every `PutAsync` failed. For an `http://` `ServiceUrl` the
  client now adds a checksum only where the service requires one; `https` endpoints, including S3 and R2, are
  unchanged, and so is the `(client, bucketName)` constructor, which takes the client you configured.

## [0.30.1] - 2026-09-27

### Fixed
- **(breaking)** **`IStorageProvider.PutAsync` refuses a key whose prefix disagrees with
  `StoragePutOptions.Visibility`** (`Themia.Storage`, `Themia.Storage.S3`). Both providers place an object
  by its key's `public/` prefix and never read `Visibility`, so `Visibility = Private` with a `public/` key
  stored the object world-readable with no error or log. Local and S3 now throw `ArgumentException` on a
  mismatch in either direction, before anything is written (new `StorageKey.EnsureMatchesVisibility`).
  `ITenantStorage` callers are unaffected — it derives the prefix from `Visibility` — and the module's
  `/_local/put` upload route now takes the visibility from the signed key. See
  [MIGRATION.md](MIGRATION.md). (coord #0147)

## [0.30.0] - 2026-09-27

### Added
- **A provider-agnostic payment seam, with Beam Checkout and 2C2P adapters** (`Themia.Payments`,
  `Themia.Payments.Beam`, `Themia.Payments.TwoCTwoP`). `IPaymentGateway` creates, reads and refunds a
  charge; `IPaymentWebhookVerifier` checks a webhook's signature before reading it; a
  `PaymentMethodPolicy` lets an adopter restrict which methods an amount may be paid with (a card's
  percentage fee can dwarf a small charge), enforced by `PaymentMethodGate` and validated at startup
  against the registered adapter's `IPaymentGatewayCapabilities`. No `Themia.Modules.Payments` — nothing
  here is tenant-scoped or persisted. Every charge must be the platform's own revenue; collecting on
  behalf of someone else is a licensed payment business under Thailand's Payment Systems Act and is out
  of scope by law (spec §1).

  A few things every adopter needs to know before relying on either adapter:
  - `PaymentStatus.Pending` can last for ever — a shopper who never finishes leaves a charge `Pending`
    indefinitely, and this package deliberately ships no wait-until-final helper. Give every unresolved
    charge your own timeout.
  - A verified webhook proves origin, not freshness. Beam's `X-Beam-Signature` covers the body with no
    timestamp or nonce, so a captured, genuine webhook replays correctly for ever — deduplicate on your
    own key (charge id + status) before acting on one.
  - Partial refunds are card-only: Beam refunds a `CARD` charge in part, but a QR PromptPay charge only
    refunds in full or not at all.
  - With Beam, only a lone `QrPromptPay` charge is a direct charge — a lone `Card`, `MobileBanking`,
    `Wallet`, or more than one method offered together, creates a payment link instead, and
    `ChargeCreation.ChargeId` is then the **link's** id; `GetChargeAsync` follows it to the charge that
    paid it, and `RefundAsync` resolves it the same way, so it refunds that charge. Slip verification
    (`BeamPaymentClient.VerifyQrSlipAsync`) matches only this merchant's own Beam-created charges.
  - **2C2P refunds are not supported in this version** — `RefundAsync` always throws
    `PaymentApiException(FailureKind.Validation, "refund_not_supported")`; refund from the 2C2P merchant
    portal until a real merchant RSA key pair exists for its JWE/JWS Payment Maintenance API.
  - A 2C2P inquiry answering `0999` (system error) or an unrecognised `respCode` throws
    `PaymentApiException(FailureKind.Transient)` rather than returning a `Failed` charge; a signed
    notification with such a code is `Verified` + `PaymentEventType.Other`, never `ChargeFailed`.
  - Each HTTP call retries up to 3 attempts, so with the default 30 s `Timeout` one call can take ~91 s,
    and Beam chains several (`GetChargeAsync` on a link id: 3 calls, ~4.5 min; `RefundAsync` on a link
    id: up to 5). Pass a `CancellationToken` with your own deadline. Exhausted retries surface as
    `PaymentApiException(FailureKind.Transient, "transport_error" | "timeout")`, never a raw
    `HttpRequestException`/`TaskCanceledException`.
  - One adapter per container: registering both keeps the first adapter's `IPaymentGateway`, verifier
    and capabilities, silently.
  - Beam's `WebhookHmacKey`, when set, must be the base64 of at least 16 bytes — validated at startup;
    the verifier fails closed on an unusable key.
  - A caller-supplied idempotency key must be non-blank, ≤ 255 characters of visible ASCII
    (`idempotency_key_invalid`).

## [0.29.0] - 2026-09-20

### Added
- **Link and unlink hooks now receive the user's current links** (`Themia.Modules.Identity`, coord #0139).
  `IUserLifecycleHooks` gains `OnBeforeLinkExternalLoginAsync` and `OnBeforeUnlinkExternalLoginAsync`
  overloads taking `IReadOnlyList<ExternalLoginInfo> currentLogins`, and the module calls those. "One identity
  per provider" and "never unlink the last channel" both need that list, and a hook had no supported way to
  read it: the only read is `IExternalLoginLinkService`, which is the service invoking the hook, so injecting
  it is a DI cycle. The unlink overload gets every provider's links, not only the one being removed. The new
  overloads default to calling the old ones, so an existing implementation is still consulted.
- **A refusal can carry a machine-readable code.** `UserMutationDecision.Refuse(reason, code)`, surfaced as
  `RefusalCode` on `UserMutationResult`, `ExternalLoginLinkResult` and `ExternalLoginUnlinkResult`. With two
  rules on one mutation a caller could previously tell which refused only by matching the free-text reason.

### Changed
- **(breaking, source)** The original `OnBeforeLinkExternalLoginAsync` / `OnBeforeUnlinkExternalLoginAsync`
  overloads no longer default their `CancellationToken`: the public-API analyzer (RS0027) requires the
  optional parameter on the overload with the most parameters. Only code that *calls* a hook directly
  without a token is affected — implementations compile unchanged. See [MIGRATION.md](MIGRATION.md).

## [0.28.1] - 2026-09-19

### Fixed
- **A PDF render can no longer hold its concurrency slot for ever** (`Themia.Pdf`). New
  `ThemiaPdfOptions.RenderTimeout`, default **60 seconds**, bounds each render's work in the browser —
  opening the page, loading the HTML, printing it. Past it, the render throws `TimeoutException` naming the
  option and gives its slot back; the abandoned page is closed, and if even that does not finish within five
  seconds the Chromium process is killed and relaunched on the next render.

  Found through the nightly, not a consumer: on 2026-09-06 one TFM leg of `Themia.Pdf.IntegrationTests`
  passed one of its five tests and sat for 5h53m. In production that shape is worse than slow — a stuck
  render keeps its `MaxConcurrency` slot, so at the default of 2 two stuck renders stop all PDF generation
  in the process, and nothing reports an error because nothing has failed. PuppeteerSharp's own timeouts
  (180-second protocol, 30-second navigation) did not end that run, so the deadline is enforced by Themia
  around the whole operation rather than delegated to the library.

  The caller's `CancellationToken` now frees the slot too. It used to be honoured only *between* page calls,
  so a cancelled render whose `SetContent` was stuck kept running regardless.

  Launching Chromium — including a first-run download, which can legitimately take minutes — is not counted.

  Killing a wedged browser also fails any other render in flight on it. Deliberately: they were running on
  the same unresponsive process.

## [0.28.0] - 2026-09-19

### Added
- **`Themia.Storage.AspNetCore` — serve Local presigned downloads without the module** (coord #0134,
  opsezy). `app.MapThemiaLocalStorage(prefix)` maps `GET {prefix}/_local/get`. The route already existed
  inside `Themia.Modules.Storage` — but none of our three consumers takes the module; they construct
  `LocalStorageProvider` directly, so each had to write the controller themselves. opsezy did. The module
  now maps this same route instead of keeping its own copy.

  Anonymous by construction: its own group, never returned, **and** `AllowAnonymous` — not returning the
  group is not enough, because an authorization `FallbackPolicy` applies to every endpoint without auth
  metadata and would put every link behind a login. A bad, expired or mismatched token is a bare `403`.
  Mapping without a `LocalUrlSigner` fails at startup. Expiry is checked against the **system** clock, the
  one `LocalStorageProvider` signs with — not the host's `TimeProvider`, which in a consumer's integration
  tests is often a `FakeTimeProvider` starting in 2000 and would make every expired link valid for ever.

- **`IStorageUrlService` + `AddThemiaStorageUrls` in `Themia.Storage`** — absolute presigned download URLs
  from anywhere, including a background job with no HTTP request to take a host from. S3 URLs are returned
  untouched; Local ones are joined onto `StorageUrlOptions.PresignedBaseUrl` ("presigned", not "download":
  the same mount serves `_local/put`). The join is a string join on purpose — `new Uri(base, "_local/get")`
  drops the base's last segment when it has no trailing slash, turning every link into a 404 over one
  character of config. The base is validated at startup and checked against the mapped prefix.

### Security
- **Every Local presigned download now carries `Content-Security-Policy: sandbox`**, plus
  `X-Content-Type-Options: nosniff` and `Cache-Control: private, no-store`. `nosniff` stops a browser
  guessing a type and does nothing for a file whose declared type is already dangerous: an uploaded SVG
  with a `<script>`, opened from its presigned link, ran on the API's origin. The module's route had
  neither `nosniff` nor `no-store` before this. Applies to `Themia.Modules.Storage` hosts too.

### Changed
- `Themia.Modules.Storage`'s `_local/get` answers a refused token with **`403` instead of `401`**. `401`
  means "authenticate", and there is nothing to authenticate with — a frontend that sends every `401` to the
  login page would send a user with an expired link somewhere that cannot help them. With an S3/R2 backend
  the route is no longer mapped at all rather than mapped to answer `404`; the status a client sees is
  unchanged.

## [0.27.0] - 2026-09-19

### Added
- **`IExternalLoginLinkService` — link, unlink, list and look up the external identities on an existing
  user** (`Themia.Modules.Identity`, coord #0135, opsezy). Until now the only operation over
  `identity.external_logins` was the sign-in path's resolve-or-provision, so attaching a second channel to
  a signed-in user, disconnecting one, or asking "who owns this identity?" meant raw SQL against a
  Themia-owned table.

  `LinkAsync`, `UnlinkAsync`, `GetLoginsAsync`, `GetLoginsForUsersAsync` (up to 1,000 users per call, one
  query rather than one per user) and `FindUserByLoginAsync` — the same lookup sign-in performs first,
  without the account it would then open.

  **A new service, not five more members on `IExternalLoginService`.** That interface is the
  bring-your-own seam of the external sign-in flow — `ByoExternalLoginTests` runs the flow with only a
  stub of it and no Identity persistence at all. Growing it would force every BYO adopter to implement
  operations over a table they do not have.

  Both outcomes are enums. `LinkAsync` adds two states to what was asked for: `UserInactive`, because the
  sign-in path's auto-link already refuses to bind a new credential to a deactivated or locked-out user
  and linking follows the same rule; and `Refused`, because link and unlink now ask
  `IUserLifecycleHooks` first (`OnBeforeLinkExternalLoginAsync` / `OnBeforeUnlinkExternalLoginAsync`,
  both defaulting to allow, announced as `UserMutation.ExternalLogin`). #0099's principle was that every
  mutation to a user's credential state has a hook, and a link is one.

  **Unlinking is how a user without a password locks themselves out, and the module does not refuse the
  "last" method itself** — a sign-in method can live entirely outside Identity, so "last" would be wrong
  for somebody. That rule belongs in the unlink hook, where the consumer knows every way its users sign
  in.

  **Every operation acts on the ambient partition** — the current tenant's links, or the platform's under a
  platform scope. That is where an insert lands (the data layer stamps the ambient tenant on every new
  tenant entity, so a platform user linked from a tenant scope gets that tenant's link) and what this
  scope's sign-in consults first. Listing and unlinking from a tenant scope therefore never reach the
  platform's own links. A review proposed checking the platform partition for platform users instead; on
  the real engines that checks a partition the insert never reaches, and the conformance suite now pins
  the ambient model on all four peers.

  Race-safe at the database: two concurrent links of one identity to different users produce exactly one
  `Linked`; the loser's insert violates the existing unique index and is answered `LinkedToAnotherUser`.
  Verified on the real engines, EF and Dapper × PostgreSQL and SQL Server, with the race forced into the
  window between the ownership check and the insert.

- **`IRefreshTokenService.RevokeAllForUserAsync(userId)`** — revoke-all without a token in hand, for the
  moment after unlinking a compromised identity. Sessions are not tagged by the identity that opened them,
  so this is the only way to end the one it holds. **(breaking)** for custom implementations — see below.

### Changed
- **(breaking)** `IRefreshTokenService` gains `RevokeAllForUserAsync` **with no default
  implementation.** The last addition there, `ResolveOwnerAsync`, got a default returning null so custom
  implementations kept compiling — harmless for an audit attribution. A do-nothing default here would let
  a caller believe every session had ended while all of them stayed valid, so a custom implementation that
  cannot revoke must fail to compile rather than fail silently. See [MIGRATION.md](MIGRATION.md).

### Known gap, recorded not fixed
- `ResolveOrProvisionAsync`'s auto-link by verified email is also a credential mutation and still asks no
  hook. Its existing "don't bind" path returns the user unlinked and relies on the flow's active-user gate
  to stop the sign-in; for a *refused* link the user is active, so that path would sign them in anyway. It
  needs its own outcome through the external-auth flow, and is a follow-up.

## [0.26.0] - 2026-09-16

### Added

- **`Themia.Content`** (+ `.PostgreSql` / `.MySql` / `.SqlServer`) — versioned, bilingual content pages keyed by slug
  and language, for legal and static pages (coord #0130). Every save writes an immutable revision; a stale
  `ExpectedVersion` is refused on create (a unique index behind a savepoint) and on update (the `UPDATE`'s own
  `WHERE`), on every engine, at READ COMMITTED. Revert saves an old revision's body as a new version and carries the
  language explicitly. Raw HTML and link destinations outside `http`/`https`/`mailto`/`tel` are refused at write,
  checked over Markdig's syntax tree. No tenant column and no module: the content is platform-level. Content that
  ships with application code goes through `SaveAsync`, never SQL — see the package README.
- **`Themia.Content.AspNetCore`** — optional public read (`{data}`, language fallback) and admin list/edit/revisions/
  revert routes (`{data, meta}`, RFC 7807, 409 carrying `currentVersion`, `updatedBy`, `updatedAt`) behind a
  consumer-supplied `Authorize` delegate that refuses when unset or throwing.
- **Markdown dialect golden fixture** — `tests/Themia.Content.Tests/Fixtures/markdown-dialect.json`, 29 entries pinning
  the write verdict (tested) and the HTML of the `marked` 18 renderer configuration in the package README (every entry
  `candidate` until both consumer web apps reproduce it). The published renderer decodes an impossible numeric entity
  (`&#x110000;`) to U+FFFD as a browser does; `String.fromCodePoint` throws on one, which would answer every reader of
  that page with a 500 (found by propertiezy while adopting the configuration, coord #0132).
- **`Themia.Content` importer** — `IContentPageImporter` moves pages and history from another system into empty content
  tables in one transaction, preserving versions, timestamps and authors. Refuses, listing every violation and writing
  nothing, when a page's served content is not its current revision (coord #0130 item 4). Adoption over a database that
  already holds CMS rows is tested (`PropertiezyAdoptionTests`).

## [0.25.1] - 2026-09-12

### Added
- **`ImageProcessingOptions.MaxConcurrency` (default `2`) bounds how many images `Themia.Imaging`
  decodes at once** (coord #0125). `MaxPixels` was a per-decode bound sold in the shape of a memory
  budget: it bounds one call and nothing counted how many ran together, so the real ceiling was
  `MaxPixels × 4 bytes × concurrent callers` and the package supplied only the first two terms. A
  browser uploading eight selected photos in parallel is eight simultaneous requests — ~2 GB of decode
  buffers at a configured 64 MP — and it is sharpest for PNG, which Skia cannot subsample, so every
  concurrent decode is a full-budget allocation from a file that may be a few hundred bytes on the
  wire. A byte limit on the endpoint looks like a guard and is not one.

  Same shape `Themia.Pdf` already ships (`ThemiaPdfOptions.MaxConcurrency`): a `SemaphoreSlim` taken
  **after** the pixel-budget check, so an oversized image is refused without occupying a slot another
  caller could use; released in a `finally`, so a throw — ordinary user input on an upload endpoint,
  not the rare case — hands the slot straight back instead of leaking it; and queued with the caller's
  `CancellationToken`, so a client that disconnects while waiting frees its place. Validated alongside
  `MaxEdge`/`MaxPixels`/`Quality`, so a bad value fails `ValidateOnStart` rather than a first upload.

  **Additive with a safe default — not breaking.** Existing registrations gain a bound of 2 without a
  source change. `MaxPixels`' documentation is corrected to say what it actually bounds (one decode)
  and to name the other term; `Themia.Imaging`'s README carries the arithmetic.

  **One call held up to three full-size copies of the image; it now holds at most two, with
  byte-identical output.** `MaxPixels × 4 bytes` is one decoded image, not one call. On SkiaSharp
  4.151.1 both `SKCanvas.DrawBitmap` (the EXIF rotation) and `SKImage.FromBitmap` (the encode) copy a
  mutable bitmap in full, and the decoded source was kept alive to the end of the call. The rotation now
  draws through a non-copying `SKImage.FromPixels`, the encode reads the bitmap's own pixels, and each
  stage releases its input as soon as its output exists. Measured on a 64 MP image (linux-arm64), pixel
  buffers peak at 2.0× the decoded size for a rotated JPEG (was 3.0×) and 1.0× for an upright image (was
  2.0×); with the encoder's working memory, one call peaks at up to 3.8× for WebP (was 5.8×), 2.2× for
  JPEG (was 4.0×) and 2.4× for PNG (was 4.4×). So the ceiling is `MaxPixels × 4 bytes × MaxConcurrency ×`
  that factor — about 3 GB at the defaults, not the ~800 MB first documented here. A new
  `OutputStabilityTests` compares every output format, with and without downscale, over all eight EXIF
  origins, PNG and WebP, byte for byte against the previous pipeline.

  **Per-call options replace the registration's, `MaxPixels` included — now documented, not changed.**
  `ProcessAsync(src, new ImageProcessingOptions { MaxEdge = 400 })` runs at the class-default 100 MP
  whatever the registration set, so a ceiling sized from the registered `MaxPixels` was wrong for that
  call. Merging would be a silent behaviour change and a `long` has no "unset" value to inherit, so the
  options docs and README now say to copy `MaxPixels` into every per-call instance.


### Changed
- **(breaking) `IMigrationEngineAdapter` gained `CreateConnection(string)`** — a pooled, general-purpose
  connection factory alongside the existing `CreateUnpooledConnection`. Deliberately a second method
  rather than a reuse of the first: the unpooled one exists because the migration lock is held for a
  whole migration, and a Quartz ADO job store doing short-lived work must not inherit that. **Breaking
  for anyone implementing `IMigrationEngineAdapter` outside Themia** — the three in-box adapters are
  updated. See [MIGRATION.md](MIGRATION.md#0251).

### Fixed
- **`Themia.Exceptional` and `Themia.Scheduling` still shipped a database driver, so the JWT stack
  never left ezy-assets' production image** (coord #0126). The 0.25.0 engine split fixed the
  *transitive* path through `Themia.Data.Migrations`; these two declared drivers **themselves** and so
  were never on it. `Themia.Exceptional` referenced `Microsoft.Data.SqlClient` (with a
  `VersionOverride`) while naming no provider type in any of its own `.cs` files — a dead reference,
  now deleted. `Themia.Scheduling` referenced `Npgsql` **and** `Microsoft.Data.SqlClient` to feed a
  `switch` on `MigrationEngine` that constructed `NpgsqlConnection`/`SqlConnection` directly; that
  factory now routes through the adapter seam, so only the one `Themia.Data.Migrations.{Engine}`
  package an adopter chose carries a driver. Measured from the packed nuspecs, both packages shed
  `Microsoft.Data.SqlClient` and the five `Microsoft.IdentityModel.*` / `System.IdentityModel.Tokens.Jwt`
  dependencies it promotes; `Themia.Exceptional.AspNetCore`, which had no driver of its own and
  inherited `Themia.Exceptional`'s, sheds them too. The packaging test that pins
  `Themia.Data.Migrations` now pins these two as well — nothing pinned them before, which is why the
  class came back at all. **Scheduling still supports PostgreSQL and SQL Server only**; that is
  unchanged.

- **A migration could fail at boot with "no adapter is registered" in an app that plainly referenced
  the engine package** (coord #0126). Every engine-specific entry point — `AddThemiaExceptional{Engine}`,
  `AddThemiaAudit{Engine}`, `AddThemiaChallenges{Engine}`, `PersistKeysToThemia{Engine}` — held its
  adapter at compile time and passed it straight to `ThemiaMigrations.Run`, deliberately never touching
  `MigrationEngineRegistry`. An adopter who called only those methods therefore had an **empty
  registry**, and any code resolving the same engine *by enum* — `SchedulingSchema.Migrate`, every
  `Themia.Modules.*` constructor — threw at startup: a crash loop on a version bump, with a clean build
  behind it. Each of those entry points now also calls `MigrationEngineRegistry.Add(...)`, which is
  idempotent, so the enum path resolves as a side effect of any engine-specific call. This does **not**
  remove `AddThemiaDataMigrations{Engine}()`: it stays required for an adopter using `Themia.Scheduling`
  or a module with no engine package at all, and for them `THEMIA2001` genuinely fires.

### Documentation
- **`THEMIA2001` was described as catching a missing registration; it catches a missing engine
  package.** The guard is an MSBuild target keyed on `OutputType == 'Exe'` and the absence of any
  `Themia.Data.Migrations.{Engine}` reference — a guard that lives in the build cannot see a call site
  the build never reaches. MIGRATION.md and the 0.25.0 entry above now say which of the two it is.

## [0.25.0] - 2026-09-10

### Changed
- **(breaking) `Themia.Data.Migrations` no longer carries any database driver or engine-specific
  FluentMigrator runner** (coord #0116, #0117). Three new packages —
  `Themia.Data.Migrations.PostgreSql`, `Themia.Data.Migrations.MySql`,
  `Themia.Data.Migrations.SqlServer` — each carry exactly one engine's `FluentMigrator.Runner.*` and
  ADO driver behind an `IMigrationEngineAdapter` seam; the core keeps only the provider-agnostic
  `FluentMigrator` + `FluentMigrator.Runner.Core`. Measured from the packed nuspec (not promised): the
  core now resolves to `FluentMigrator`, `FluentMigrator.Runner.Core`, and six
  `Microsoft.Extensions.*` packages that `CentralPackageTransitivePinningEnabled` promotes from those
  two — **no `Npgsql`, `MySqlConnector`, or `Microsoft.Data.SqlClient`**, and a packaging test now pins
  this so the defect cannot come back silently. See [MIGRATION.md](MIGRATION.md#0250).

  **Four families need no source change** — `Themia.Audit`, `Themia.Exceptional` (through its engine
  package), `Themia.Challenges`, `Themia.AspNetCore.DataProtection` — because each already routes
  through an engine-specific entry point (`AddThemiaAuditPostgreSql`, `AddThemiaExceptionalPostgres`,
  …) that now carries the adapter too; upgrading is a package-reference change only.

  **`Themia.Scheduling`, all seven `Themia.Modules.*` (including Messaging), and the custom-dialect
  `AddThemiaExceptionalProvider` path need one new line** — `AddThemiaDataMigrations{PostgreSql,MySql,
  SqlServer}()` — because they resolve their engine adapter through a runtime registry rather than a
  compile-time call. An app that upgrades and adds nothing gets `THEMIA2001` at build if it is an
  `Exe` **that references no engine package at all**, and otherwise a runtime error naming the package
  to add. `THEMIA2001` checks for the engine **package**, never for the
  `AddThemiaDataMigrations{Engine}()` **call** — an MSBuild target sees the `PackageReference` graph,
  not the C#, so an app that has the package and skips the call builds clean and fails at boot. See the
  `Unreleased` entry, which closes that gap.

  **Not gone everywhere:** `FluentMigrator.Runner.SqlServer` declares `Microsoft.Data.SqlClient`
  itself, so `Themia.Data.Migrations.SqlServer` still carries `Microsoft.IdentityModel.*` and
  `Azure.Identity` unavoidably — only PostgreSQL and MySQL adopters shed the JWT stack. It was never
  audit-specific: `Themia.Exceptional` (since 0.8.x) and `Themia.AspNetCore.DataProtection` carry the
  identical dependency set today, through the same `Themia.Data.Migrations` reference.

- **(breaking) `AddThemiaAudit(runMigration: true)` now needs `AddThemiaAudit{Engine}()` to migrate**,
  and says so at startup when it does not get one. The handshake above means the neutral call only
  records the request; an adopter using `Themia.Audit` with their own `IAuditDialect`/`IAuditStore` and
  no engine package used to get the table from `AddThemiaAudit` alone and would now get nothing, with
  no throw and no log, failing at the first write with `relation "audit_log" does not exist`. A
  requested-but-unpaired migration now fails `AuditOptions` validation at startup, naming the call to
  add. Pass `runMigration: false` if you create the table yourself. See
  [MIGRATION.md](MIGRATION.md#0250).

### Fixed
- **A recorded `runMigration: true` could be silently downgraded.** The `AddThemiaAudit` handshake
  recorded intent last-wins, so a later `AddThemiaAudit(cfg, runMigration: false)` on the same
  `IServiceCollection` cancelled an earlier `true` and the schema was never created — a regression
  against the pre-handshake behaviour, where the first call migrated immediately and could not be
  called off. `runMigration` now accumulates: a requested migration wins in either order, and a
  redundant registration after the pair completes stays a no-op.

- **The PostgreSQL boot lock had no test for its own timeout.** `MigrationLockTests` used a
  five-minute `LockTimeout` and never exercised expiry, which is why the loss of
  `SET statement_timeout = …;` in front of `pg_advisory_lock` went unnoticed: without it there is no
  server-side wait bound, so no `57014`, so `TryAcquireLock` never reports a timeout and the wait
  degrades to the driver's `CommandTimeout` — surfacing through the generic "failed to acquire" wrap
  instead of the "timed out after {timeout}" message operators are taught to look for. A per-engine
  expiry test now asserts the timeout-specific message, an elapsed time far below the driver
  fallback, and (on PostgreSQL) that the inner exception is a `PostgresException` with SQLSTATE
  `57014`. `IMigrationEngineAdapter.TryAcquireLock` hands that exception back so it is preserved as
  the `MigrationLockException`'s inner exception, as it was before the engine split.

- **`THEMIA2001` fired on modern test projects.** The build guard keyed on `OutputType == 'Exe'`
  alone, which was verified against this repo's xUnit v2 projects (libraries) but not against xUnit
  v3 or MSTest 3, whose test projects are executables — an adopter's test project referencing
  `Themia.Audit` would have failed to build despite never running a migration. The condition now also
  excludes `$(IsTestProject)`, with `$(ThemiaSkipMigrationEngineCheck)` as an explicit opt-out.

- **`Themia.Audit/README.md` undercommunicated its own read surface** (coord #0116, #0117): two
  independent consumers read it and both concluded reads were tenant-locked. `IAuditStore.QueryAsync`
  is defined in `Themia.Audit` itself, not in `Themia.Modules.Audit`; `AuditQuery.TenantId = null`
  means *no filter* (every tenant's rows plus host-level rows), and `AuditQuery.HostLevelOnly = true`
  is the single-org case. No behaviour changed — the README now says so explicitly.

## [0.24.0] - 2026-09-09

### Added

- **`Themia.Geo`** (`net8.0;net10.0`) — neutral coordinate primitives: a validated lat/lng point
  (`GeoPoint`), two great-circle distance formulas (`GeoDistance.HaversineMetres` /
  `.EquirectangularMetres`, both sphere-based, neither ellipsoid-corrected), a metres-radius bounding
  box for SQL prefiltering (`GeoBounds.AroundMetres`), and the `IGeocodingProvider` contract a
  provider package implements. Pure computation — no HTTP, no credentials, no database, no framework
  dependency. **There is no `AddThemiaGeo`, deliberately**: `GeoPoint`, `GeoDistance` and `GeoBounds`
  are a struct and two static classes with nothing to register, and `IGeocodingProvider` is registered
  by the provider package that implements it instead. `Themia.Geo` also deliberately contains **no POI
  store, no gazetteer and no name-matching/transliteration** — both consumer apps asked explicitly not
  to ship these (coord #0115); each already has its own POI data in a shape the other's does not share,
  and Thai name matching (`Lat Phrao` vs `Ladprao`, abbreviation marks, mixed transliteration/translation
  columns) is unsolved app-side data, not shared geometry. See `src/neutral/Themia.Geo/README.md` for
  the full list of what was considered and rejected.
- **`Themia.Geo.Google`** (`net8.0;net10.0`) — `GoogleGeocodingProvider`, an `IGeocodingProvider` over
  the Google Geocoding API. `AddThemiaGeoGoogle` registers it. Maps Google's `status` field to
  `GeocodeOutcome`, distinguishing `ProviderLimit` (quota — stop, do not retry the batch) from
  `ProviderError` (transport/unexpected — a retry may work); there is no failover between providers
  here, unlike `Themia.AI` — geocoding runs in a background backfill a caller can simply stop and
  resume. The API key travels as a `key` query parameter (Google's endpoint has no header form), so
  `IHttpClientFactory`'s default request-URI logging is suppressed for this named client.
- **`Themia.AI`** (`net8.0;net10.0`) — framework-neutral AI completion contracts and dispatch:
  `IAiCompletionClient` (the one write surface an app calls: `CompleteAsync(AiOperation, AiPrompt, ct)`),
  the `IAiCompletionProvider` seam a provider package implements, `AiPrompt`/`AiCompletion`/`AiUsage`,
  and the five-outcome `AiOutcome` (`Completed`/`Truncated`/`Filtered`/`ProviderLimit`/`ProviderError`,
  plus a reserved `Unspecified = 0` a real call never returns)
  that lets a caller retry, fail over, or fall back correctly instead of collapsing every failure into
  one exception. `AddThemiaAi` registers the dispatcher (`FailoverCompletionClient`) as
  `IAiCompletionClient`: it resolves the configured model per provider per `AiOperation`, retries
  `ProviderError` with backoff up to `AiOptions.MaxRetriesPerProvider`, fails over to the next
  `AiOptions.Failover` entry on `ProviderLimit` and on exhausted `ProviderError` (never on `Filtered` —
  a safety refusal is about the content, not the provider), and bounds every retry and failover for one
  call to `AiOptions.TotalBudget` (default 45s). `ValidateOnStart` validates the whole provider ×
  operation matrix, not each setting alone — a `Failover` entry with no `TranslationModel` configured
  is a defect that works for months and fails the first time that provider is asked to translate.
  Running with an empty `Failover` fails startup unless `AiOptions.AllowNoProvider` is set, so "no
  provider configured" and "provider package forgotten" are distinguishable at startup rather than both
  silently answering `Unavailable`. Also ships `IAiTextMasker`/`AiTextMasker` (reversible, collision-safe
  `<x id="n"/>`-token masking, registered as defence in depth — the app still decides which fields are
  sent at all) and `ITextTranslationService`/`TranslationService`, the one typed operation built on
  `IAiCompletionClient`: `TranslateAsync` returns a `TranslationResult` whose `TranslationOutcome`
  (`Translated`/`SameLanguage`/`Incomplete`/`Unavailable`) a caller must read before storing `Text` —
  only `Translated` and `SameLanguage` are safe to persist; `Incomplete` (a `Truncated` completion, text
  present but cut mid-sentence) and `Unavailable` (`Text == null`) are not. **There is no
  `Themia.Modules.AI`, deliberately** — no tenant-scoped state, no schema, no `IThemiaModule`; see
  `src/neutral/Themia.AI/README.md`.
- **`Themia.AI.Gemini`** (`net8.0;net10.0`) — `GeminiCompletionProvider`, an `IAiCompletionProvider`
  over Google's Gemini `generateContent` REST API. `AddThemiaAiGemini` registers it and bridges
  `GeminiOptions` into a named `AiProviderOptions` keyed `AiProviderKeys.Gemini`. Maps HTTP status
  (`429` → `ProviderLimit`, other non-2xx → `ProviderError`) and `finishReason` (`STOP` → `Completed`,
  `MAX_TOKENS` → `Truncated`, `SAFETY`/`RECITATION`/`BLOCKLIST`/`PROHIBITED_CONTENT`/`SPII` →
  `Filtered`) onto `AiOutcome`, and reads `usageMetadata` on every response that carries it, including
  a filtered one — a refused call still consumed and is billed for its input tokens.
- **`Themia.AI.OpenAiCompatible`** (`net8.0;net10.0`) — `OpenAiCompatibleCompletionProvider`, one
  `IAiCompletionProvider` implementation of the OpenAI chat-completions shape that reaches OpenAI,
  Ollama, Groq, Cerebras, LM Studio and vLLM by changing `BaseUrl` — the direct answer to a workload
  that is bursty at publish time, where per-call price matters more than a monthly floor.
  `AddThemiaAiOpenAiCompatible` registers it and bridges `OpenAiCompatibleOptions` into a named
  `AiProviderOptions` keyed `AiProviderKeys.OpenAiCompatible`, and refuses to start if an API key is
  configured against a plaintext, non-loopback `BaseUrl` (the key would be readable on the wire).
  Maps `finish_reason` (`stop` → `Completed`, `length` → `Truncated`, `content_filter` → `Filtered`)
  and HTTP status (`429` → `ProviderLimit`, other non-2xx → `ProviderError`) onto `AiOutcome`, and
  reads `usage.prompt_tokens` / `completion_tokens`.
- **`Themia.AI.AspNetCore`** (`net8.0;net10.0`) — `MapThemiaAiProbe`, a mountable endpoint an adopter
  mounts in **their own** app to verify, against their own deployed configuration, that their AI
  provider setup actually works. **Themia never holds a key and ships no deployable of its own** — the
  probe reads whatever the adopter configured through `AddThemiaAi` / `AddThemiaAiGemini` /
  `AddThemiaAiOpenAiCompatible`, and it references `Themia.AI` only, never a provider package, so it
  works with whichever providers the adopter registered. Two routes, split by cost: `GET {path}` is a
  no-cost configuration report — which provider keys are registered, the `Failover` order, and per
  entry whether a matching provider is registered plus its `CompletionModel`/`TranslationModel`/
  `Timeout` — and makes no provider call; `POST {path}` makes exactly one real call through
  `IAiCompletionClient` and reports the `AiOutcome`, the model that answered, `AiUsage`, elapsed
  time, and the provider's `ProviderStatus` (truncated) — which is what separates the failures that all
  report `ProviderError`: `HTTP 401` (wrong key), `HTTP 429` (quota), `provider timeout`, `total budget
  exhausted`, `no provider was tried`. **Fail-closed on both routes**, exactly like `Themia.Audit.AspNetCore`'s dashboard: no
  `AiProbeOptions.Authorize` predicate (or one that throws) denies every request with a route-hiding
  404, logged at mount time. No API key can appear in a response: the `GET` report never reads a
  provider's own options type (it cannot — no `ProjectReference` to one). `ProviderStatus` is truncated
  rather than dropped, and that truncation bounds response size rather than redacting: a provider that
  writes a secret into its own diagnostic string has already handed it to the adopter's logs before this
  endpoint sees it. The caller may pick
  only which of the adopter's two configured models answers (`AiOperation.Completion` or
  `.Translation`, via an optional JSON body) — never a model or endpoint of their own choosing — and the
  probe prompt is capped at `AiProbeEndpoints.MaxPromptLength` (500 characters) and rejected with 400
  before any provider call, so a probe endpoint sitting behind the adopter's own auth cannot become a
  free, per-call-billed AI proxy.

**The `GeminiAICaptionService` and `FallbackTextTranslationService` this replaces were both
placeholders, not a working baseline.** ezy-assets' caption service concatenates request fields with
emoji into a `StringBuilder`, with its own code comment admitting it "simulates AI by formatting the
context"; its translation service returns the input text unchanged on every call. Neither repo makes a
real call to any AI provider. So `Themia.AI` is not an upgrade — it is the first real implementation
either consumer has had, and the typed `TranslationResult`/`TranslationOutcome` shape exists
specifically because the placeholder's `Task<string>` signature could not distinguish "translated" from
"handed you back what you gave me", which let a caller store Thai text into a row labelled `en-US`.

> **Fixture provenance, and an open release gate.**
> **`Themia.AI.Gemini`'s test fixtures are docs-derived, not captured**: no Gemini API key was available
> in this environment, so every fixture (`gemini-completed`, `gemini-error`, `gemini-filtered`,
> `gemini-max-tokens`, `gemini-rate-limited`) was built from Google's published Generative Language REST
> reference rather than a real response, and each is marked `UNPROVEN: from docs, not captured` in
> `tests/Themia.AI.Gemini.Tests/Fixtures/PROVENANCE.md`. If a real capture's shape ever differs from a
> fixture's assumption, that is a finding about `GeminiCompletionProvider`'s parser, not about the test.
> **A live smoke call against the real Gemini endpoint, with a real API key, is an open release gate for
> this package** and has not been done.
>
> `Themia.AI.OpenAiCompatible`'s fixtures are a mix: `openai-completed` and `openai-max-tokens` are
> **real captures** against a local Ollama instance (`qwen2.5-coder:32b`), byte-for-byte except for
> re-indentation; `openai-filtered`, `openai-rate-limited` and `openai-error` are docs-derived, because
> Ollama has no content filter, no rate limiter, and no on-demand 5xx to capture against. See
> `tests/Themia.AI.OpenAiCompatible.Tests/Fixtures/PROVENANCE.md` for the exact request/response used
> for each capture.

## [0.23.1] - 2026-09-08

Follow-up to `0.23.0`. Every fix carries a test proven to fail without it.

**`0.23.0` shipped without four fixes that its own final review had already identified** — they were
committed locally but never reached the branch before it merged. Those four are in this release, alongside
four further findings from a second independent review. An adopter on `0.23.0` should treat the security
items below as present in that version.

### Security

- **An over-long login identifier silently deleted the audit row.** `ActorName` on a failed login carries
  the raw, client-supplied identifier, and `AuditEntry.Validate()` *rejected* anything over 256 characters.
  Brute-forcing with a padded username made validation throw, the observer wrapper swallowed it, and no
  `LOGIN_FAILED` row was written at all — an attacker could switch off the audit trail for their own
  attack. Values of untrusted origin are now clipped, with a visible truncation marker; rejection is kept
  for values application code supplies, where an over-length value is a programming error nobody external
  can trigger.
- **The dashboard's detail route ignored `ScopeQuery`.** An adopter who followed that hook's own
  documentation to pin a viewer to one tenant still exposed every other tenant's rows — actor, IP,
  user-agent and `data` — to anyone holding an `event_uid`, and uids leak through API responses, logs and
  correlation ids.
- **Logout stopped revoking the session when it was cancelled.** The owner lookup added for audit
  attribution ran before revocation and let `OperationCanceledException` propagate, so a client that posted
  `/logout` and immediately navigated away kept a valid refresh token. Cancellation is the most likely
  failure on that path.

### Fixed

- **`Themia.Audit.MySql` — an audit row written inside the caller's transaction stored `event_uid` in the
  caller's `GuidFormat`, not the column's.** `MySqlAuditDialect.CreateConnection` pins `GuidFormat=Char36`
  to match `event_uid CHAR(36)`, but under `AuditTransactionPolicy.RequireTransaction` — the default for
  activity events — the write runs on the application's own connection, which never passes through it. An
  adopter whose connection string sets `GuidFormat=Binary16` or `OldGuids=true` wrote sixteen raw bytes
  into that column, after which every lookup by `AuditEntry.EventUid` matched nothing and the dashboard's
  detail route was dead for those rows. `IAuditDialect.BindEventUid` (a default interface method, so
  existing custom dialects are unaffected) now makes the stored representation a property of the dialect
  rather than of whoever opened the connection.
- **Both dashboards' pager links dropped every active filter.** Prev/Next emitted only `page` and
  `pageSize`, so a viewer who filtered and clicked Next landed on page two of the *unfiltered* list while
  the "N total" above it had been counted for the filtered one. Applies to `Themia.Audit.AspNetCore` and
  the shipped `Themia.Exceptional.AspNetCore`.

### Changed

- **The `occurred_at` Dapper type handler is no longer registered process-wide.** `0.23.0` fixed a real
  MySQL bug by calling `SqlMapper.AddTypeHandler` in a static constructor, which mutates Dapper's **global**
  registry: from then on every `DateTimeOffset` materialisation anywhere in the host — including the
  adopter's own queries — went through it, silently relabelling a `Kind=Unspecified` value read from a
  local-time column as UTC. The conversion is now scoped to the audit store's own row mapping.
- **`AuditModule`'s boot-time schema probe no longer scans the table.** It used `QueryAsync`, whose second
  statement is an unpredicated `COUNT(*)` — a full scan of an append-only, keep-forever table on every host
  start and every pod restart. It now uses `GetAsync(Guid.Empty)`, one indexed lookup that reads no rows.
- `AuditOptions.ConnectionString` and the `Themia.Modules.Audit` README now state that the audit table must
  live in the same database the unit of work writes to. Under `RequireTransaction` the row is written on
  the caller's connection against an unqualified table name, so pointing this at a separate audit database
  creates the table in one place and writes to another. Nothing can detect the mismatch at startup.


## [0.23.0] - 2026-09-06

### Added

- **`Themia.Audit`** (`net8.0;net10.0`) — framework-neutral append-only audit event log: `AuditEntry`
  with length and enum validation, unconditional JSON redaction, a Dapper store behind
  `IAuditDialect`, and the FluentMigrator schema. `AddThemiaAudit` runs the migration itself, so the
  package works without the module layer.
- **`Themia.Audit.PostgreSql` / `.SqlServer` / `.MySql`** — per-engine dialects. One table,
  `themia_audit_events`, unqualified and identical on all three.
- **`Themia.Audit.AspNetCore`** — mountable read-only dashboard with a fail-closed `Authorize`
  predicate. `ShowData` defaults to `false`, unlike the exceptions dashboard's `ShowRequestBody`:
  redaction filters by field *name*, so a secret in an unnamed field would otherwise reach the page.
- **`Themia.Modules.Audit`** (`net10.0`) — tenant resolution, transaction enlistment,
  `ITenantAuditReader`, and `AuditingIdentityObserver`. `AddThemiaAuditIdentityObserver` records all
  twelve Identity authentication events with no changes at the adopter's call sites.
- **`IIdentityEventObserver`** in `Themia.Modules.Identity.Abstractions` — a fan-out observation seam
  (`IEnumerable<T>`, every method a default no-op) covering password login, external login, all five
  refresh outcomes, logout, lockout and user mutation. `IAuthenticationHooks`,
  `IExternalAuthenticationHooks` and `IUserLifecycleHooks` are unchanged and keep `Deny()`; they are
  single-registration policy seams and cannot also fan out.
- **`IAmbientConnectionAccessor`** in `Themia.Framework.Data.Abstractions`, implemented in
  `.EFCore` and `.Dapper` — exposes an open unit of work's connection and transaction to code outside
  the data layer without it touching a raw connection.
- `LogoutContext.UserId` and `IRefreshTokenService.ResolveOwnerAsync` (default-null, so existing
  implementations are unaffected) — together these attribute a logout, and a detected refresh-token
  reuse, to the owning account.

- `AuditDashboardOptions.ScopeQuery` — a `Func<HttpContext, AuditQuery, AuditQuery>` that rewrites the
  query after authorization, so a host can pin the dashboard to one tenant. `Authorize` returns `bool`
  and can only admit or refuse a request; without this hook a viewer could read another tenant's rows by
  editing `?tenant=` in the URL.
- `IIdentityEventObserver.OnUserMutationRefusedAsync` and `UserMutation.Created` — account creation and
  refused mutations previously raised nothing, so an administrator creating an account left no audit row.

  **Three seams that had shipped with zero implementations now have one**: `IAuditLogService` and
  `AuditEvent` (`0.2.0`), `IAuthenticationHooks` (`0.5.1`), and
  `IUserLifecycleHooks.OnUserMutatedAsync` (`0.20.0`).

  This release does **not** include an entity change log — per-row `CREATE`/`UPDATE`/`DELETE` with
  field-level old→new values. That is a different record shape and the only part that hits the
  EF/Dapper change-tracking fork; it is scoped for `0.24.0` in
  `docs/superpowers/specs/2026-09-06-themia-audit-design.md` §15.

### Fixed

- **`Themia.Audit` — `occurred_at` was corrupted on MySQL by the reading process's UTC offset.** MySQL
  returns `DATETIME(6)` as a `DateTime` with `Kind=Unspecified`, and .NET's explicit
  `DateTime` → `DateTimeOffset` conversion treats `Unspecified` as local time. Every row read on a
  non-UTC host carried a shifted timestamp. The first fix registered a Dapper `ITypeHandler` in
  `AuditStoreEngine`'s static constructor, which mutates Dapper's **process-wide** type-handler registry
  — every other `DateTimeOffset` materialization in the host (an adopter's own Dapper repositories
  included) would then be silently reinterpreted too. Rescoped to `AuditStoreEngine`'s own column
  mapping instead: the row DTO reads `occurred_at` as `object`, and this store converts it itself, so no
  other code in the process is affected. Writes are unaffected and PostgreSQL and SQL Server were never
  affected. Found by widening a round-trip test that had covered 12 of 15 columns while being named for
  all of them.

### Security

- **`Themia.Audit` — redaction matched property names exactly rather than by substring, and a
  pre-serialized `string` payload skipped it entirely.** `newPassword`, `currentPassword`,
  `client_secret` and `id_token` were written unredacted while the API was named `AddPattern` and
  documented as matching. Matching is now substring-based and case-insensitive, and a `string` payload is
  rejected — `JsonSerializer.Serialize` turns one into a JSON string literal, which the redactor walks as
  a bare root with no properties.
- **`Themia.Modules.Audit` — `ITenantAuditReader` fell back to an unfiltered, cross-tenant read** when no
  tenant was ambient, because `TenantId = null` means "no filter" in `AuditQuery`. That is the default
  state for any host without tenant infrastructure. It now throws and points at `IAuditStore.QueryAsync`
  as the deliberate cross-tenant path.
- **`Themia.Modules.Identity.AspNetCore` — logout could skip revocation entirely.** The first fix made
  the owner lookup failure-tolerant, but resolved the owner *before* revoking and only swallowed
  exceptions other than `OperationCanceledException` — so a client that POSTs `/logout` and immediately
  disconnects (the most likely failure on a logout) still propagated past the lookup and skipped
  `RevokeAsync`, leaving the refresh token valid. Revocation now runs first; attribution is resolved
  afterward (the token row is only marked revoked, not deleted, so the owner is still resolvable).
- **`Themia.Exceptional.AspNetCore` — the dashboard stylesheet was served without authorization, and no
  dashboard response was marked uncacheable.** `GET {mount}/dashboard.css` returned `200` with content
  while every sibling route returned the route-hiding `404`, so an unauthenticated request confirmed the
  dashboard's mount point. Separately, `PreventCaching` was applied only to rendered HTML, so a shared
  proxy or CDN could store an authorized response and serve it to an unauthenticated caller — with
  `Authorize` never running — and could serve a cached deny-`404` back to a legitimate administrator.
  The stylesheet now passes the same `Authorize` gate (denying with a bare `404`, never `OnDenied`, which
  would redirect a subresource request to a login page), every response including the deny path carries
  `no-store` plus `Vary: Cookie, Authorization`, and the headers are reapplied after `Response.Clear()` in
  the `OnDenied`-throws fallback. No exception data was exposed; the disclosure was of the mount point.
  Found while building the audit dashboard from this package as a template.
- **`Themia.Modules.Audit` — an over-long login identifier silently deleted its own audit row.**
  `AuditingIdentityObserver` mapped the raw, client-supplied identifier straight into `ActorName`
  (`OnLoginFailedAsync`/`OnLoginDeniedAsync`) or `EntityId` (`OnExternalLoginFailedAsync`/
  `OnExternalLoginDeniedAsync`, from the external-login route's `{provider}` segment), and
  `AuditEntry.Validate()` rejects anything over its column width. `LoginAsync` never bounds the
  identifier's length, so a caller padding a brute-force attempt past 256 characters made `Validate()`
  throw, which `AuthenticationFlow.RaiseAsync`'s catch-all swallowed — no `LOGIN_FAILED` row was ever
  written, letting an attacker turn off the audit trail for their own attack. The design rule behind this
  (adopter-named fields are rejected on overflow) was wrong for these four fields: they carry **untrusted**
  input, where rejecting loses the event entirely — strictly worse than truncating. These four call sites
  now clip to the column width and mark the clip (`…[truncated]`) before the entry is built; rejection is
  kept for the fields application code itself supplies, where an over-length value is a programming error.
- **`Themia.Audit.AspNetCore` — `AuditDashboardOptions.ScopeQuery` did not apply to the detail route.**
  It was added so a host could pin a viewer to one tenant, but only `HandleListAsync` applied it —
  `HandleDetailAsync` fetched any row by `event_uid` regardless of scope, so a viewer scoped to one
  tenant could still read every other tenant's row (actor, IP, user-agent, `Data`) by requesting its
  `event_uid` directly; uids leak through API responses, logs and correlation ids. The detail route now
  runs `ScopeQuery` against an empty query and checks the fetched row against every filter it sets,
  returning the same route-hiding `404` on a mismatch as an unknown `event_uid`.

## [0.22.1] - 2026-09-06

### Fixed
- **`Themia.Imaging` crashed at the first decode in a Linux container** (coord #0110, propertiezy
  filing). The package now ships `SkiaSharp.NativeAssets.Linux`, so it works everywhere out of the box.

  Two separate defects were in play, and only fixing both closes it.

  **The nuspec lied.** The csproj referenced managed `SkiaSharp` only, and the README said so — yet the
  packed nuspec carried `SkiaSharp.NativeAssets.macos` as a direct dependency. SkiaSharp declares those
  natives transitively for every modern target framework, and this repo enables
  `CentralPackageTransitivePinningEnabled`, which promotes a pinned transitive into a direct dependency
  of the produced package. `SkiaSharp.NativeAssets.Linux` had a `PackageVersion` entry that nothing
  referenced, so it was never pinned and never shipped. Now suppressed with `PrivateAssets="all"`.

  **Suppressing it would not have been enough** — and this is the part worth reading, because the first
  fix looked complete. A consumer restoring the package still receives macOS and Win32 natives *from
  SkiaSharp itself*: roughly 83 MB nobody asked for. So a developer's Mac still worked, the package still
  looked self-contained, and the container still threw. Verified by restoring a fresh consumer project
  against the corrected package and reading its assets file, not by reasoning about it.

  **So the "native codec is a host decision" principle is reversed**, deliberately. It was already lost
  upstream: SkiaSharp forces two of the three platforms on everyone and leaves opt-in exactly one —
  Linux, the platform every deployment runs. Being neutral about that one platform bought nothing and
  cost a production crash that no developer machine could reproduce. Linux natives add 55.7 MB for hosts
  that never run Linux; that is the price of the footgun going away. The README's guidance is rewritten,
  including why the old advice is no longer correct.

  Pinned by `ImagingPackTests`, which runs a real `dotnet pack` and asserts the nuspec's dependency list
  exactly, plus a separate assertion that no macOS or Win32 native package appears in *our* declaration —
  so a future re-promotion by transitive pinning fails with the disease named rather than as a generic
  "the list changed". Verified able to fail.

## [0.22.0] - 2026-09-05

### Added
- **`Themia.Framework.Data.Sequences` — atomic, tenant-scoped document numbering.** Realises DECISION #2,
  porting the proven allocator from `Idevs.Net.CoreLib` and dropping its Serenity storage. Allocation runs
  in its **own** transaction so the number survives the caller's rollback: gaps are normal, duplicates are
  catastrophic. Both consumers need this for the PromptPay `BillRef1` running number and for Thai tax
  invoices, which are numbered sequentially by law (coord #0052, #0055).

  **One package, no engine split.** The allocator binds to no ORM — it needs a `DbConnection` and
  per-engine locking SQL — so unlike Identity and Challenges there is nothing to split along. Engine is
  chosen at runtime by an enum, following `Themia.Data.Migrations`.

  **There is no null-tenant fallback, and that is the point.** `NextAsync` throws when there is no ambient
  tenant; the host-level counter is reachable only through the explicit `Host` overloads. Background work
  only has a tenant if it opted in (`BackgroundTenantScope.Begin`), and invoice generation is the
  canonical scheduler job — mapping a missing tenant onto the host row would have let one lost scope draw
  every tenant's numbers from a single shared counter, with nothing reporting it. `NotificationOutboxDispatcher`
  already carries a forward-note about the identical shape.

  `tenant_id` is `NOT NULL` with `''` for host-level, a correction to §F: no engine permits a NULL column
  in a primary key, and the surrogate-key-plus-UNIQUE alternative has engine-divergent NULL semantics —
  PostgreSQL admits many NULL rows where SQL Server admits one, which would mean two allocators for one
  host sequence. `TenantId`'s constructor rejects whitespace, so no real tenant can collide with `''`.

  Does **not** guarantee gapless numbering and cannot: the value is allocated before the caller commits.
  Stated in the README because a regulator requiring an unbroken run needs a different mechanism.

  **`sequenceKey` is now rejected outright past 100 characters**, on every engine, matching the
  `sequence_key` column width. Without this, MySQL's seed insert (see below) was the only place that
  would have silently truncated an over-length key into the wrong bucket; this guard closes it for
  PostgreSQL and SQL Server too, before any SQL runs.

### Fixed
- **MySQL's `EnsureSequenceAsync` no longer uses `INSERT IGNORE`.** `IGNORE` downgrades a whole class of
  errors to warnings — duplicate key, data truncation, `NULL` into a `NOT NULL` column, out-of-range —
  regardless of `sql_mode`, not just the duplicate-key case the seed needs to swallow. Replaced with
  `INSERT ... ON DUPLICATE KEY UPDATE next_value = next_value`, a genuine no-op on collision that leaves
  truncation and `NOT NULL` protection intact. Same rationale already applied to `MySqlChallengeDialect`
  and `MySqlInboxAdmission`.

## [0.21.4] - 2026-09-04

### Added
- **The outbox carries per-message email options.** `NotificationRequest` gains `Cc`, `Bcc`,
  `PlainTextBody` and `Headers`, and `Themia.Modules.Notifications` persists them so a *queued* message
  can use what 0.21.2/0.21.3 gave a *direct* send. Until now `NotificationRequest` had no such
  properties, so mail enqueued through the module could not name its SES configuration set or carry a
  text alternative — noted as a gap on coord #0104 when `Headers` shipped.

  **One JSON column, `delivery_options`, not four typed ones.** The claim path in each engine dialect
  maps its result with a *positional* tuple; four extra columns would put five consecutive `string?`
  values side by side, where swapping `cc` and `bcc` compiles, passes any test that checks only "the
  copies arrived", and sends the blind copies visibly. A JSON object names its fields, so that swap is
  unrepresentable — and a fifth option later needs no migration. `NotificationDeliveryOptions` is the
  only place the shape is known; the dialects carry an opaque string.

  The column is `NULL` — not `"{}"` — when a message sets none of the four, so a request that ignores
  this feature writes exactly the row it wrote before. `ClaimedOutboxRow`'s new parameter is optional
  for the same reason.

  Options ride every outbox row a request produces, including channels with no copy or header concept;
  their senders ignore them, as `LoggerEmailSender` already does. In-app notifications are written
  directly and never touch the outbox.

### Fixed
- **The outbox dispatcher now treats a corrupt or poisoned row as permanent, not transient.**
  Rehydrating a row re-runs `NotificationMessage`'s validation, so a stored header carrying CR/LF cannot
  enter through the outbox any more than through a direct send — but the two exceptions that check
  raises, `JsonException` (the column is not valid JSON) and `ArgumentException` (a stored value fails
  validation), were not in the dispatcher's permanent-failure clause. They would have escaped it, and
  the drainer would have retried a row whose content is fixed, to the attempt cap, before dead-lettering
  it anyway with five times the log noise.

  Worth stating plainly because it is this codebase's recurring shape: omitting them would not have
  failed a build or a test. It is the same mistake `NotConfigured` once made, in a new place.

## [0.21.3] - 2026-08-30

### Added
- **`NotificationMessage.Cc` and `.Bcc`** — typed carbon-copy recipients (`IReadOnlyList<string>?`),
  honoured by `SmtpEmailSender`. No `Bcc` header is written, so visible recipients cannot see the blind
  copies.

  These exist because `Metadata` promised them and never delivered (see below). They are **typed
  properties rather than `Metadata["cc"]`** deliberately: a dictionary key that silently does nothing
  when misspelled — `["CC"]`, `["c c"]` — is the same silent no-op being removed, at a smaller scale.
  Wiring only the keys the old summary happened to name would also have left its *other* example
  (`sender id`) silent, producing a dictionary where some keys work and some do not with nothing to
  tell them apart.

  Validated on assignment and copied, matching `Headers` (0.21.2): CR/LF is rejected at construction, so
  address injection cannot depend on whether the host registered SMTP, and mutating the caller's
  `List<string>` afterwards cannot smuggle an entry past the checks. Address **format** stays
  `MailAddress`'s job — a malformed entry raises `FormatException` at send, which
  `NotificationOutboxDispatcher` already maps to `DispatchResult.Permanent`, so it dead-letters on the
  first attempt rather than burning the retry cap.

  Pinned by test, because it is the difference between "bcc is hidden" and "bcc is hidden *on the
  wire*": pickup-directory delivery names every envelope recipient in `X-Receiver`, so a `.eml` written
  to disk **does** disclose the blind copies. A message handed to a real SMTP server does not.

- **`NotificationMessage.PlainTextBody` — the text/plain alternative.** When set, `SmtpEmailSender` emits
  `multipart/alternative` carrying both forms and the client picks. Previously the package could send
  HTML **or** text per deployment (`SmtpEmailOptions.IsBodyHtml`) but never both, so an HTML mail had no
  fallback for a text client and no text part for spam scoring to find — which matters most to a sender
  that has just gone to the trouble of separating its reputation streams.

  `text/plain` is emitted **before** `text/html`: RFC 2046 orders alternatives by *increasing*
  preference, so the richest form goes last. Reversed, a client honouring the order shows plain text to
  everyone.

  Setting it **declares `Body` to be the HTML form and so ignores `IsBodyHtml`.** Honouring that flag
  here would let one deployment-wide setting silently discard the alternative on precisely the hosts
  likeliest to have set it wrong — a config value turning a per-message choice into a no-op is the shape
  this release is removing, not adding. `Body` is also left unset on the `MailMessage`, because
  `System.Net.Mail` writes it as a *third* part alongside the views.

  Rendered through the template renderer on the same rule as `Subject` (when it contains `{{`). Both are
  caller-written and both reach the recipient, so an unmerged token leaks either way — and it would leak
  in the part HTML-capable clients never display, where nobody would notice.

### Deprecated
- **`NotificationMessage.Metadata` is `[Obsolete]`.** It shipped in the package's first release,
  documented as *"Optional channel/provider metadata (e.g. cc, sender id)"*, and has been read by
  **nothing** ever since — no sender, no dispatcher, no store, no test. Setting it has always been
  silent, which is the failure class of coord #0057. Both uses its own summary named now have real
  homes: the carbon copy is `Cc` / `Bcc`, a provider directive is `Headers`.

  Obsoleted rather than removed, because it is shipped public surface. **Note for consumers building
  with `TreatWarningsAsErrors`: setting `Metadata` now fails the build.** That is the intended signal —
  the alternative is continuing to send into a no-op — but it is a build break, so it is called out
  here rather than left to be discovered. Even `nameof(NotificationMessage.Metadata)` raises CS0618.

## [0.21.2] - 2026-08-29

### Added
- **`NotificationMessage.Headers` — per-message headers on the email path** (coord #0104, propertiezy
  filing). Optional, null by default, written verbatim onto the MIME message by `SmtpEmailSender`. The
  motivating case is a directive that configuration cannot express because it varies per message rather
  than per deployment: Amazon SES reads `X-SES-CONFIGURATION-SET` to decide which configuration set — and
  therefore which reputation stream and event destination — a message belongs to. The alternative is a
  default configuration set on the SES identity, which applies one to *every* message from the domain, so
  transactional and marketing mail share a complaint rate and a campaign can take passcode delivery down
  with it.

  **Validated on assignment, not inside the SMTP sender.** A header carrying `\r\n` ends the header and
  appends arbitrary headers — and after a blank line, an arbitrary body — so any consumer deriving a value
  from user input turns this feature into a way to add `Bcc` recipients to someone else's mail. Validating
  in `SmtpEmailSender` would mean the injection is caught only when SMTP happens to be the registered
  provider: a dev box on the logger stub would accept the same payload silently, and the guard would hold
  or not depending on deployment. Rejecting in the `Headers` init accessor makes it unreachable by *any*
  sender. CR/LF is rejected rather than stripped, so the caller learns at the call site.

  Also refused: the headers the sender writes itself — `To`, `From`, `Subject`, `Date`, `Message-ID`,
  `MIME-Version`, `Content-Type`, `Content-Transfer-Encoding`. The request assumed one failure mode here
  ("duplicating them produces messages some receivers reject"); probing `System.Net.Mail`'s actual pickup
  output found **three**, all silent: the sender's value wins and the caller's is dropped (`To`, `From`,
  `Subject`, `Date`, `MIME-Version`, `Content-Type`); the caller's value wins and replaces the generated
  one (`Message-ID`); or both are written and the message carries two conflicting headers
  (`Content-Transfer-Encoding`). Rejecting all eight is the only outcome that reports anything. Names must
  be printable ASCII without `:` or whitespace (RFC 5322 field-name), which subsumes the blank-name and
  CR/LF-in-name cases.

  The dictionary is **copied** on assignment. `IReadOnlyDictionary<,>` is read-only through that interface
  only — a caller holding the underlying `Dictionary<,>` could mutate it after the checks ran and walk an
  injected value straight into the MIME message, which would have left the guard nominal rather than real.

  Senders with no header concept (`LoggerEmailSender`, `LoggerSmsSender`, SMS/push providers) accept the
  property and ignore it. A consumer sets it unconditionally, so throwing there would turn running without
  a configured provider — a state Themia documents as supported — into a crash.

  **Not covered: the outbox path.** `NotificationRequest` has no `Headers`, so a notification enqueued
  through `Themia.Modules.Notifications` cannot carry one. That is a missing feature rather than a silent
  drop — there is no property to set, so it does not compile rather than sending a header-less message —
  and it needs an `outbox_messages` column plus a migration across three engines. File it if a consumer
  needs headers on queued mail.

## [0.21.1] - 2026-08-29

### Fixed
- **A package's `README.md` is now inside its nupkg**, so it renders on nuget.org. No Themia package
  set `PackageReadmeFile`, so every README lived in the repository and nowhere a consumer browsing the
  package would meet it — which defeated the point of coord #0101's request that the ImageSharp licence
  finding go somewhere visible rather than into a props comment. Five packages carry a README today
  (`Themia.Imaging`, `Themia.Totp`, `Themia.WebAuthn`, `Themia.PromptPay`, `Themia.Modules.Identity`)
  and all five now ship it.

  Conditional on the file existing rather than set for every project: `PackageReadmeFile` pointing at a
  file that is not there **fails** the pack instead of warning, and 67 of the 72 packages have no README
  yet. A package that gains one later needs no per-project opt-in. Verified by packing the whole
  solution: 72 packages, 0 errors, README present in exactly those five.

## [0.21.0] - 2026-08-27

### Added
- **`Themia.Imaging` — neutral image-processing core** (coord #0101, propertiezy filing, ezy-assets'
  implementation). Downscale, bake in EXIF orientation, drop metadata, re-encode. Pure computation,
  `net8.0;net10.0`. Ported from ezy-assets' production `SkiaSharpImageProcessor` rather than
  redesigned — the pre-decode budget, the power-of-two subsample, the orientation matrix for all eight
  origins, and the disposal that checks for aliases before disposing.

  **The decompression-bomb guard is why it is a package.** An upload byte-limit bounds the *encoded*
  size and says nothing about the decoded one: this package's own fixture is a **48-byte** PNG
  declaring 12000×12000 that decodes to 144 MB, and at 30000×30000 it still costs nothing on the wire
  and decodes to ~900 MB. An endpoint with a 10 MB limit accepts it, looks fully guarded, and OOMs the
  box. The pixel count is read from the codec header and checked before anything is decoded.

  Four properties propertiezy named as "each has a wrong answer that still returns a valid image", all
  four now asserted — and three of them verified by breaking the implementation and watching the test
  go red, not by reading it:

  - **The budget is checked before the decode, not after.** A test asserting "a 12000×12000 PNG is
    rejected" passes either way. The one here asserts it is rejected *without the process growing*, and
    it is the only test in the suite that fails when the guard is moved after the decode.
  - **Metadata is gone** — GPS included, which on a listing photo is the property's location and often
    the seller's home.
  - **Orientation is baked into the pixels, not dropped.** Stripping metadata and honouring it are
    opposite operations on the same field. All eight EXIF origins, end to end, against JPEGs whose EXIF
    segment the test suite writes by hand — SkiaSharp's encoder emits none, so a round-tripped fixture
    can carry none and a suite built on one proves nothing. Dropping the orientation call fails seven
    of the eight (the eighth is the upright case, where it is a no-op).
  - **Never upscales.**

  **Two limits stated rather than discovered later.** The subsample only applies to JPEG and WebP —
  Skia cannot scale a PNG decode, so for PNG the budget is the only bound and the default 100 MP is a
  ~400 MB decode; a test pins that so the claim cannot drift. And the decode targets **sRGB
  explicitly**: omitting the destination colour space is not "keep the source's", it is "perform no
  transform and write no profile", which lands a Display P3 photo — what an iPhone shoots by default —
  as untagged, desaturated bytes (measured: `#ea3323` instead of `#ff0000`).

  **Managed `SkiaSharp` only.** Native assets are a host decision keyed to the RID the host runs on —
  `SkiaSharp.NativeAssets.Linux` in the container, `.macos` for local development — so shipping one
  RID's binaries from a neutral package would force them on every consumer. No engine split: there is
  one codec, not a choice of three.

  **Licence, recorded in the README rather than a props comment:** SixLabors.ImageSharp v4 requires a
  paid licence for commercial use and fails the build. SkiaSharp 4.151.1 is MIT — verified on the
  *published* nuspec, not the repo's LICENSE file, because ImageSharp kept an Apache-2.0 repo while its
  package went commercial.

## [0.20.0] - 2026-08-27

### Added
- **`Themia.WebAuthn` — WebAuthn/passkey ceremonies** over Fido2NetLib 4.0.1 (MIT). Neutral,
  `net8.0;net10.0`. Registration and authentication, with the two guards an integration omits:

  - **The challenge is single-use.** `IWebAuthnChallengeStore.TryConsumeAsync` is an atomic
    get-and-delete. The library verifies a response against the options it was issued with but stores
    nothing, so an integration that keeps those options anywhere reusable accepts the same signed
    response twice — and both sign-ins succeed.
  - **The signature counter must move forward** (`SignCounterPolicy`, WebAuthn §7.2 step 21). A counter
    that does not advance means two authenticators are answering for one credential. The library
    reports the value and takes no position; an integration that ignores it looks entirely healthy,
    because the cloned sign-in succeeds too. Both-zero is permitted — many platform authenticators do
    not count, and rejecting that would lock out every such user on their second sign-in.

  There is no default challenge store and `AddThemiaWebAuthn<TChallengeStore>()` takes one as a
  required type parameter, for the same reason as `AddThemiaTotp`. **On a store that does not expire
  on its own, the TTL must be a predicate inside `TryConsumeAsync` and not only in a sweep** — Redis
  expires the key itself, SQL expires nothing, and `DELETE … WHERE id = @id RETURNING …` hands back a
  challenge from last week while the `ttl` argument silently means nothing. Documented on the
  interface, raised by ezy-assets on coord #0103.

  **Not included:** credential storage (the public key, its counter and the user it belongs to live in
  your users table), and attestation via the FIDO metadata service — a synced passkey cannot be
  meaningfully attested, and requesting it would put a network call in every registration.

  **`Themia.Totp` is not superseded by this.** They solve different problems: TOTP is a second factor
  beside a password and stores a **shared** secret, so a database breach yields working codes; a passkey
  replaces the password, stores only a **public** key, and is bound to an origin so it cannot be phished
  in real time. Passkeys still need a fallback, which is what TOTP remains good for.

## [0.19.0] - 2026-08-26

### Added
- **`IUserLifecycleHooks` — refuse or observe every change to a user's credential state**
  (`Themia.Modules.Identity`, coord #0099). `IAuthenticationHooks` covers the login lifecycle only, so
  an app holding a rule keyed on credential state — "this account must keep one usable way to sign in",
  "you cannot remove the last administrator", "this user still owns open invoices" — could enforce it
  only by owning every call site, which is the coupling the module exists to remove.

  A before-hook guards **all seven** mutations (`SetEmail`, `ConfirmEmail`, `SetPhoneNumber`,
  `ConfirmPhoneNumber`, `SetPassword`, `SetActive`, `Delete`), not the three the request named: a seam
  covering three of seven reads as covering all seven, and the paths nobody wired fail silently.
  `OnUserMutatedAsync` reports what was applied. Every method has a default implementation, so an
  adopter overrides only what they care about, and the module registers a permissive default with
  `TryAdd` so an implementation registered first survives.

  A before-hook runs before the module touches any entity and before its unit of work opens; it must
  not save or open a transaction on the same scoped connection. See the module README.

### Changed
- **(breaking)** The seven `IUserService` mutations now return `UserMutationResult` instead of `bool`,
  `SetEmailResult`, or `SetPhoneNumberResult`. A hook's refusal needs to reach the caller *with its
  reason*, which no `bool` can carry; one shared result type means the reason is reachable from every
  mutation rather than the two that already had an enum. See [MIGRATION.md](MIGRATION.md).

### Removed
- **(breaking)** `SetEmailResult` and `SetPhoneNumberResult` — subsumed by `UserMutationOutcome`.

## [0.18.0] - 2026-08-26

### Added
- **`Themia.Totp` — neutral TOTP core (RFC 6238)** with the single-use replay guard (coord #0094).
  Secret generation, `otpauth://` provisioning URIs, and verification. Pure computation: no HTTP, no
  I/O, no data peer. `net8.0;net10.0`. Two consumers asked for it (ezy-assets and propertiezy) and
  neither takes `Themia.Modules.Identity`, so nothing here binds to a users table.

  **The replay guard is the reason it exists.** A TOTP code stays valid for its entire step — 30
  seconds by default, up to 90 with a ±1-step tolerance — so an implementation that only asks whether
  a code matches the window is self-consistently correct and still lets an observer replay it for the
  rest of that window. Every test written from the RFC's description passes without the guard.

  Three things a reimplementation gets wrong, each pinned by a test:

  - The store consumes the step the code **matched**, not the step the clock is on. With a tolerance
    the two differ, and recording the current step admits the same code again one step later — the
    guard passes its own test without closing the window.
  - **The guard is monotonic, not set membership.** `ITotpReplayStore.TryAdvanceAsync` accepts a step
    only when it is strictly higher than every step already accepted for that credential. Recording
    "step S was used" stops the same code twice and still admits an older captured code after a newer
    login: the observer's code for S is presented at S+1, where a ±1 window still covers S and nothing
    consumed it. The method is named for the semantic because the set-membership version reads as
    correct — the first implementation written for this package's own tests was that version.
  - It is a single atomic compare-and-set rather than a check followed by a record, which would race
    between the two calls.

  **There is no default replay store, and `AddThemiaTotp<TReplayStore>()` takes one as a required type
  parameter.** An in-memory default holds nothing on a second instance, so every verification would
  report correct with the replay window wide open — coord #0057's failure (`LoggerEmailSender`
  reporting success without sending) applied to a security control. A type parameter rather than a
  registration-time check, because a check would fail for a caller who registers their store
  afterwards, which is the ordering trap coord #0100 reported.

  Verification takes an injected `TimeProvider`, and the package is pinned against RFC 6238's full
  Appendix B vector table for SHA-1, SHA-256 and SHA-512. Each vector supplies the time as an
  **instant** and lets the package derive the step, so the step arithmetic is under test rather than
  supplied — coord #0068's lesson, where a golden vector handed a literal timestamp could never catch
  a formatter emitting the wrong shape.

  **The package never stores a secret.** Generation and the URI belong here; persistence and
  encryption at rest stay with the consumer, as the key material does for
  `Themia.AspNetCore.DataProtection`.

  Its README documents the enrolment sequence, the page the user scans, and one trap worth knowing
  before configuring anything: **Google Authenticator and Microsoft Authenticator ignore the
  `algorithm`, `digits` and `period` parameters entirely.** A SHA-256 configuration produces a URI they
  scan happily and then every code they generate fails verification. The defaults are SHA-1 / 6 digits
  / 30 seconds for that reason.

## [0.17.1] - 2026-08-26

### Added
- **`ValidateThemiaCachingSerialization()` — an opt-in startup check for uncacheable response types**
  (coord #0100). A `[Cacheable]` request whose response type the configured serializer cannot handle
  is never cached, and until now that was only discoverable when the first request of that particular
  query ran — long after the deploy, for a query that is hit rarely. The check logs a single `Error`
  naming every affected request. It **never stops the host**: such a request still answers correctly,
  and a deployment that runs today keeps running.

  It reads the service collection when the host starts rather than when it is registered, so it works
  whether it is called before or after your handlers.

- **`ISerializationProvider.CanHandle(Type)`** — a default interface method returning `true`, so
  existing implementations are unaffected and a provider that cannot answer never raises a false
  alarm. `MessagePackSerializationProvider` overrides it by asking its resolver for a formatter,
  walking generic arguments as well as the type itself: `IReadOnlyList<T>` *has* a formatter, so
  checking only the outer type reports a collection of contract-less records as serializable when
  serializing it throws. `JsonSerializationProvider` does not override it — its reflection serializer
  handles essentially anything.

- **`CacheSerializationException`**, thrown by both serialization providers, carrying the rejected
  type and the provider name. It derives from `InvalidOperationException`, which is what the providers
  threw before, so existing `catch (InvalidOperationException)` handlers are unaffected.

### Changed
- **A serializer rejecting a response type is now reported as permanent, once per request type**
  (coord #0100). It was logged as `Failed to cache response for {RequestType}` on *every* request,
  which reads as transient and flooded hot paths. It now names the serializer and the response type
  and says the response will **never** be stored. Other cache faults keep the per-request warning —
  for a connection or timeout fault the repetition is the signal.

  **Observable:** if you alert on the old message text, it no longer appears for serialization
  failures, and the replacement fires once per request type per process rather than per request.

- **`AddThemiaCaching()` now documents that the MessagePack default constrains your model types** —
  MessagePack needs a contract, and a value declared as an interface (`IReadOnlyList<T>`) cannot be
  serialized at all. Plain positional records returned through an interface, which is ordinary modern
  C#, are rejected. Use `UseJsonSerialization()` for those.

### Fixed
- **The caching pipeline now has a test that drives it through a real serializer.** Every existing
  test in that area used a fake cache provider that stores objects directly and never serializes, so
  nothing in the suite could observe a serializer rejecting a response type — which is how this
  reached a consumer.

## [0.17.0] - 2026-08-24

### Added
- **`Themia.Data.Probes` — a boot-time PostgreSQL schema probe** (coord #0088). New neutral package
  (`net8.0;net10.0`, no database driver and no FluentMigrator dependency — the caller supplies the
  connection). Its `IHostedService` runs one `to_regclass` query per table at host startup and throws
  `SchemaVisibilityException` when a table a Themia store addresses unqualified does not resolve
  through the connection's `search_path`.

  Registered by five packages: `Themia.AspNetCore.DataProtection.PostgreSql`,
  `Themia.Exceptional.PostgreSql`, `Themia.Challenges.PostgreSql`, `Themia.Messaging.PostgreSql`, and
  `Themia.Modules.Pdf` (the last gated at run time by `IDatabaseProvider`, because it serves every
  engine from one assembly).

  The probe asserts only that an identifier **resolves** — never that it resolves to `public`. Themia
  cannot know which schema a table should be in: a consumer on `runMigration: false` owns its own
  migration and may legitimately place the table elsewhere. A connection failure warns and continues,
  deliberately: host startup must not become a database-liveness gate.

### Changed
- **(breaking) A host whose Themia table is off the `search_path` now refuses to start** (coord #0088).
  Previously this surfaced as `42P01` on first use of the store — for Data Protection, a user's first
  request needing an auth cookie, not the deploy. See [MIGRATION.md](MIGRATION.md#0170).
- **The fifth golden vector `lead-post-thai-multiline-body` is now `confirmed`** (coord #0068, #0069).
  Both peers reproduced its signature independently: ezy-assets three ways, one of them a Python
  implementation written from the documented rule rather than transcribed from any C#; propertiezy
  recomputed all five canonical strings and signatures independently of its own signer. A vector Themia
  generated and Themia verified proved only that Themia agrees with itself.

  Its comment previously claimed the vector pins Thai payloads on this channel. Narrowed, per
  propertiezy's finding: `System.Text.Json` escapes a newline to `\n` whatever the encoder, so **no .NET
  producer can emit that body** — it is a **verifier** conformance case (a hand-built body, a non-.NET
  producer or a rewriting proxy can deliver one). The decoded body is deliberately not parseable JSON,
  which is the point: the newline must be read as data, not as a fifth canonical field.

  **Consumers must re-copy the fixture** — `status` and two comments changed, so a byte-identical drift
  guard will fail until they do. No signed field moved.

### Fixed
- **The `themia-hmac-v1` timestamp rule is now stated as two rules, and the second one is tested**
  (coord #0068). A sender MUST emit the trailing `Z` form; a verifier MUST sign the literal header value
  it received, never a reformatted one. The second is what keeps an off-spec `+00:00` sender working —
  ezy-assets shipped one to production for two and a half weeks and nothing failed, because both
  verifiers echo. A verifier that normalises before signing would 401 every request from that sender:
  total, permanent, and indistinguishable from a rotated secret. Themia's verifier already behaved
  correctly; **nothing pinned it**, so a future refactor could have removed it silently.

## [0.16.2] - 2026-08-22

### Fixed
- **`data_protection_keys.created_at` now has a server-clock UTC default** (coord #0096). The column has
  always been `NOT NULL` with no default, which is invisible to Themia — every dialect supplies the value
  explicitly — and visible to anyone else. A consumer who created the table before adopting the module may
  have declared a default, and the adopt-if-exists guard takes either shape without comment, so whether an
  `INSERT` omitting `created_at` succeeds depended on which of two histories a database happened to have,
  with nothing recording which.

  A new forward-only migration rather than an edit to the deployed one, so fresh and upgraded databases
  end in the same state. **UTC on every engine** — `now() AT TIME ZONE 'utc'`, `UTC_TIMESTAMP()`,
  `SYSUTCDATETIME()` — matching what each dialect already writes. A local-clock default such as
  PostgreSQL's bare `NOW()` would be worse than none: local timestamps mixed into a column whose existing
  rows are UTC are indistinguishable afterwards.

### Added
- **(breaking) `ThemiaMigrations.Run` refuses a `Themia.*` migration assembly built from a different
  major.minor than the runner** (coord #0085). A production image held `Themia.Data.Migrations` 0.16.0
  driving `Themia.AspNetCore.DataProtection` 0.15.0: the newer runner started an empty per-assembly
  ledger and replayed a 0.15 migration that had no adopt-if-exists guard, so the host crash-looped on
  `CREATE TABLE`. Themia ships every package at one version precisely so that cannot happen, and nothing
  enforced it.

  **It arises without anyone doing anything wrong.** The affected consumer had no lock file. Under
  central package management with `CentralPackageTransitivePinningEnabled`, only `…PostgreSql` was a
  direct reference and the core arrived transitively; a grouped dependency-bot PR raised nine Themia
  entries and left that one behind, so pinning held the core at the un-raised version. **Nothing was
  downgraded** — a package was merely never raised — so NuGet emits no warning and restore, build and
  tests are all green. The mismatch exists only in the image, first observable as a boot crash.

  Marked **(breaking)** because an application in that state stops booting where it previously started
  and then failed: the failure moves to a startup error naming both versions. Patch differences are
  allowed, and **assemblies that are not `Themia.*` are never checked** — passing your own migration
  assembly to `Run` is the supported way to use it. The check reads two attributes and opens no
  connection.

## [0.16.1] - 2026-08-22

### Fixed
- **Four migration assemblies were not replay-safe, so the 0.16.0 upgrade crash-looped any host taking
  them** (coord #0096). 0.16.0 moved every Themia migration onto a per-assembly ledger, which starts
  empty on an existing database and therefore replays each migration exactly once — safe only because
  every migration was said to check for what it creates. `Themia.Modules.Identity`,
  `Themia.Modules.Notifications`, `Themia.Modules.Storage` and `Themia.Modules.Export` guarded only the
  **schema** they create and then created their tables unconditionally, so the replay failed
  `CREATE TABLE` with 42P07 and the host died at boot. `Themia.Scheduling` had guarded each object
  individually and was never affected; neither were the assemblies that create no schema of their own.

  **Nothing pinned the claim.** `Applying_twice_is_safe` is named for this case and cannot reach it: its
  first pass records the version in the ledger, so FluentMigrator skips the migration on the second and
  `Up()` is never re-entered — it tested the runner's idempotence, not the migration's. The new
  `LedgerlessReplayTests` drops the ledger between the two passes, which reproduces the upgrade state
  without installing the old package, and it failed for exactly those four assemblies before the fix.

## [0.16.0] - 2026-08-13

### Fixed
- **(breaking) Themia migrations no longer share the consumer's `VersionInfo` table** (coord #0078).
  Each migration assembly now records itself in `themia_version_<assembly>`.

  `ThemiaMigrations.Run` configured no version table, so every Themia migration recorded itself in
  FluentMigrator's default `VersionInfo` — **the same table the consumer's own runner uses.**
  FluentMigrator skips any version already listed and neither runner can see the other's assemblies, so
  a duplicate version number made one migration of the pair **a silent no-op**: no exception, no log
  line, no failed deploy, and a missing table discovered whenever something first touched it.

  ezy-assets lost `data_protection_keys` to this in production for fifteen days, and reproduced it
  against a real PostgreSQL rather than reasoning about it. Both sides number `yyyyMMddNNNN`, so a
  collision needs only two teams writing a migration on the same day — and a deployed number is frozen,
  because migrations are forward-only.

  **Themia also collided with itself, which nobody had noticed.** `Themia.Exceptional`'s
  `AddRequestContextColumn` and `Themia.Modules.Notifications`' `NotificationsSchemaMigration` both
  carried `202606220001`, so a host taking both packages silently lost one of them with no consumer
  involved at all. A ledger per assembly makes a repeated number across modules mean nothing.

- **Every Themia migration is now replay-safe.** The new ledger starts empty on an existing database, so
  each migration is replayed exactly once on upgrade. Every one of them now checks for what it creates
  and adopts it instead — which is also what **self-heals** a migration a version collision had already
  skipped: where the object genuinely does not exist, the replay creates it.

  A backfill (copying known version numbers out of `VersionInfo`) was considered and rejected: in
  ezy-assets' production state the row exists while the table does not, so a backfill would have marked
  the skipped migration applied and made the missing table permanent.

### Security
- **Pinned `SSH.NET` to 2026.0.0** (`GHSA-q939-rpr3-3284`, high). `ScpClient`'s recursive download honours
  server-supplied filenames, so a hostile SSH server can write outside the download directory. The
  advisory's affected range is `<= 2025.1.0` and 2026.0.0 is its first patched version — read from the
  advisory rather than inferred from the version being newer.

  Test-only exposure: SSH.NET arrives transitively through Testcontainers, which can drive Docker over
  SSH, and Themia never calls `ScpClient`. Bumping Testcontainers does not clear it — 4.13.0 is already
  the latest and still pulls 2025.1.0 — so this is a transitive pin, matching how the SQLitePCLRaw
  advisory was handled. Not suppressed: the graph is what an audit sees, and suppressing an advisory a
  pin can outrun is the wrong trade. The pin comes out when Testcontainers ships a build that pulls
  2026.x itself.

## [0.15.0] - 2026-08-08

### Added
- **Quartz clustering and a persistent execution-history store, both opt-in** (coord #0071, part 2).

  `SchedulingOptions.UseClustering` — **off by default.** Defaulting it on would add lock contention to
  every existing single-instance adopter on upgrade, with no diff on their side and nothing failing.
  `InstanceId` defaults to `AUTO`, which is what makes a duplicate id unrepresentable rather than a
  deployment detail somebody has to get right on every node forever; setting it explicitly under
  clustering now warns, because no process can observe another process's id and the configuration that
  *permits* the fault is the most that is detectable from inside one.

  `SchedulingOptions.UsePersistentExecutionHistory` — **off by default**, so adopting the package does
  not silently start writing rows to a schema an existing host never asked for. `DapperExecutionHistoryStore`
  writes to the `scheduling` schema over plain ADO.NET, behaviourally identical to the EF store and the
  in-proc one — including the oldest→newest ordering the dashboard's time axis depends on. Persisting the
  scheduler and persisting its history are separate decisions: AdoJobStore keeps triggers across a restart
  and never touched history, which is why a host can have restart-surviving schedules and a dashboard that
  still forgets.

  The unclustered warning added in the previous release now fires only when clustering is genuinely off,
  rather than whenever the store is persistent.

  **Two defects were caught by falsification rather than by review, both mine, both from asserting
  something checkable without checking it:**
  - The SQL Server leg failed on `trigger`, a reserved keyword there and not on PostgreSQL. Quoting the
    column was not enough — the `AS Trigger` **alias** needed it too, and the second error read almost
    identically to the first, so the half-fix looked like a failed fix. Running both engines is what
    surfaced it; a PostgreSQL-only suite would have shipped both.
  - The store-replacement test could not tell `TryAdd` from `Add`, because the comment justifying the
    choice was wrong: `AddThemiaQuartz` registers no history store at all — the plugin news up an in-proc
    one when DI has none. What the registration actually has to beat is `Themia.Modules.Scheduling`'s EF
    store, registered with `TryAddSingleton`; the test now stands one in.
- **`Themia.Scheduling`** — persistent Quartz.NET without an ORM (coord #0071). AdoJobStore wiring, the
  `qrtz_*` and `scheduling` schemas as FluentMigrator migrations, `UseProperties` + System.Text.Json
  serialization. **Zero EF Core packages**, asserted by a test against the build output rather than
  against the compiled assembly's references — see below.

  ezy-assets wanted persistent Quartz and could not take `Themia.Modules.Scheduling`, because the module
  dragged in `Themia.Framework.Data.EFCore` and four EF packages, into a codebase whose README says
  "No: EF Core" and whose every data call would be flagged by the tenant-isolation analyzer that peer
  brings. They asked whether the coupling was real before proposing anything.

  **It was not.** `IDatabaseProvider` genuinely is EF-bound — it lives in the EF peer and takes a
  `DbContextOptionsBuilder` — but `SchedulingModule` never called that member. All five sites read
  `provider.ProviderName`, a string. An ORM was in every adopter's graph so a scheduler could read an
  engine name. `AddThemiaScheduling` now takes the engine and connection string as arguments.

  `Themia.Modules.Scheduling` stays and now composes on top, keeping the EF-backed execution-history
  store. The migrations moved assembly but kept their namespace and the module references the core, so
  **existing adopters need no change at all** — not a source edit, not a package edit.

  `SchedulingSchema.Assembly` is exposed so a host with its own FluentMigrator runner can scan it
  directly; ezy-assets said that alone would be most of the value, the alternative being to copy the
  Quartz DDL out of the upstream repository and own it forever.

- **A startup warning when a persistent scheduler is unclustered** (coord #0071, raised by propertiezy).
  Quartz's own documentation is explicit: *"Never start a non-clustered instance against the same set of
  database tables that any other instance is running against. You may get serious data corruption, and
  will definitely experience erratic behavior."* Confirmed against the current Quartz.NET 3.x docs rather
  than from memory — the real text is stronger than the recollection that prompted the check.

  That makes today's RAMJobStore **safer under scale-out than persistence-without-clustering will be**,
  which is backwards for a robustness upgrade, and it arrives on the day someone scales for an unrelated
  reason — months after the decision that caused it.

  **The warning is unconditional because the unsafe state cannot be detected.** An unclustered scheduler
  never writes a `QRTZ_SCHEDULER_STATE` row at all (Quartz reaches `InsertSchedulerState` only through
  the `ClusterManager`, constructed only when clustering is on), and `quartz.scheduler.instanceId`
  defaults to the literal `NON_CLUSTERED`, so every node would collide on one key even if rows existed.
  That is why the documentation states a prohibition instead of Quartz enforcing one.

### Changed
- **`Themia.Modules.Scheduling` no longer wires Quartz itself** — it delegates to `Themia.Scheduling` and
  keeps only the EF execution-history store. Not breaking: same namespaces, same behaviour, and the
  module's own integration suite (restart survival, cutover replay, case-sensitive collation) now runs
  through the new package unchanged.

## [0.14.1] - 2026-08-08

### Added
- **`ChallengeIssueResult.RetryAfter` and `ChallengeVerifyResult.RetryAfter`** (coord #0064) — a
  `RateLimited` result now carries how long until the refused window resets. Without it an adopter could
  learn *that* it was refused and nothing about *when* it clears, and could not compute it either: the
  counter rows are Themia's and nothing on `IChallengeService` exposes them. Keeping a parallel
  "last issued at" beside ours is the bookkeeping `Themia.Challenges` exists to remove.

  ezy-assets' four one-time-code flows answer 429 + `Retry-After` with a live countdown — a contract
  **Themia built for them on coord #0001, its very first request** — so migrating those flows onto
  `Themia.Challenges` would have regressed the thing they originally asked for.

  **This is data, never policy — deliberately.** Nothing turns the value into a status code or a header
  for you, and no middleware or mapper ships with it. propertiezy's `password/forgot`,
  `email/resend-verification` and `phone/send-otp` answer *identically* whether the account exists, by
  design; "rate limited, retry in 43s" is reachable only for a key with a live window, so an automatic
  429 + `Retry-After` would rebuild the account-enumeration oracle those endpoints exist to close — on
  upgrade, with no diff on their side and no test failing. **Surface it only where the caller already
  knows the account exists** (an authenticated session, or a signing token that names the principal).
  The warning is on the property itself, not just here.

  **`null` means "not determined", not "retry now".** Do not write `?? 0` or `?? 60` — a hardcoded
  fallback is exactly the client-side guess that drifts from the server's real window, which is the
  defect this property removes. Omit the header and answer without a countdown.

  The value is the **latest** reset among the layers currently over their limit, since every configured
  layer must be under its ceiling before the next call can succeed; reporting the earliest would send a
  caller back into a refusal it could have predicted. Covered on all three refusal points (issue, verify,
  token verify). Falsified: reporting the earliest reset fails 1 test, breaking the remaining-time
  arithmetic fails 5.

## [0.14.0] - 2026-08-08

### Added
- **`Themia.PromptPay`** — PromptPay QR payload construction: EMVCo TLV assembly and CRC-16 for Credit
  Transfer (Tag 29) and Bill Payment (Tag 30) (coord #0055, from #0052 item 4). `net8.0;net10.0`, pure
  computation — no HTTP, no credentials, no clock, no I/O. QR **image** rendering is deliberately not
  included; both consumers would otherwise write EMVCo TLV and CRC-16 themselves, twice, slightly
  differently.

  **The product discriminator lives on the registration, not the call.** Two products billing under one
  Tax ID must be distinguishable, and where they are distinguished depends on what the bank issued:
  `BillerRegistration.PerProductSuffix(taxId, suffix)` when the bank gives one suffix per product, or
  `SharedSuffix(taxId, suffix, productPrefix)` when it gives one for both — in which case this package
  prepends the prefix itself, so a call site never does prefix arithmetic and never omits it.

  This replaces the guard originally promised on #0052 item 2, which took the biller id and suffix as
  separate required inputs. ezy-assets pointed out that it covers one branch of two: under a shared
  suffix both products pass the same value and the discriminator becomes a free-text prefix that nothing
  validates — the original silent collision, with a call site that now *looks* guarded. With both
  products' payments landing in one receiving account, that string is not a formatting convention with a
  safety net behind it; it is the safety net. Switching branches when the bank answers is one line at the
  composition root.

  **`MaxReferenceLength` is derived, not guessed.** An EMVCo length field is two decimal digits, so Tag
  30's whole value is capped at 99 characters, of which the AID takes 20 and a 15-digit Biller ID takes
  19 — leaving **56** for Reference 1, or 53 once a 3-character product prefix is reserved. A Reference 2
  lowers it further and `BillPayment` checks the exact total. A bank's own limit may be lower and is not
  knowable from here, so nothing invents one: `maxReferenceLength` tightens it, and may only tighten.

  Tag 29 rejects a mobile number that is not recognisably Thai rather than reinterpreting it — guessing
  there does not fail, it succeeds, at whoever holds the resulting Thai number.

  The wire format is pinned by golden vectors reproduced from an independent implementation and verified
  before any of this package existed, by recomputing every checksum with a bitwise CRC written from the
  algorithm rather than a borrowed lookup table.

  **Not built: `Themia.SlipVerification`.** Verification is gated on a provider choice that has not come
  back, and propertiezy — the consumer actually on the near path — reconciles manually through the back
  office in their first slice. Building an adapter shape for a provider nobody has picked would be guessing.
- **`IChallengeService.VerifyByTokenAsync` is implemented** (coord #0061) — it threw
  `NotSupportedException` on every call, because `IssueAsync` never populated a token hash. Everything
  else was already there and working: `ChallengeFormat.OpaqueToken`, `SecretGenerator`'s Base64Url
  generator, the `token_hash` column, `ix_challenges_token_hash`, and `SelectLiveByTokenHashSql` on all
  three dialects. Two wires were missing.

  **The surface misled in both directions.** Reflecting over the assembly showed `ChallengeFormat.OpaqueToken`
  and `VerifyByTokenAsync` side by side with nothing indicating either was inert, so a consumer trusting
  the public surface ships a guaranteed 500 on their verification endpoint — propertiezy found the throw
  by decompiling. Meanwhile #0056's "v1 ships numeric codes only" read as if opaque tokens were absent
  altogether, when issuance worked fine.

  Behaviour worth knowing before you use it:
  - **A numeric challenge can never be resolved here.** Only `OpaqueToken` rows carry a lookup hash. The
    hash has to be deterministic to be a lookup key, and a deterministic digest of a 6-digit code is a
    disclosure — so numeric keeps the salted PBKDF2 and stores nothing to look up.
  - **Wrong purpose and wrong tenant report `NotFound`,** indistinguishable from an expired link.
    Telling them apart would confirm a token exists and say where it belongs.
  - **Success discloses the key** through `ChallengeVerifyResult.Scope` — that is the point, since the
    caller has no other way to learn which principal a token-only link belongs to. Fine when the key is a
    user id its holder already owns; do not use this path when the key is itself sensitive. Every failing
    outcome reports `ChallengeScope.UnresolvedKey`.
  - **⚠ Redeem on POST, never on GET.** Email scanners and link-preview bots fetch every URL in a message
    before the recipient does, and this method consumes the challenge — so a page that redeems in its GET
    handler burns the token on the scanner's fetch and shows the real user "invalid or expired".
    propertiezy hit exactly this on their own verify page; the warning is in the XML docs because
    consumers will otherwise get it wrong.

- **`ChallengeOptions.TokenVerifyWindow`** — an optional ceiling on token lookups, bucketed by
  `(tenant_id, purpose)`. **Null by default**, and deliberately so: brute force here is bounded by 256
  bits of entropy, not by a rate limit, so this bounds store load only. It also cannot be keyed on the
  challenge's key — a token lookup does not know the key until it succeeds, which is the whole reason the
  method exists — so enabling it lets one attacker exhaust a tenant's ceiling and refuse *legitimate*
  verifications until the window rolls. That is a bad trade against a threat the entropy already handles.

- **(breaking) `IUserService.ConfirmEmailAsync`** (coord #0060) — email verification could not be completed through
  the public surface. `EmailConfirmed` was writable only as an argument to `CreateExternalUserAsync`, so
  after creation nothing could set it. Consuming an `IUserTokenService` token with
  `TokenPurpose.EmailConfirm` invalidates the token and writes nothing to the user, which means the
  framework shipped the exact token purpose the flow needs and then no way to act on a successful consume.

  propertiezy shipped a `POST /auth/email/verify` that consumed the token and answered "Email confirmed
  successfully" while `EmailConfirmed` stayed false forever. Nothing failed, nothing logged, and no test
  caught it, because the endpoint's observable behaviour was exactly what a working implementation
  produces. Their workaround reached past the service layer to write the identity-owned `User` entity from
  application code.

  The gap was ours twice over: 0.12.2 added `SetPhoneNumberAsync` **and** `ConfirmPhoneNumberAsync` for the
  phone axis while `TokenPurpose.EmailConfirm` — which predates both — kept no setter at all, and
  `ConfirmPhoneNumberAsync` itself shipped with no behaviour test. Both axes are now covered by conformance
  tests that re-read the row rather than asserting the call's return value.

- **(breaking) `IUserService.SetEmailAsync`** — not requested, and shipped anyway because `ConfirmEmailAsync` alone
  would have been the same half-a-pair mistake reported above. Since 0.12.2 a **confirmed email is a login
  identifier**, and with no service method to change an address an adopter changes it by writing the entity
  directly — which leaves `EmailConfirmed` true across the change. Editing a profile to another user's
  address would then inherit their confirmed status and log in as them.

  `SetEmailAsync` normalizes, rejects an address another user in the scope already holds
  (`SetEmailResult.Duplicate`), and **always clears `EmailConfirmed`**, including when the address is
  unchanged — the same rule and the same reasoning as `SetPhoneNumberAsync`.

## [0.13.0] - 2026-08-05

### Added
- **`Themia.Modules.Identity.Dapper` and `Themia.Modules.Identity.EFCore`** — the identity store splits into
  engine packages, the same shape `Themia.Challenges` already uses (coord #0058). Reference the core plus
  exactly one engine package.

  ezy-assets filed it after checking the package graph: adopting Identity meant taking
  `Themia.Framework.Data.EFCore` and `Microsoft.EntityFrameworkCore` into an application that has no EF
  Core anywhere, deliberately, purely to reach a store they would use through Dapper. propertiezy, who
  chose the Dapper path in #0039, had been shipping four EF packages for an engine they never call.

  The coupling turned out to be three things: one file touching EF Core, one holding the Dapper mappings,
  and one registration hook. Every service — `UserService`, `RoleService`, `ExternalLoginService`,
  `ClaimsPrincipalFactory`, the Argon2 hasher, every `Specification` — was already written against
  `Themia.Framework.Data.Abstractions`, so the store was engine-agnostic all along.

  **The core now carries no data peer, no database driver and no migration runner** — Abstractions,
  `Themia.Framework.Core`, `Themia.Framework.Data.Abstractions`, `FluentMigrator` and Argon2. That is more
  than the request asked for: EF Core leaves the graph, and so do Npgsql, MySqlConnector,
  `Microsoft.Data.SqlClient` and the three FluentMigrator runners, which now arrive only with the engine
  package that needs them.

- **`AddThemiaIdentityDapper` fails loudly when the Dapper peer has not been registered.** The core used to
  scan the service collection for an `EntityMappingRegistry` and contribute to whatever it found — so the
  Dapper path was *inferred*, and inferred wrong, silently, whenever the peer registration ran second: no
  error, no log, just identity mappings never applied until a query returned the wrong columns. That is the
  ordering hazard propertiezy cites in #0039. It is now impossible to be on the Dapper path by accident.

- **`AddThemiaIdentityEFCore` fails loudly when `ApplyThemiaIdentity` was never called.** The EF leg had
  kept the exact failure the split removed from the Dapper leg: nothing observable at registration time
  says whether the model configuration was applied, so a forgotten `OnModelCreating` line started cleanly,
  let the module migrate `identity.users` into existence, and first surfaced as a query against a table
  EF Core had never been told about. The registration now adds a startup check over the built model
  (`IdentityModelValidation`), so the mistake fails the host with the missing call named.

- **`Themia.Modules.Identity.Migrations.IdentityMigrations.Assembly`** — the core defines the `identity`
  schema but ships no runner (running migrations needs a driver per engine, and the core stays
  driver-free). Both engine modules apply it for you; an adopter who takes only the core, supplying their
  own `IRepository` implementations, now has a named handle to run instead of a `typeof(...)` on a
  migration class.

- **`DapperMappingRegistration`** in `Themia.Framework.Data.Dapper` — one mapping-contribution mechanism
  for every module. Identity, Storage, Notifications and Messaging had each hand-rolled the same
  service-collection scan and the copies had drifted into three different behaviours for one adopter
  mistake, so registering the peer after the modules produced a hard failure from one module and silently
  unmapped tables from the others in the same startup. `ContributeDapperMappings` is for modules that
  support both peers (silent only for a genuine EF adopter, loud when a Dapper peer is present without its
  registry); `RequireDapperMappings` is for Dapper-only packages, where no registry can only mean the
  wrong order.

### Changed
- **(breaking) `IdentityModule` becomes `IdentityDapperModule` / `IdentityEFCoreModule`**, in the matching
  engine package. A single module could only register the engine-agnostic core, which on Dapper meant
  mappings that were never contributed — the same silent failure, reached from the module instead of from
  the registration. One module per peer makes choosing wrong a compile error.
- **(breaking) `ModelBuilderExtensions.ApplyThemiaIdentity` moves to `Themia.Modules.Identity.EFCore`** and
  **`IdentityDapperMappings.Apply` moves to `Themia.Modules.Identity.Dapper`.** Type names and namespaces
  are unchanged, so only the package reference moves. Both consumers confirmed zero call sites, so no
  compatibility shim ships — propertiezy argued for that themselves: a forwarding type nobody uses is a
  spare compatibility surface that lets a caller keep an old assumption compiling.
- **(breaking) `AddThemiaIdentityServices` is renamed `AddThemiaIdentityCore` and the old name is a
  compile error.** Dapper adopters call `AddThemiaIdentityDapper`, EF Core adopters
  `AddThemiaIdentityEFCore`; either one calls the core for you. Call `AddThemiaIdentityCore` directly only
  when supplying your own `IRepository` implementations.

  Keeping the old name callable was the larger hazard. It used to contribute the identity mappings to a
  Dapper `EntityMappingRegistry` if it found one and no longer does, while its signature is unchanged — so
  an existing Dapper bootstrap would have recompiled with zero errors and zero warnings and then queried
  unqualified `users` instead of `identity.users`: an auth outage on first login with nothing connecting it
  to the upgrade. `[Obsolete(error: true)]` makes the call site change mechanical rather than a line in
  this file that somebody has to read.

- **(breaking) `AddThemiaDapperCore` reuses an already-registered `EntityMappingRegistry`** instead of
  registering a second one. Two registrations meant the later instance won resolution while every mapping
  the modules had contributed sat on the first, so every module-mapped table silently fell back to its
  convention name.

- **(breaking) Storage, Notifications and Messaging throw when a Dapper peer is registered without its
  mapping registry.** Previously Storage and Notifications returned quietly in that state, which is never
  a legitimate configuration — it means the module was registered before the peer, and the tables stay
  unmapped until a query fails. A genuine EF Core adopter (no registry, no `IDapperConnectionContext`) is
  unaffected.

- **(breaking) The module identifiers changed, not just the type names.** `ModuleDescriptor.Name` goes from
  `"Themia.Identity"` to `"Themia.Identity.Dapper"` / `"Themia.Identity.EFCore"`. If your host keys module
  enablement, ordering, or `ModuleDescriptor.Dependencies` off that string — a `modules` table, a
  `Modules:Themia.Identity:Enabled` config entry — update the key as well as the type, or the module reads
  as absent and `IUserService` never gets registered.

## [0.12.2] - 2026-08-05

### Added
- **`Themia.Modules.Identity` logs in by username, confirmed email, or confirmed phone** (coord #0054).
  `IAuthenticationFlow.LoginAsync`'s first parameter is now `identifier`. Resolution order is normative:
  **username, then email, then phone** — username first because it is the only identifier that has always
  been unique. Propertiezy filed this after a production incident: their login field is labelled
  "ชื่อผู้ใช้ / อีเมล" and an email returned a 401 indistinguishable from a wrong password.

  Three behaviours are load-bearing rather than incidental:
  - **All three columns are queried even after the first matches.** Stopping early would (a) miss a
    collision — per-column uniqueness cannot stop one user's username equalling another's email — and
    (b) make the number of round trips reveal which identifier space a string belongs to.
  - **An identifier matching two *different* users is refused, never resolved.** Picking either silently
    is account takeover. Hooks see `LoginFailureReason.AmbiguousIdentifier`; the caller sees the same
    uniform failure as everything else. One user matching on two columns is not a collision.
  - **Lockout and verification stay keyed on the username**, whatever the caller typed. Keying them on
    the identifier would give each of a user's three identifiers its own attempt budget.

  Email and phone match **only when confirmed** — an unconfirmed address is a claim, not proof of
  control. Every failure remains one outcome: widening the identifier space widens the enumeration
  oracle otherwise, three spaces to probe instead of one.

- **A phone number can now become a login identifier at all.** `PhoneNumber` shipped on the entity and in
  the schema but nothing ever wrote it, it had no normalized form, no uniqueness and no index — storable
  and unusable. Added: `IUserService.SetPhoneNumberAsync` / `ConfirmPhoneNumberAsync` / `FindByPhoneAsync`,
  a `normalized_phone_number` column with the same two filtered unique indexes `normalized_email` has, and
  `IPhoneNumberNormalizer` with a `FormattingOnlyPhoneNumberNormalizer` default.

  **The default deliberately does not understand phone numbers.** It strips formatting, so
  `+66 81 111 2222` and `+66811112222` are one number — but `0811112222` and `+66811112222` are **not**,
  because they are the same number only given a region the framework cannot know. Guessing it wrong in
  one direction locks a user out of their own number; in the other it merges two people's accounts.
  Supply your own normalizer over an E.164 library if you need national forms, and treat changing it as a
  data migration — the value is persisted and uniquely indexed.

  `SetPhoneNumberAsync` always clears `PhoneNumberConfirmed`, including when the number is unchanged:
  confirmation is proof of control over one number at one time, and carrying it across a write would let
  a profile edit inherit someone else's confirmed status. Themia does not verify the number — call
  `ConfirmPhoneNumberAsync` after your own proof, for which `Themia.Challenges` exists (Identity takes no
  dependency on it, so nothing here can check that you did).

### Fixed
- **`Themia.Data.Migrations` no longer replaces a migration failure with its own teardown error**
  (closes [#195](https://github.com/klomkling/themia/issues/195)). `ThemiaMigrations.Run` held the
  runner's scope and provider in `using var`. FluentMigrator's SQL Server processor disposes by calling
  `RollbackTransaction()`, which throws `InvalidOperationException("This SqlTransaction has completed")`
  whenever the transaction was already dead — and C# lets a `using` variable's dispose exception
  **replace** the one already in flight.

  So every migration that lost a deadlock or timed out on SQL Server reported the zombied-transaction
  message and **lost the `SqlException` that caused it**. An operator debugging a failed deploy saw
  "This SqlTransaction has completed" instead of a deadlock or a permission error, and the carefully
  worded wrap ("Verify the connection string and that the principal has DDL permissions") was discarded
  in precisely the case it exists for. It also silently broke every caller that retries on SQL error
  numbers, since what reached their `catch` was no longer a `SqlException`.

  Teardown now runs in a `finally` that reports a dispose failure **only when the body did not already
  fail** — a dispose failure is a consequence, never a cause. A clean run whose teardown fails still
  throws, because a processor that cannot dispose may be holding a connection or transaction open.

  This is what had been surfacing as an intermittent `Themia.Modules.Scheduling` integration failure
  under parallel container load. Two earlier attempts at it — matching the word "deadlock", then
  matching SQL error numbers, then raising the command timeout to 120s — each diagnosed the *original*
  exception correctly and each failed to close it, because that exception never arrived.

### Changed
- **(breaking) `IUserService` gained three members and `UserService`'s constructor gained a parameter**
  (`IPhoneNumberNormalizer`). Only affects code that implements `IUserService` or constructs `UserService`
  directly; DI resolves the new dependency from `AddThemiaIdentity`, which registers the default with
  `TryAdd` so an adopter's own registration wins.
- **(breaking) `LoginFailureReason` gained `AmbiguousIdentifier`**, so an exhaustive `switch` over it
  stops compiling until the case is handled.
- **`Themia.Modules.Identity` masks the identifier in failed-login logs.** The line carried a username
  verbatim; now that it may be an email address or a phone number, logging it would push PII into every
  aggregator on the highest-volume line in the flow. Hooks still receive the unmasked value — they are
  in-process adopter code and are where lockout and abuse detection belong.

## [0.12.1] - 2026-08-05

### Added
- **(breaking) `ChallengeOptions.VerifyWindow`** (default 20 per 15 minutes) — `Themia.Challenges` now rate-limits
  `VerifyAsync` per key, closing [#190](https://github.com/klomkling/themia/issues/190). `MaxAttempts`
  lives on a challenge row, so it bounds guesses against an *issued* secret and bounded nothing at all
  when none was live: wrong codes against a key whose challenge was consumed, expired or exhausted cost
  two queries each, forever, and probed the `Consumed`-vs-`NotFound` oracle for free. Counted per key
  across every purpose, charged before the lookup and never refunded, and not disableable — only
  tunable, like the issuance limiter. A refused call returns the new
  `ChallengeVerifyOutcome.RateLimited` and does **not** count against `MaxAttempts`, since nothing was
  compared. `ChallengeOptions.VerifyBucketPurpose` is reserved and rejected by `ConfigurePurpose`.

### Changed
- **(breaking) `IChallengeDialect`'s scope- and window-predicated statements are now methods taking a
  shape**, closing [#189](https://github.com/klomkling/themia/issues/189).
  `SelectLiveByScopeSql` / `SelectMostRecentByScopeSql` / `InvalidateLiveForScopeSql` take a
  `ChallengeTenancy`; `IncrementWindowSql` / `DecrementWindowSql` take a `RateWindowBucket`.

  Every one of them previously compared nullable columns with a null-safe form
  (`IS NOT DISTINCT FROM`, `<=>`, or SQL Server's OR-guard) so that one statement could cover both a
  bound and a `NULL` parameter. All three forms are **non-sargable**: no index can be seeked through
  them. Measured on PostgreSQL 16 over 200 000 rows, the `IncrementWindowSql` `UPDATE` — which
  `IssueAsync` runs two or three times per call — planned as a sequential scan removing all 200 000
  rows, 1921 buffers, **16.2 ms**; the same row through a shape-specific predicate is an index scan,
  3 buffers, **0.042 ms**. All four bucket shapes behaved identically, and the OR-guard does not
  recover it even with literal values, so this had to be a change of SQL text rather than of hint.

  The four `RateWindowBucket` members map one-to-one onto the four filtered/functional unique indexes
  the schema already created — the indexes were right; only the predicate could not reach them.

  Null-safety is unchanged: each shape states its own `IS NULL` or `= @Param` explicitly, and two
  contract tests enforce it — one asserting a `NULL` shape never compares to its parameter, one
  asserting no statement carries a null-safe form again. Both fail if a single shape regresses.

  **Custom `IChallengeDialect` implementations must be updated.** The three shipped engine packages are
  the only implementations in this repo.

## [0.12.0] - 2026-08-04

### Added
- **`Themia.Challenges`** (+ `.PostgreSql` / `.MySql` / `.SqlServer`) — the one-time challenge core:
  issues a secret bound to an opaque key, verifies it exactly once, and enforces TTL, an attempt cap,
  and three layers of rate limiting. Serves phone OTP, email OTP, magic links, email verification, and
  password reset. `IChallengeService.IssueAsync` / `VerifyAsync` / `VerifyByTokenAsync` / `RefundAsync`
  over a per-engine `IChallengeDialect` (coord #0056), plus a background `ChallengePurgeService` that
  purges expired `challenges` rows (`ChallengeOptions.ChallengeRetentionHours`, default 24) and elapsed
  `challenge_rate_windows` rows on their own — longer — elapsed-window rule, never on the same setting;
  `ChallengeOptions.PurgeEnabled` (default `true`) turns the whole thing off. Needs **no Themia data
  peer** — each engine package opens its own connection — so it is adoptable by a consumer running none
  of `Themia.Framework.Data.*`.

  Four behaviours an adopter needs to know before wiring this up:
  - **Re-issuing a challenge invalidates the outstanding one by default** (`PurposeOptions.MaxLiveChallenges
    = 1`). Without the UI saying so, this reproduces the classic support ticket: a user taps "resend", the
    *first* SMS arrives after the second was issued, and the code in that first message no longer
    verifies — it was silently superseded, not delayed.
  - **The per-key rate limit (`ChallengeOptions.PerKeyWindow`) is an account-lockout vector, not a
    security control.** Anyone who knows a phone number or email address can issue against it until the
    ceiling trips, locking out the real owner; `MaxAttempts` is what actually stops brute force. Set
    `PerKeyWindow` to bound delivery *cost*, not to "be safe", and call
    `IChallengeService.RefundAsync(result.ChallengeId!.Value)` when a send is known to have failed so
    a bounced or undeliverable message never burns the victim's quota. It lives on `ChallengeOptions`
    rather than per purpose because it is a ceiling *across* purposes: a per-purpose window would bucket
    the same key differently per purpose, handing a purpose-cycling attacker a fresh ceiling for each.
  - **`ChallengeVerifyOutcome` distinguishes `Consumed`, `Expired` and `NotFound` — do not pass that
    distinction to an anonymous caller.** It is exactly an account-enumeration oracle on a login or
    password-reset endpoint: any wrong code reveals whether the key was ever challenged, i.e. whether the
    address is registered. Branch on it internally; return one indistinguishable failure outward.
  - **`AddThemiaChallenges(...)` alone does not work.** Registering the core without also calling exactly
    one of `AddThemiaChallengesPostgres` / `AddThemiaChallengesMySql` / `AddThemiaChallengesSqlServer`
    throws, by name, the first time `IChallengeService` is resolved — deliberately, rather than falling
    back to a silent in-memory store that would pass every test and lose every challenge on restart.

  Two known gaps ship with it, both found by review and tracked rather than quietly carried:
  - **`VerifyAsync` has no rate limit of its own** ([#190](https://github.com/klomkling/themia/issues/190)).
    `MaxAttempts` lives on a challenge row, so it bounds guesses against an *issued* secret and bounds
    nothing when none is live. Put your own limit in front of an anonymous verify endpoint until this
    lands; closing it needs a counter design, not a patch.
  - **The null-safe predicates are non-sargable** ([#189](https://github.com/klomkling/themia/issues/189)),
    so the indexes are not seeked on the hot path. Correctness is unaffected; this is a query-plan issue.

- **`ChallengeOptions.PerKeyGlobalWindow`** — an optional third rate-limit layer capping issuance to one
  key **across every tenant**. `null` (off) by default. `PerKeyWindow` is bucketed by `(tenant_id, key)`
  so one tenant exhausting its ceiling cannot lock another out, and that isolation stays; but the SMS
  invoice and the victim's inbox are not partitioned by tenant, so where the tenant is attacker-influenced
  — a caller-supplied subdomain or header, and especially self-serve tenant signup — one phone number can
  be charged `PerKeyWindow`'s limit once per tenant. Turn this on for those deployments. The counter row
  uses the reserved purpose `ChallengeOptions.GlobalKeyBucketPurpose`, which `ConfigurePurpose` now
  rejects, because a platform-level challenge already occupies `(NULL, key, NULL)`.

### Changed
- **(breaking) MariaDB is no longer claimed as a supported engine.** Package descriptions, XML docs and
  migration error messages said "MySQL/MariaDB"; the MySQL leg of the shared schema uses **functional
  key parts** (`CREATE UNIQUE INDEX ... ((expr))`, MySQL 8.0.13+) to emulate the partial/filtered unique
  indexes PostgreSQL and SQL Server have natively, and MariaDB has no equivalent syntax at any version —
  so `Themia.Modules.Pdf` and `Themia.Challenges` fail at migration time on MariaDB. The claim was
  inherited across specs and never tested on any package except `Themia.Data.Migrations`, whose
  `mariadb:11` container test still runs and whose advisory-lock semantics stay deliberately portable.
  Nothing changes for MySQL adopters; the supported floor is now stated as **MySQL 8.0.13+**.

> The `Themia.Challenges` entries below record decisions made **within this release**, before the
> package ever shipped. They are not breaking changes — there is no earlier version to break — and have
> no [MIGRATION.md](MIGRATION.md) section. They are kept because each one is a design decision an
> adopter reading the API will want the reasoning for.

- **`Themia.Challenges` refund is keyed on the challenge, not the scope.**
  `RefundAsync(ChallengeScope, DateTimeOffset)` became `Task<bool> RefundAsync(Guid challengeId)`, and
  `ChallengeIssueResult` exposes `ChallengeId` rather than `IssuedAt`. The original shape was a bare decrement
  with nothing tying it to an issuance: provider delivery-status webhooks are redelivered and adopters
  retry their own failure handlers, so one failed send was refunded two or three times — and since the
  decrement floors at zero and never errors, anyone able to force deliveries to fail could replay it to
  drive the SMS cost ceiling to zero and keep issuing. The refund is now claimed with a guarded write
  against a new `refunded_at` column and returns `false` when there was nothing to refund.

- **`tests`** — one shared `Themia.TestSupport` project now owns `RecordingLogger<T>` and
  `RecordingLoggerProvider`, which had been hand-copied member-for-member into four test projects. Test
  infrastructure only; nothing shipped changes.

### Fixed
- **`Themia.Challenges` no longer burns quota for an issuance that never happened.** Both rate-limit
  counters are charged before the row is written; a failure in the invalidate or insert left them
  charged, so three transient database failures locked a real user out for the rest of the window under
  the default 3-per-15-minutes. The charges are now released on any failure, and the supersede-then-insert
  pair runs in one transaction so a failed insert can no longer kill the user's previous working code.
- **`Themia.Challenges` rate limiter fails closed when the store returns no count.** The ceiling is
  decided entirely by the value `IncrementWindowSql` returns, and `ExecuteScalarAsync<int>` mapped a
  NULL result to `0` — below every configured limit, so the issuance was admitted unconditionally and
  silently. A missing count is now an error.
- **`Themia.Challenges` pins a byte-exact collation** (`utf8mb4_bin` on MySQL,
  `Latin1_General_BIN2` on SQL Server) on every string column a dialect compares with `=`. MySQL 8 and
  SQL Server both default to case-folding collations, so a code issued for key `"A1b2"` verified against
  an account keyed `"a1b2"`, and the two shared one rate-limit bucket. Proven per engine: the new test
  fails on MySQL and SQL Server without the pin. PostgreSQL was never affected.
- **`Themia.Challenges` retention is indexed and batched.** Both purge predicates now have an index
  (`challenges.expires_at`, `challenge_rate_windows.window_start`) — each filters on a single column, so
  without one the hourly job full-scanned the tables every issue and verify contends on — and both
  statements are bounded (`LIMIT`/`TOP @Batch`) with the service looping until a batch comes back short,
  matching `Themia.Messaging`'s purge loop. An unbounded `DELETE` held locks for the whole delete.
- **`Themia.Challenges` survives a column being added to `challenges`.** Every dialect's scope and by-id
  lookups are `SELECT *`, and the Dapper column map threw on any column with no `ChallengeRow` property,
  so a later migration in this package or a DBA adding an audit column to a shared database took every
  `VerifyAsync` down. Unmatched columns are now ignored, which is what a `SELECT *` consumer should do.
- **`Themia.Challenges.MySql` pins `GuidFormat=Char36`**, matching every sibling Themia MySQL dialect.
  Both `id` columns are `CHAR(36)`; an adopter reusing a connection string carrying
  `GuidFormat=Binary16` or `OldGuids=true` wrote a mangled id that no later lookup matched.
- **(breaking) `Themia.Notifications`** — `LoggerEmailSender` and `LoggerSmsSender` reported
  `NotificationResult.Success()` having sent nothing, and `AddThemiaNotifications()` registers them via
  `TryAdd` so the DI graph always resolves. A host that never configured a real provider — or configured
  one whose settings were incomplete — therefore saw **every send succeed while no message was ever
  delivered**, with nothing in the result or the logs to distinguish that from working. The caller's own
  retry and audit logic recorded deliveries that never happened.

  Both stubs now return the new `NotificationResult.NoProviderConfigured(reason)` and log at **Warning**
  rather than Information, so the condition survives the Information-level filtering common in
  production. The email stub no longer logs the subject at all — raising the line to Warning would
  otherwise have pushed subjects, which routinely carry PII, into production log aggregators.

  `NotificationResult` now carries a three-state `NotificationOutcome Outcome` (`Sent`, `Failed`,
  `NotConfigured`) with `Succeeded` computed from it. **This is deliberately an enum rather than a second
  bool:** a bool compiles cleanly at every existing `if (result.Succeeded)` site, so nothing forces a
  consumer to revisit its mapping — which is precisely how the first attempt at this change shipped with
  `NotificationOutboxDispatcher` unrevised.

  **`Themia.Modules.Notifications` outbox mapping changed with it.** A `NotConfigured` result is now
  `DispatchResult.Permanent`, so the row dead-letters on its first attempt. Under the naive mapping it
  was `Transient`: on a host with no configured provider, every notification was retried to the attempt
  cap and then dead-lettered anyway — losing messages that previously completed as `Sent`, writing ten
  Warning lines per message, and accumulating dead rows indefinitely since `PurgeEnabled` defaults to
  `false`. Retrying cannot help, because configuration does not change between backoff attempts.

  Running without a provider stays a fully supported state. What changes is that it is no longer
  indistinguishable from delivery. See [MIGRATION.md](MIGRATION.md) — including a warning about the one
  substitution that would restore the original defect. Found while scoping what shipped here as `Themia.Challenges` (coord #0056),
  where the same path would have turned a missing SMS provider into an authentication outage with no
  signal (coord #0057).

## [0.11.0] - 2026-08-02

### Added
- **`Themia.Messaging.Hmac`** — the `themia-hmac-v1` signing scheme shared by both ends of a channel, so
  the sender and the receiver compute identical bytes: `ThemiaHmacV1` (canonicalizer, signer, timestamp
  format), per-peer key registration with rotation support (`HmacOptions.AddPeer`, multiple accepted
  inbound key ids), and `IHmacVerifier`. The canonical string is fixed and not configurable. Conformance
  is pinned by golden vectors shared across repos rather than by each side's own tests (coord #0050).
  Also carries `MessagingIdentity` — this service's one origin, read by both the outbox stamp and the
  receiving loop guard.
- **`Themia.Messaging.Http`** — the HTTP outbox dispatcher: signs and delivers a claimed row to a peer,
  and classifies the response into `Delivered` / `Transient` / `Permanent`. Redirects are **not**
  followed on peer clients — a 301/302/303 drops the signed body and a 307/308 would replay a validly
  signed payload to whatever host `Location` names (coord #0050).
- **`Themia.Messaging.AspNetCore`** — the receiving half: a minimal-API endpoint filter
  (`RequireThemiaHmac`) that verifies inbound requests, plus the loop guard that answers 200 without
  invoking the endpoint when a message has come back to its own origin. **408 (not 401) for a stale
  timestamp**, so a clock-drifted sender retries instead of dead-lettering every message — a live
  production bug on both consumers before this shipped (coord #0050, #0051).
- **`Themia.Messaging`** (+ `.PostgreSql` / `.MySql` / `.SqlServer`) — neutral transactional-outbox and
  deduplicating-inbox core shared by inter-service messaging: `IOutboxDialect<TRow>`, the generic
  `OutboxDrainer<TRow>` background service, `IInboxStore` / `IInboxAdmissionDialect`, and per-engine
  claim/complete/fail/purge/admission dialects (coord #0050).
- **`Themia.Modules.Messaging`** — tenant-aware messaging module over `Themia.Messaging`:
  `IMessageOutboxStore` / `MessageEnvelope`, the Dapper-peer deduplicating inbox
  (`AddThemiaMessagingInbox`), a FluentMigrator schema (`messaging_outbox_messages` /
  `messaging_inbox_messages`, PostgreSQL + MySQL + SQL Server), and an `AddThemiaMessagingModule` DI
  extension (coord #0050).

### Changed
- **(breaking) `Themia.Modules.Notifications`** — the outbox drainer's shared plumbing moved into the new
  `Themia.Messaging` core so both modules reuse one drain loop instead of forking it: `DrainSignal` moved
  from `Themia.Modules.Notifications.Outbox.DrainSignal` to the generic
  `Themia.Messaging.Outbox.DrainSignal<TRow>`, and four `INotificationsSqlDialect` members
  (`ClaimAsync`/`CompleteAsync`/`CreateConnection`/`FailAsync`) moved onto the shared
  `Themia.Messaging.Outbox.IOutboxDialect<TRow>` base interface it now extends. Source- and
  binary-breaking only for code that references either type directly; see [MIGRATION.md](MIGRATION.md).

  Both consumers confirmed by grep that they reference neither type, so this breaks nobody in practice.

### Fixed
- **`Themia.Messaging.Hmac` / `.AspNetCore`** — a service's identity used to be configured **twice**, in
  two packages, with nothing linking the two values: `MessagingModuleOptions.Origin` (stamped on every
  message the outbox originates) and `VerificationOptions.Origin` (what the loop guard compares the
  inbound `Origin` header against). When they drifted, a looped message matched nothing, passed the
  guard, and was reprocessed as new — no exception, no log, no failing test, and on a bi-directional
  channel an unbounded forwarding loop. Both properties are gone; one `MessagingIdentity`, registered
  once via `AddThemiaMessagingIdentity(origin)`, now feeds both halves.

  The origin is **trimmed** (HTTP strips whitespace around a header value in transit, so a padded origin
  would be stamped padded, arrive trimmed, and never match) and bounded at 100 characters to match the
  `origin` column, which nothing was checking. The loop guard logs when it drops a message —
  `Information` on a peer declared bi-directional, where stopping a loop is the design working, and
  `Warning` on any other peer, where the likeliest cause is two services sharing an origin and silently
  destroying every message between them. Turning the guard off is now an explicit
  `VerificationOptions.DisableLoopGuard` rather than a side effect of leaving a string unset.

## [0.10.2] - 2026-07-29

### Fixed
- **`Themia.SourceGenerator`** — Emit `#pragma warning disable CS8631` in generated mediator handler, registration, and dispatcher files to prevent Roslyn `CS8631` nullability constraint warnings in consumer projects (coord #0049).

## [0.10.1] - 2026-07-27

### Added
- **`Themia.Pdf`** — `ThemiaPdfOptions.MaxConcurrency` bounds how many renders run at once (coord #0046).

### Fixed
- **(breaking-ish) `Themia.Pdf`** — concurrent renders were **completely ungated**. The `SemaphoreSlim(1,1)` in
  `PuppeteerPdfRenderer` guards *browser launch* only (so concurrent first-callers don't start two Chromiums);
  `RenderHtmlAsync` then went straight to `browser.NewPageAsync()` with no limit, so every caller opened its own
  Chromium page and worst-case memory was a function of inbound traffic. On a small or shared host that
  surfaces as Chromium OOM-killing a *neighbouring* process, not as a failed render. Unchanged since 0.6.0, so
  every version up to 0.10.0 is affected.

  Renders are now bounded by `MaxConcurrency`, **default 2** — deliberately a small bound rather than
  "preserve current behaviour", since the previous behaviour is the defect. Callers beyond the limit queue and
  honour their `CancellationToken`. Raise it once you have measured a page's real cost on your host; PDF
  rendering is normally low-rate and bursty, so a low ceiling costs little latency for a predictable memory
  envelope. If you already cap concurrency yourself, set it to match rather than stacking two gates.

  **The bound is per process.** It is a `SemaphoreSlim`, so behind a load balancer — or with several
  applications sharing a host — the real ceiling is `instances × MaxConcurrency`, and since the renderer is a
  singleton per process each instance runs its *own* Chromium too. A host's worst case is
  `instances × (browser baseline + MaxConcurrency × page cost)`. For a hard guarantee that rendering cannot
  starve a *neighbouring* process, set a container memory limit as well; no in-process bound can protect a
  process it does not live in.

  The class doc also claimed the browser was "guarded by a semaphore", which reads as though renders were
  guarded — that wording is what led an adopter to assume a bound existed. Both gates are now named and
  distinguished explicitly.

## [0.10.0] - 2026-07-26

### Added
- **`Themia.AspNetCore.DataProtection`** (+ `.PostgreSql` / `.MySql` / `.SqlServer`) — a shared Data Protection
  key store for multi-instance applications (coord #0042). ASP.NET Core ships EF Core and Redis key
  repositories but no Dapper one, so on the Themia Dapper stack the default is per-container filesystem keys:
  the moment a second instance starts the key rings diverge, and auth cookies, antiforgery tokens, and anything
  else wrapped by a `DataProtector` stop round-tripping across instances. This is an ASP.NET *provider* gap, not
  a new persistence layer — distinct from the rejected coord #0039.

  Registered as an `IDataProtectionBuilder` extension, mirroring the built-in `PersistKeysToDbContext`:
  `services.AddDataProtection().SetApplicationName("app").PersistKeysToThemiaPostgres(cs)`. Calling it twice is
  last-wins, as with the built-in `PersistKeysTo*`. Follows the `Themia.Exceptional` shape — a neutral core
  with an `IDataProtectionKeyDialect` seam plus one package per engine — over **one** `data_protection_keys`
  schema owned by FluentMigrator. Keys are per *application*, not per tenant, so the package takes no
  multi-tenancy dependency. `created_at` comes from the server clock, never the application's, since a fleet's
  clocks disagree. On .NET 10 the repository also implements `IDeletableXmlRepository`, so
  `IKeyManager.DeleteKeys` works and revoked key material can be removed; .NET 8 has no such framework API, so
  that leg's public surface differs by design.

  **Two applications must not share one table.** Everything using this repository shares the whole key ring —
  each holds the raw key material able to decrypt the other's payloads, and a revocation or expiry in one
  applies to the other. `SetApplicationName` only sets the discriminator folded into the purpose chain; it is
  **not** an isolation boundary. Give separate applications separate tables or databases.

  A row that will not parse **fails the read** rather than being skipped. Skipping is unsafe in two
  directions: the row may be a `<revocation>` rather than a `<key>`, so dropping it silently reinstates key
  material an operator revoked after a compromise; and if the whole table is unreadable (a charset change, a
  mangled restore) the survivors are an *empty* ring, which Data Protection cannot distinguish from a fresh
  deployment — it mints a new key and signs out every user while the application reports healthy. The built-in
  filesystem and registry repositories fail closed for the same reason.

  **The stored key material is not encrypted at rest.** Anything that can read the table can decrypt that
  application's cookies. ASP.NET Core's own EF Core and Redis providers behave the same way, but a database
  spreads the material further than a per-instance filesystem does — into backups, replicas, and any DBA's
  reach. Treat the table as a secret, and add `ProtectKeysWith*` where the deployment requires encryption at rest.

## [0.9.1] - 2026-07-26

### Fixed
- **`Themia.Data.Migrations`** — `ThemiaMigrations.Run` now serializes migrate-on-boot across
  simultaneously-starting instances (coord #0041). FluentMigrator skips migrations already recorded in
  `VersionInfo`, so re-running is a no-op *once applied*; the unsafe window is N instances booting at once,
  all reading `VersionInfo`, all seeing the same migration pending, and all applying it concurrently —
  check-then-apply is not atomic across connections, so they collide on DDL and insert duplicate version
  rows. `Run` now holds the engine's session-level advisory lock over `MigrateUp` on a dedicated connection
  (`pg_advisory_lock` / `GET_LOCK` / `sp_getapplock`), so the first instance applies and the rest wait, then
  find the work done. No separate migration job is needed and no consumer code changes.

  The lock key is derived from the **database name**, not a fixed constant: PostgreSQL advisory locks and
  MySQL's `GET_LOCK` are keyed *server-wide* rather than per database, so a fixed key would make two
  unrelated Themia applications sharing one server queue behind each other's migrations. The key is a
  SHA-256 digest of the scope rather than `string.GetHashCode()`, which is randomized per process on .NET
  and would have every instance contend on a *different* key — a lock that silently protects nothing.

  Waits are **bounded** (default 15 min, see `ThemiaMigrationOptions.LockTimeout`) rather than infinite. An
  infinite wait sounds right — a booting instance genuinely cannot continue until the one ahead finishes — but
  it blocks a thread that cannot observe a `CancellationToken` and emits nothing, so a replica waiting on a
  wedged holder is killed by its orchestrator's startup probe and crash-loops with no diagnostic. Since a probe
  budget is typically far shorter than any sane timeout, the timeout alone is not enough: pass
  `ThemiaMigrationOptions.Logger` to get one message naming the lock before the wait begins. New overload
  `Run(engine, connectionString, options, assemblies)` carries both; the existing three-argument overload is
  unchanged and keeps the defaults.

  MySQL sends a **positive** `GET_LOCK` timeout: a negative timeout means "wait forever" on MySQL 8 but is not
  portable to MariaDB, which this engine also covers — there is now a MariaDB container leg proving it.
  SQL Server's `sp_getapplock` guard **fails closed** (anything that is not an explicit non-negative status is
  treated as *not* granted, so `MigrateUp` can never run believing it holds a lock it does not). The release
  result is now read rather than discarded: "you did not hold this lock" means the lock session was reaped
  mid-migration and mutual exclusion was not actually in force, which is logged as a warning naming the scope.
  The lock connection is **unpooled**, so it no longer occupies a pool slot for the whole migration — which
  would otherwise deadlock a deployment configured with a maximum pool size of one. A failing release can no
  longer mask the migration exception, and lock failures are reported separately from DDL failures instead of
  telling operators to audit DDL grants for a migration that never started.

  Applies to all three engines Themia ships a processor for.

## [0.9.0] - 2026-07-16

### Added
- **`Themia.Storage` / `Themia.Storage.S3` / `Themia.Modules.Storage`** — permanent, unsigned, **absolute**
  public URLs for world-readable media (coord #0022). `StoragePutOptions.Visibility` selects a container at
  write time; `ITenantStorage.GetPublicUrlAsync(key)` returns the URL, resolved at *read* time from a
  configured absolute `PublicBaseUrl`. A presigned URL is a *time-boxed capability* and is not a substitute:
  an expiring URL breaks OG/Twitter previews on a shared listing (the share is permanent, the URL is not),
  403s a crawler that re-fetches later, and defeats CDN caching because every render mints a fresh cache key.
  Visibility is a property of the **container**, not the object, because R2 has no per-object ACL and S3
  Object Ownership defaults to *bucket owner enforced*, which disables object ACLs entirely — so a per-object
  flag would silently no-op on both real backends. Configure `PublicRootPath` + `PublicBaseUrl` (Local) or
  `PublicBucketName` + `PublicBaseUrl` (S3/R2); a relative `PublicBaseUrl` now throws at **startup**.
  Public objects on Local are served from a new **ungated** `GET {mount}/public/{**key}` route with
  `Cache-Control: public` — deliberately the opposite of the dashboards' `no-store`, because these bytes are
  not sensitive. On S3/R2 they are served straight from the public bucket and never reach the app.

### Changed
- **(breaking)** **`IStorageProvider` gains `Uri GetPublicUrl(string key)`.** Affects only code that
  *implements* the interface directly; every consumer of `ITenantStorage` is unaffected. See `MIGRATION.md`.
- **`ITenantStorage.GetUploadUrlAsync`** takes a `StorageVisibility` (defaulting to `Private`), so a presigned
  upload lands directly in the right container.
- **Visibility is immutable once written.** There is deliberately no move/flip operation: private→public is
  unnecessary (keys are unguessable GUIDs), and public→private is an illusion (a CDN and Google's cache keep
  serving the copy they already have). Because no operation spans two containers, the design has **no
  partial-failure state** — no half-moved object, no orphaned blob, no reconcile sweep. Re-putting an existing
  key with a different `Visibility` throws rather than silently orphaning the old blob or ignoring the caller.
- Private physical keys are **unchanged**, so **no existing blob moves** and no data migration is required.

### Security
- **`Themia.Modules.Storage`** — the public serving route sets `X-Content-Type-Options: nosniff` and
  `Content-Security-Policy: sandbox; default-src 'none'` so a public object stored with an executable content
  type (`text/html`, `image/svg+xml`) cannot execute script in the app's origin when served same-origin (the
  Local backend). Adopters serving user-uploaded media publicly should also restrict `AllowedContentTypes` to
  a media allowlist.

## [0.8.8] - 2026-07-14

### Fixed
- **`Themia.Modules.Storage`** — the Local presigned-transfer routes (`_local/get`, `_local/put`) no longer
  sit in the route group returned by `MapThemiaStorageEndpoints`, so an adopter calling the documented
  `.RequireAuthorization()` on that group no longer gates them. A presigned URL is **self-authorizing** —
  the HMAC token *is* the credential, exactly as an S3/R2 presigned URL is — and it is handed to a browser
  (an `<img>` src, a direct upload) that carries no app session. Gating it behind app auth returned 401 for
  a *valid* signed URL, and made Local silently behave differently from S3/R2, whose presigned URLs never
  reach the app at all. The broker endpoints (mint URL, complete, download-url, delete) stay in the returned
  group and are still gated by `.RequireAuthorization()` — a test now pins both halves.

## [0.8.7] - 2026-07-14

### Fixed
- **`Themia.Exceptional.AspNetCore`** — the exceptions dashboard now derives the `CustomFavicon` link's
  `type` from the URL extension (`.svg` → `image/svg+xml`, `.png` → `image/png`, `.ico` → `image/x-icon`, …),
  omitting it when unrecognized. 0.8.5 added this to `Themia.Quartz` only, so the two dashboards disagreed:
  the exceptions one still emitted a bare `<link rel="icon" href="…">`. Not cosmetic for an SVG icon — the
  `type` hint is how a browser decides it can use an SVG at all, so an adopter pointing `CustomFavicon` at
  `/favicon.svg` got their icon on the jobs dashboard and none on the exceptions dashboard.

## [0.8.6] - 2026-07-13

### Security
- **`Themia.Quartz`** and **`Themia.Exceptional.AspNetCore`** — dashboard HTML is now served with
  `Cache-Control: no-store, no-cache, must-revalidate` (+ `Pragma: no-cache`). Neither dashboard set any
  cache header, so a page behind the `Authorize` gate stayed in the browser's cache: after an admin session
  timed out, the rendered dashboard could still be re-displayed from the **back/forward cache** — served
  from memory **without contacting the server at all**, so `Authorize` never ran and the stale page looked
  live. `no-store` also disables bfcache in Chrome/Firefox, which is the mechanism in play. The gate itself
  was never bypassed: a request that reaches the server has always been denied correctly. Static dashboard
  assets (CSS/JS/icons) stay cacheable — they are not sensitive.

### Added
- **`ThemiaQuartzOptions.OnDenied`** and **`ExceptionalDashboardOptions.OnDenied`** — optional hook run when
  `Authorize` denies a request, instead of returning the bare deny status. Lets the host redirect an expired
  session to its login page; previously a timed-out admin landed on a blank 404 with no explanation. Opt-in:
  `null` (the default) keeps the existing route-hiding 404 / `DeniedStatusCode`. A hook that throws still
  fails closed with that status — it can never serve the dashboard — and a genuine not-found (unknown
  exception id) does not invoke it.

## [0.8.5] - 2026-07-13

### Fixed
- **`Themia.Quartz`** — a configured `CustomFavicon` now actually wins the browser tab. It was emitted
  *alongside* the seven bundled PNG favicons, which declare explicit `sizes` while the adopter's link
  declared none — so the browser's size-preference algorithm picked a bundled icon and setting the option
  looked like a no-op. A set `CustomFavicon` now **replaces** the bundled set instead of competing with it
  (an adopter who supplies an icon has opted out of ours); when unset, the bundled favicons are emitted as
  before. The link's `type` is also derived from the URL extension (`.svg` → `image/svg+xml`, `.png` →
  `image/png`, `.ico` → `image/x-icon`, …) and omitted when unrecognized, rather than being absent (0.8.4)
  or hardcoded to `image/x-icon` (≤ 0.8.3, which mis-declared a PNG or SVG). Completes the fix started in
  0.8.4: guarding the empty `href` stopped a *broken* link from displacing the bundled icons, but left a
  *working* one unable to displace them.

## [0.8.4] - 2026-07-12

### Fixed
- **`Themia.Quartz`** — the jobs dashboard no longer emits an empty `CustomFavicon`/`CustomStyleSheet`
  `<link>`. Both were emitted unconditionally, so an adopter who left the option at its default (`""`)
  shipped `href=""` — which the browser resolves to the page URL itself and fetches the dashboard HTML as
  an icon/stylesheet. The favicon link is emitted **last**, so it won and displaced the seven bundled PNG
  favicons for every adopter who never touched the option. Both links are now omitted when unset (parity
  with `Themia.Exceptional.AspNetCore`, which already guarded this). The icon link also no longer hardcodes
  `type="image/x-icon"`, which mis-declared the MIME type of an adopter's PNG.

### Changed
- **`Themia.Quartz`** — the dashboard `<footer>` and its link carry `dashboard-footer` classes with their
  colours in `Content/Site.css`, instead of inline `style=` attributes. Completes the 0.8.1 reclassing: the
  footer was the last place an adopter stylesheet still needed `!important`, and without it a dark theme
  ended the page in a light-grey strip.
- **`Themia.Exceptional.AspNetCore`** — new `ExceptionalDashboardOptions.Heading` drives the list page's
  `<h1>`, falling back to `Title` when unset (so existing behaviour is unchanged). `Title` now drives only
  the document title. Lets an adopter whose injected `BodyStartHtml` header bar already carries the branding
  keep an unambiguous browser-tab title (`Title = "Contoso Exceptions"`) without the page restating it
  (`Heading = "Exceptions"`).

## [0.8.3] - 2026-07-12

### Fixed
- **`Themia.Quartz`** — `AddThemiaQuartz` is now **additive**: every `configure` delegate is applied to the
  same `ThemiaQuartzOptions` instance, in call order (last writer of a given property wins). It previously
  built a fresh options object per call and registered it with `TryAddSingleton`, so the **first** call won
  outright and every later call's settings were discarded silently — no exception, no warning. This made the
  dashboard unconfigurable for anyone consuming it through `Themia.Modules.Scheduling`, which itself calls
  `AddThemiaQuartz` to wire `VirtualPathRoot`/`Authorize`: an app that then called `AddThemiaQuartz` to set
  `HeadHtml`/`CustomStyleSheet`/`ProductName` had those dropped, and an app that called it *first* instead
  lost the module's routing and authorization wiring (dashboard mounted at the wrong path, left deny-all).
  Apps calling `AddThemiaQuartz` exactly once are unaffected.

## [0.8.2] - 2026-07-12

### Fixed
- **`Themia.Exceptional.AspNetCore`** — the dashboard now emits
  `<meta name="viewport" content="width=device-width, initial-scale=1">`. Without it a mobile browser
  laid the page out at ~980px and zoomed out to fit, leaving the dashboard unreadable on a phone (the
  jobs dashboard has always emitted one). It is the same tag for every adopter, so it belongs in the
  default chrome rather than in each adopter's `HeadHtml`; it is emitted *before* `HeadHtml`, so an
  adopter wanting a different viewport policy can still override it.

## [0.8.1] - 2026-07-12

### Added
- **`Themia.Quartz`** and **`Themia.Exceptional.AspNetCore`** — `HeadHtml` and `BodyStartHtml` on
  `ThemiaQuartzOptions` / `ExceptionalDashboardOptions`: raw-HTML slots emitted verbatim at the end of
  the dashboard `<head>` (after the built-in CSS and `CustomStyleSheet`, so they override both) and
  immediately after `<body>` opens. They close the gaps CSS alone cannot — a back-link to the host app,
  a theme toggle, a header bar on the exceptions page, a `<meta name="viewport">`. Both default to empty
  and are **not encoded**: trusted, adopter-authored markup only, never built from user input.

### Changed
- **`Themia.Exceptional.AspNetCore`** — the list page now emits `<table class="errors">` with
  `<thead>`/`<tbody>` and wraps pagination in `<nav class="pager">` (was a bare unclassed `<table>` and
  `<p>`), so adopter stylesheets get stable hooks instead of positional selectors like
  `body > p:last-of-type`.
- **`Themia.Quartz`** — the scheduler dashboard's status tiles carry `stat-executed` / `stat-failed` /
  `stat-executing` / `stat-activity` / `stat-counts` classes and their colours moved from inline
  `style=` attributes into `Content/Site.css`, so an adopter stylesheet can restyle them without
  `!important`.

## [0.8.0] - 2026-07-11

### Added

- `Themia.Framework` metapackage — assembly-less bundle of the framework core set (Core, Logging,
  Caching, Services, MultiTenancy, Mediator, MultiTenancy.Mediator, Data.Abstractions,
  Framework.AspNetCore). Deliberately excludes the data peer: adopters add exactly one
  `Themia.Framework.Data.{EFCore|Dapper}.{provider}` package. Quickstart = two references.
- README "Which packages do I reference?" section — quickstart + scenario matrix + peer-coupling
  caveat.

## [0.7.2] - 2026-07-09

### Fixed
- **`Themia.Modules.Export`** (#147) — the EF `ExportDbContext` was registered through a **singleton**
  `IDbContextFactory` + a scoped bridge, so its scoped `ITenantContext` ctor dependency resolved from the
  **root** provider (a `ValidateScopes` crash in Development; wrong/absent tenant in production). Now
  registered scoped via `AddDbContext`, so tenancy resolves from the request/job scope. Same fix already
  shipped for `Themia.Modules.Pdf` in 0.7.0.

## [0.7.1] - 2026-07-08

### Added
- **`Themia.Exceptional.AspNetCore`** — `ExceptionalDashboardOptions.CustomStyleSheet` and
  `CustomFavicon`: inject an app stylesheet/favicon into the exceptions dashboard `<head>` (the custom
  stylesheet is emitted after the built-in CSS so its rules win), letting the dashboard match the host
  app — parity with the jobs dashboard's `ThemiaQuartzOptions.CustomStyleSheet`/`CustomFavicon`.

## [0.7.0] - 2026-07-07

### Added
- **`Themia.Framework.Data.Dapper`** — `ITenantQueryFactory.For<T>(bool includeGlobalRecords)`
  per-query global-inclusion override.
- **`Themia.Modules.Pdf`** — tenant-aware HTML/PDF template store (`net10.0`) with global-default
  fallback and a render-by-key service over the neutral `Themia.Pdf`. EF Core peer (SQL Server,
  PostgreSQL) + Dapper peer (SQL Server, PostgreSQL, MySQL); one FluentMigrator schema owns
  `pdf_templates` for both peers.

## [0.6.9] - 2026-06-29

### Added
- **`Themia.Modules.Export`** — tenant-aware async export module (`net10.0`). Exports are defined
  via `IExportDefinition<TParams>` (keyed, registered by DI), triggered on-demand or on a cron
  schedule via Quartz, and delivered as a signed Storage link. Completion and failure events
  dispatch Notifications. A background cleanup job purges runs older than 7 days, and module startup
  reconciles runs left in `Running` by a host restart (older than `StaleRunGracePeriod`) to `Failed`.
  FluentMigrator schema covers PostgreSQL and SQL Server (the engines with an EF Core provider today).
- **`IDataFilterScope.BypassSoftDeleteFilter()`** (`Themia.Framework.Data.EFCore` and
  `Themia.Framework.Data.Dapper.*`) — scoped opt-in that suppresses the `IsDeleted = false`
  global query filter for a single export run when `IExportDefinition.AllowsIncludeSoftDeleted`
  is `true`. Not intended for general use outside the export pipeline.

## [0.6.8] - 2026-06-24

### Added
- **`Themia.Export`** — neutral tabular-data export contract + CSV writer: typed `ExportColumn<T>`
  selectors, report headers, and computed summary rows (`AggregateKind`). `net8.0;net10.0`, no
  framework dependency, Serenity-free. `AddThemiaExport()` registers `ICsvExporter`.
- **`Themia.Export.Excel`** — ClosedXML `.xlsx` backend over the same contract: themed tables,
  per-column number format/alignment, computed summary rows, and font-free column sizing (no
  full-sheet auto-fit). `AddThemiaExcelExport()` registers `IExcelExporter`.

## [0.6.7] - 2026-06-23

### Added
- `AuthResponse.FromTokens(AuthTokens)` (in `Themia.Modules.Identity.Abstractions`) — a single mapper
  for the `AuthTokens.ExpiresInSeconds` → `AuthResponse.ExpiresIn` wire bridge, replacing the positional
  construction repeated at the login, refresh, and external-login endpoints.

### Changed
- **(breaking)** `OidcExternalAuthProvider` and `ExternalAuthenticationFlow` (in
  `Themia.Modules.Identity.ExternalAuth.AspNetCore`) are now `internal`. They are pure DI implementations
  resolved through `IExternalAuthProvider` / `IExternalAuthenticationFlow`; consumers never need the
  concrete types. See [MIGRATION.md](MIGRATION.md#067).

### Fixed
- Documentation: the 0.6.6 MIGRATION note now warns bundled consumers that external login is no longer
  auto-wired by `AddThemiaIdentityAspNetCore` — they must call `AddThemiaExternalAuth()` (and
  `ValidateThemiaExternalAuth()` to fail-fast) or the endpoint 500s on first request.

## [0.6.6] - 2026-06-23

### Added
- **`Themia.Modules.Identity.Tokens.AspNetCore`** — persistence-free JWT access-token issuance, extracted
  from `Themia.Modules.Identity.AspNetCore`: `AccessTokenService` (the default `IAccessTokenService`),
  symmetric signing, `JwtOptions`, the shared `AuthTokenIssuer`, and the `AddThemiaIdentityTokens`
  registration. Depends only on `Themia.Modules.Identity.Abstractions` — no user store required.
- **`Themia.Modules.Identity.ExternalAuth.AspNetCore`** — external OAuth/OIDC login, extracted from
  `Themia.Modules.Identity.AspNetCore`: `OidcExternalAuthProvider`, the provider registry, the
  `AddThemiaExternalAuth` builder, the external-login flow/hooks, `MapIdentityExternalAuthEndpoints`, and
  the `ValidateThemiaExternalAuth` external-only DI guard (requires `IExternalLoginService` + the token
  seams but **not** `IUserService`). Depends only on `Themia.Modules.Identity.Abstractions`, enabling
  bring-your-own-user-store external login.

### Changed
- **(breaking)** The external-auth and JWT-issuance types — plus the `AuthResponse` response record —
  moved out of `Themia.Modules.Identity.AspNetCore` into the two new packages (namespace changes);
  `AuthResponse` now lives in `Themia.Modules.Identity.Abstractions.Authentication`. Bundled consumers
  update `using` directives only — `Themia.Modules.Identity.AspNetCore` re-references both new packages, so
  the types stay available. See [MIGRATION.md](MIGRATION.md#066).

## [0.6.5] - 2026-06-23

### Changed
- Bumped the **`Microsoft.IdentityModel.*` family to 8.19.1** (Protocols, Protocols.OpenIdConnect,
  Tokens, JsonWebTokens, Logging, and `System.IdentityModel.Tokens.Jwt`), pinned as a unit to override
  the 8.0.1 that `JwtBearer 10.0.9` resolves transitively. Dependabot now groups the family
  (`identitymodel`) so it always moves together. See [MIGRATION.md](MIGRATION.md#065).

### Fixed
- `OidcExternalAuthProvider` — key-rotation recovery under IdentityModel 8.x. The new versions
  rate-limit `ConfigurationManager.RequestRefresh()` (a refresh-flooding guard), so the previous
  "force a metadata refresh and retry in the same request" no longer refetched and a freshly-rotated
  IdP signing key failed validation. The provider now fetches metadata + JWKS **directly** (one shot,
  bypassing the cached manager's cooldown) on a rotation signature-failure and retries once, so login
  recovers within the same request. Reaching that path requires a successful code exchange, so it is not
  an unauthenticated refresh vector.

## [0.6.4] - 2026-06-23

> **Upgrade straight to 0.6.4 — skip 0.6.3.** Because of a release-pipeline race (the 0.6.3
> publish job sat in the `nuget` approval gate while the fixes below merged, then published the
> *original* 0.6.3 commit and the later release runs self-skipped on the now-existing tag), the
> packages published as **0.6.3 do not contain the two fixes below** — they shipped FluentMigrator
> 7.2.0 and the deadlock-prone MySQL claim. 0.6.4 is 0.6.3 *as intended*. See [MIGRATION.md](MIGRATION.md#064).

### Fixed
- `Themia.Modules.Notifications.MySql` — the outbox claim deadlocked under concurrent drainers
  (`MySqlException: Deadlock found when trying to get lock`). InnoDB's default REPEATABLE READ takes
  gap/next-key locks on the `(status, next_attempt_at)` range scan that two claimers can deadlock on
  even with `FOR UPDATE SKIP LOCKED` (which only skips row locks). The claim transaction now runs at
  `READ COMMITTED` (no gap locks) with a bounded retry on error 1213. PostgreSQL and SQL Server are
  unaffected.

### Changed
- Bumped **FluentMigrator** and its PostgreSQL/MySQL/SQL Server runners `7.2.0 → 8.0.1`. Transparent
  to consumers using `ThemiaMigrations.Run(...)`; see [MIGRATION.md](MIGRATION.md#064) if you
  reference the FluentMigrator runner packages directly.
- Grouped Dependabot updates by package family (FluentMigrator, EF Core, Testcontainers, Quartz,
  Serilog, AWS SDK, Roslyn, ASP.NET Core, Microsoft.Extensions, xUnit) so a shared version moves in a
  single PR — prevents the split, mutually-conflicting per-package PRs that triggered this release race.

## [0.6.3] - 2026-06-23

### Added
- `Themia.Modules.Notifications` — tenant-aware notifications module over the `Themia.Notifications`
  core. A transactional outbox (`IOutboxStore`, staged in the caller's unit of work), a
  near-real-time background drainer (`OutboxDrainer` + `DrainSignal`) with per-engine atomic claim
  (PostgreSQL/MySQL `FOR UPDATE SKIP LOCKED`, SQL Server `READPAST/UPDLOCK` + `OUTPUT`), lease-based
  reclaim of crashed drainers, and exponential backoff → dead-letter (a `FormatException` is treated
  as a permanent failure). An `INotificationDispatcher` routes events to channels via per-tenant/user
  `NotificationPreference` (external channels enqueue; in-app writes directly). In-app notification
  store, per-tenant `TenantProviderConfig` resolver, EF Core + Dapper store peers over one
  FluentMigrator schema (PostgreSQL + MySQL + SQL Server), and an `AddThemiaNotificationsModule` DI
  extension. Targets `net10.0`.
- `Themia.Modules.Notifications.PostgreSql` / `Themia.Modules.Notifications.MySql` /
  `Themia.Modules.Notifications.SqlServer` — per-provider packages, each bundling the engine's
  Notifications SQL dialect (atomic outbox claim) and its database driver, registered via
  `AddThemiaNotificationsPostgreSql` / `AddThemiaNotificationsMySql` / `AddThemiaNotificationsSqlServer`.
  Target `net10.0`.

## [0.6.2] - 2026-06-22

### Added
- `Themia.Notifications` — neutral notification sending core. `NotificationMessage` model, channel
  senders (`IEmailSender` / `ISmsSender` / `IPushSender` seam), an `INotificationTemplateRenderer`
  (Handlebars.Net, used directly — no PuppeteerSharp/Chromium coupling), an SMTP email provider
  (`SmtpEmailSender` + `SmtpEmailOptions`, `System.Net.Mail`), an HTTP-SMS provider base
  (`HttpSmsSenderBase`), logger dev stubs, and an `AddThemiaNotifications` DI extension. Targets
  `net8.0;net10.0`. First slice of the Notifications module (the tenant-aware outbox/dispatcher follows
  in `Themia.Modules.Notifications`).

## [0.6.1] - 2026-06-22

### Added
- `Themia.Exceptional` — opt-in request-context capture (`ExceptionalOptions.CaptureRequestContext`)
  recording request headers, cookies, query, form, and server variables into a new nullable
  `RequestContext` column, with a configurable `Redactor` (default masks Authorization/Cookie/secret-named
  values; set to `null` to capture raw). A new forward-only migration adds the column across SQL Server /
  MySQL / PostgreSQL.
- `Themia.Exceptional.AspNetCore` — StackExchange.Exceptional-style dashboard: formatted stack trace,
  request-context sections (Server Variables / Headers / Cookies / Query / Form), relative time + summary
  header in the list, and protect/delete actions (POST behind a self-contained double-submit CSRF token).
  New options `EnableActions` and `ShowRequestContext`.

### Security
- Request-context capture is **off by default**. When enabled, the default `Redactor` masks the
  `Authorization`/`Cookie`/`Set-Cookie` headers and values whose key matches a secret-name pattern
  (`password`/`secret`/`token`/`apikey`/`session`). Other captured values — including cookies whose
  names don't match that pattern — are stored as-is; consumers needing stricter scrubbing supply a
  custom `Redactor`, and `Redactor = null` captures everything raw.

## [0.6.0] - 2026-06-21

### Added

- `Themia.Pdf` — neutral HTML→PDF rendering core. `IHtmlTemplateRenderer` (Handlebars.Net template
  merge) and `IPdfRenderer` (PuppeteerSharp headless-Chromium HTML→PDF) with a managed browser
  lifecycle, configurable Chromium provisioning (`ExecutablePath` / `DisableAutoDownload`), and an
  `AddThemiaPdf` DI extension. Targets `net8.0;net10.0`. First Phase-2 package. (ported from
  ezy-assets `ContractPdfService`)

## [0.5.6] - 2026-06-18

### Added

- **Typed `TenantId` construct/extract** in `Themia.Framework.Core` — `TenantId.From(int)`/`From(long)`/
  `From(Guid)` factories (canonical string encoding: invariant decimal for integers, lowercase `"D"`
  format for GUIDs) plus `AsInt32()`/`AsInt64()`/`AsGuid()` (throw `FormatException` on mismatch) and
  no-throw `TryAsInt32`/`TryAsInt64`/`TryAsGuid`. Lets int/long/guid apps adopt the string-keyed
  `TenantId` without hand-formatting at every call site, and centralizes the canonical encoding in one
  place so round-tripping can't drift.
- **`ClaimsTenantResolutionStrategy`** in `Themia.MultiTenancy` — resolves the tenant from an
  authenticated principal's claim (claim type via `MultiTenancyOptions.ClaimType`, default `tenant_id`),
  opt-in via `MultiTenancyBuilder.UseClaimsStrategy()`. Returns a fully **resolved** result carrying a
  minimal `TenantInfo` built from the claim, so resolution needs **no `ITenantStore` catalog** — the
  claim *is* the tenant. The natural fit for JWT apps (coord #0003).

## [0.5.5] - 2026-06-18

### Added

- **Consumer-exception → ProblemDetails mapping** in `Themia.AspNetCore` — `IProblemMappable` (implement on
  a consumer exception) and `services.AddThemiaProblemMapping<TException>(...)` (register a mapper for a
  type you don't own). Lets existing apps adopt `UseThemiaProblemDetails()` **without** replacing their
  exception types or rewriting throw sites. Both seams feed one write path and emit the same contract as
  the typed exceptions: `traceId`/`errorCode`/metadata extensions, a `ValidationProblemDetails` 400 `errors`
  dictionary (via `ValidationPropertyName`), and `Retry-After` header + `retryAfterSeconds` extension (via
  `RetryAfterSeconds`). Unblocks the ezy-assets middleware swap over its own ~585-throw-site taxonomy
  (coord #0002).

## [0.5.4] - 2026-06-18

### Added

- **`Themia.AspNetCore.Exceptions.RateLimitException`** → HTTP **429** via `ProblemDetailsMiddleware`,
  emitting a `Retry-After` header and a `retryAfterSeconds` problem extension. For rate-limit/cooldown
  paths (e.g. OTP resend) that previously had to fall back to a generic 400. `RetryAfterSeconds` is a
  domain value, so the exception stays HTTP-agnostic (the middleware owns the type→status map). Unblocks
  the ezy-assets Phase-1 middleware swap (coord #0001).

## [0.5.3] - 2026-06-17

### Added

- **`Themia.Storage`** (neutral core, `net8.0;net10.0`) — a framework-free object-storage
  abstraction: `IStorageProvider` (`Put`/`Get`/`Exists`/`Delete`/`GetPresignedUrl` over opaque
  keys) and a **Local filesystem backend** (`LocalStorageProvider`) with key sanitization
  (traversal/absolute keys rejected) and HMAC-SHA256 presigned URLs (`LocalUrlSigner`) that give
  the Local backend the same time-limited, tamper-evident URLs as S3/R2.
- **`Themia.Storage.S3`** (neutral, `net8.0;net10.0`) — an S3-compatible backend
  (`S3StorageProvider`, on `AWSSDK.S3`) that also drives **Cloudflare R2** and MinIO via a
  configured `ServiceUrl` + path-style addressing.
- **`Themia.Modules.Storage`** (net10.0) — tenant-aware object storage: `ITenantStorage` with
  **tenant key-prefix isolation**, DB-backed object metadata + **per-tenant quota** over the
  `storage.storage_objects` FluentMigrator schema (PostgreSQL + SQL Server), runnable on either
  data peer (**EF Core or Dapper**), DI-replaceable `IFileValidator` / `IFileScanner` seams, an
  `AddThemiaStorage().UseLocal()/UseS3()/UseR2()` builder, and an opt-in
  `MapThemiaStorageEndpoints` presigned-direct upload/download flow.
- **Presigned-upload reserve→complete flow.** `GetUploadUrlAsync` reserves a **pending** metadata row
  (quota-counted at the declared size but invisible to `Get`/`Exists` until confirmed); after the client
  uploads the bytes, `ITenantStorage.CompleteUploadAsync` (and the `POST /storage/complete` endpoint)
  stat the actually-stored object, reconcile the per-tenant quota to the **actual** size, and commit the
  reservation. Backed by a new nullable `storage_objects.committed_at` visibility marker and a provider
  `IStorageProvider.StatAsync` (metadata without a content stream).

### Security

- **Tenant isolation by construction** — every physical blob key is prefixed with the ambient
  tenant id, so one tenant can never address another's objects.
- **Upload validation** — size and content-type are validated (`IFileValidator`) before a write,
  with a DI-replaceable scan seam (`IFileScanner`) for malware checks.
- **Presigned-direct transfer** keeps object bytes off the application server (the client transfers
  straight to/from the backend), and secrets / credentials / presigned URLs are never logged.

## [0.5.2] - 2026-06-16

### Added

- **Pluggable external/OAuth login for Themia Identity.** New contracts in
  `Themia.Modules.Identity.Abstractions` (`IExternalAuthProvider`,
  `ExternalAuthRequest`/`ExternalIdentity`/`ExternalAuthResult`, `IExternalLoginService` +
  `ExternalLoginResult`, `IExternalAuthenticationFlow` +
  `ExternalLoginFlowResult`/`ExternalLoginOutcome`, `IExternalAuthenticationHooks`, the
  `ExternalLoginLink` entity, and `IUserService.CreateExternalUserAsync`) let any OAuth/OIDC
  provider plug into the same auth pipeline as password login.
- **`identity.external_logins` table** — tenant-scoped FluentMigrator migration
  (PostgreSQL + SQL Server) with a filtered-unique index per tenant + platform, plus EF Core and
  Dapper mappings. `ExternalLoginService` ships in the Identity core (`Themia.Modules.Identity`)
  and runs on both data peers: it resolves an existing link, otherwise auto-links by **verified**
  email, otherwise provisions a password-less user via the new password-less
  `CreateExternalUserAsync`.
- **`Themia.Modules.Identity.AspNetCore` external-auth stack** — a generic `OidcExternalAuthProvider`
  (server-side authorization-code→token exchange + id-token validation via JWKS/RS256 with
  `ConfigurationManager` auto-refresh, or HS256 with a channel secret), an
  `IExternalAuthProviderRegistry`, and a fluent
  `AddThemiaExternalAuth().AddGoogle(...).AddLine(...).AddProvider(...)/.AddOidc(...)` builder.
  `ExternalAuthenticationFlow` orchestrates the exchange, and `IExternalAuthenticationHooks`
  exposes DI-replaceable extension points.
- **Opt-in `MapIdentityExternalAuthEndpoints()`** — exposes
  `POST /auth/external/{provider}` (headless code-exchange) returning the **same**
  `AuthResponse { accessToken, expiresIn, refreshToken }` as login and rotating through
  `/auth/refresh`.
- **Reference providers: Google** (standard OIDC) and **LINE** (OIDC-ish, HS256 channel secret).
  Facebook / Microsoft / Telegram are deferred additive providers.

### Security

- **Auto-link only on a verified provider email.** A link is created automatically only when the
  provider asserts a verified email; an unverified email never links and is never persisted.
- **Server-side code exchange** keeps the client secret off the wire (never exposed or logged),
  with the id-token issuer / audience / signature / expiry all validated and the PKCE
  `code_verifier` forwarded. Provider failures return a **uniform 401** (404 only for an unknown
  provider). The flow is headless: the client owns `state` (CSRF).
- **Token-bound nonce validation.** If the id-token carries a `nonce` claim the client must supply
  the matching value (and vice-versa); the check is skipped only when neither side asserts a nonce.
  This closes the bypass where omitting the nonce field would skip validation on a token that
  actually carries one.
- **Verified-email auto-link is gated on account state.** A deactivated or locked-out account is
  never auto-linked to a new external credential (it is returned un-linked for the flow's
  active/lockout gate to block), so a later re-activation cannot silently inherit an external login.
- **Concurrent first-login is race-safe.** A lost race on the `(provider, subject)` link index *or*
  on the new user's unique name/email index is retried (bounded): the next pass resolves the
  existing link, auto-links by verified email, or derives a fresh user name — instead of surfacing
  a 500. The provisioning of a new user and its link remains atomic in one transaction.
- **Bounded discovery/JWKS connection age.** The OIDC discovery/JWKS client held by the singleton
  provider uses a `PooledConnectionLifetime` so DNS/endpoint changes are picked up despite the
  long-lived `ConfigurationManager`.
- **Refresh honours account state.** `IAuthenticationFlow.RefreshAsync` now rejects a refresh whose
  user is deactivated or locked out (returning `Invalid`), so deactivation/lockout takes effect
  immediately instead of only when the refresh token expires — closing a bypass that also predated
  the external-login slice.
- **Platform external login is repeatable.** The external-link lookup gained a platform (global,
  `tenant_id IS NULL`) fallback gated on `AllowPlatformLogin`, mirroring `FindByEmailAsync`. Without
  it, a platform user's second external login could fail on a data layer that hides global rows from
  tenant scopes (Dapper's default `IncludeGlobalRecordsForTenants=false`).
- **Failed transactions no longer leak EF change-tracker state.** `EfUnitOfWork.ExecuteInTransactionAsync`
  clears the change tracker when the work/save throws, so a retry on the same scoped `DbContext`
  (e.g. the race-retry loop) does not re-attempt the rolled-back writes.
- **`email_verified` accepts a string boolean.** Some OIDC providers serialize the claim as `"true"`
  rather than a JSON boolean; both forms are now honoured.

## [0.5.1] - 2026-06-15

### Added

- **`Themia.Modules.Identity.AspNetCore`** (net10.0) — JWT access-token issuance, revocable
  rotating refresh tokens with token-family reuse-detection (family invalidated on token reuse),
  JwtBearer validation scheme (`AddThemiaJwtBearer`), `AddThemiaIdentityAspNetCore` DI entry
  point, opt-in `MapIdentityAuthEndpoints()` (login / refresh / logout), and a DI-replaceable
  `IAuthenticationFlow` + `IAuthenticationHooks` extension pair.
- **`identity.refresh_tokens` table** — FluentMigrator migration (PostgreSQL + SQL Server);
  `RefreshTokenService` ships in the Identity core (`Themia.Modules.Identity`) and runs on both
  EF Core and Dapper data peers.
- **`IdentityModuleOptions.RefreshTokenLifetime`** — configurable refresh-token TTL (default 14 days).

### Changed

- **FluentMigrator upgraded to 7.2.0** (from 6.x). FM7 renamed the PostgreSQL generator id, so
  `IfDatabase("postgres")` matched nothing and the Postgres branch silently no-opped while
  `VersionInfo` recorded the migration as applied; all migrations now route via
  `IfDatabase("postgresql")`. Resulting schema is unchanged.
- **`Themia.Data.Migrations` references only the provider runners Themia supports** —
  `FluentMigrator.Runner.Postgres` / `.MySql` / `.SqlServer` — instead of the
  `FluentMigrator.Runner` meta-package, dropping seven unused providers (Db2, Oracle, Hana,
  Snowflake, Redshift, Firebird, SQLite) from the dependency graph.
- Routine dependency updates (TimeProvider.Testing, SqlKata, StackExchange.Redis, test SDKs).

### Fixed

- **FluentMigrator-dependent test projects no longer report "inconclusive" in Rider/ReSharper on
  Apple Silicon.** The `FluentMigrator.Runner` meta-package dragged in the x64-only
  `IBM.Data.Db2.dll`, whose PE machine header (AMD64) made the IDE force an x64 test host; with no
  x64 .NET installed on an arm64 machine the run aborted. Trimming to the used providers removes the
  x64 assembly so tests run natively (arm64). Headless `dotnet test` was unaffected.

### Security

- Login is **anti-enumeration, uniform-401**: an argon2id dummy hash is computed on not-found /
  inactive / locked-out paths to equalize timing across all failure modes, preventing username
  enumeration via response-time side-channel.

## [0.5.0] - 2026-06-14

### Added
- `Themia.Modules.Identity.Abstractions` and `Themia.Modules.Identity`: tenant-aware Identity core —
  user/role/claim store with full account lifecycle (lockout, email/phone confirmation + password-reset
  tokens, a 2FA flag), argon2id password hashing, the `ICurrentUser` principal + `ClaimsPrincipalFactory`,
  and ASP.NET Core authorization integration. Runs on either data peer (EF Core or Dapper) over a
  FluentMigrator schema (PostgreSQL + SQL Server). Platform (cross-tenant) users are modeled as global
  records (`tenant_id IS NULL`). First slice of the full Identity provider (JWT → 0.5.1, external/LINE
  login → 0.5.2).

## 0.4.10 — 2026-06-13

### Fixed

- **`ProblemDetailsMiddleware` no longer turns a client-aborted request into a 500.** When the client
  disconnects mid-request, the resulting `OperationCanceledException` was caught by the generic handler,
  logged at `Error`, and written as a 500 to a dead connection. It is now treated as cancellation flow: when
  `HttpContext.RequestAborted` is signalled, the middleware logs at `Debug` and lets the cancellation
  propagate without writing a response (checked ahead of the response-already-started path, so a client abort
  is never logged as an error). A genuine (non-client-abort) `OperationCanceledException` still takes the
  generic 500 path.

## 0.4.9 — 2026-06-13

### Added

- **Tenant-isolation analyzers (THEMIA103/104).** `Themia.Analyzers` now ships two build-time rules
  (category `Themia.Isolation`, Warning) closing DECISION #6's by-construction gap: **THEMIA103** flags
  raw Dapper connection access (`IDapperConnectionContext.GetOpenConnectionAsync`), steering to
  `ITenantQueryFactory.For<T>()`; **THEMIA104** flags `DbSet<T>.Find/FindAsync`, which bypasses
  `ThemiaDbContext`'s tenant post-check for already-tracked entities, steering to `DbContext.FindAsync<T>()`
  / `IReadRepository.GetByIdAsync()`. Both stay silent inside the `Themia.Framework.Data.*` assemblies and
  fire everywhere else. Deliberate bypasses use standard suppression (`#pragma`/`[SuppressMessage]`).

### Changed

- **`Themia.Analyzers` now flows to consumers of the `Themia.Framework.Data.*` packages.** Adopters of a
  Themia data package will see Themia analyzer warnings — the new isolation gates plus the pre-existing
  THEMIA101 (catch-log-rethrow) / THEMIA102 (sync-over-async) hygiene rules. Configure severity or suppress
  per `.editorconfig`. See [MIGRATION.md](MIGRATION.md).

## 0.4.8 — 2026-06-12

### Added

- **Persistent Quartz (AdoJobStore), default-on.** `Themia.Modules.Scheduling` now registers and starts a
  Quartz.NET scheduler backed by AdoJobStore — the `qrtz_*` schema is created in a dedicated `quartz` schema by a
  FluentMigrator migration (PostgreSQL + SQL Server, run through `ThemiaMigrations.Run`), with
  `UseSystemTextJsonSerializer()` (no Newtonsoft) and `UseProperties = true`. Scheduled jobs now survive a
  restart. Set `SchedulingModuleOptions.UsePersistentStore = false` to keep a host-supplied scheduler.

### Fixed

- **Persistent Quartz on case-sensitive SQL Server collations.** The SQL Server AdoJobStore `TablePrefix` and
  the migration's existence guard now use the uppercase `QRTZ_*` table names that the verbatim Quartz DDL
  creates, instead of lowercase. A case-insensitive collation (the default) masked the mismatch, but under a
  case-sensitive collation Quartz could not resolve the tables and the cutover replay re-ran the DDL. Covered by
  a case-sensitive-collation integration test.

## 0.4.7 — 2026-06-12

### Changed

- **`Themia.Modules.Scheduling`** now creates its schema through FluentMigrator (the shared
  `Themia.Data.Migrations` runner, DECISION #6) instead of EF Core migrations, and is **provider-agnostic
  over PostgreSQL and SQL Server** (was PostgreSQL-only). The module selects the EF provider and migration
  engine from the app's registered `IDatabaseProvider`, so it now **requires** one
  (`AddThemiaPostgres`/`AddThemiaSqlServer`). Execution history remains process-wide (the `Default`
  connection, never tenant-routed).
- `AddThemiaDbContext` (and thus `AddThemiaPostgres`/`AddThemiaSqlServer`) now registers the active
  `IDatabaseProvider` in DI so modules can resolve the app's database engine.

### Removed

- The scheduling module's EF Core migration artifacts and design-time `DbContext` factory — its schema is
  FluentMigrator-owned.

## 0.4.6 — 2026-06-12

Foundation slice of the FluentMigrator-authority program (DECISION #6): the FluentMigrator runner that
was triplicated inside the three `Themia.Exceptional.*` provider packages becomes one neutral package
that any neutral core or framework module can hand its migrations to.

### Added

- **`Themia.Data.Migrations`** — a neutral (`net8.0;net10.0`) shared FluentMigrator runner.
  `ThemiaMigrations.Run(MigrationEngine engine, string connectionString, params Assembly[] migrationAssemblies)`
  selects the engine's processor (`Postgres`/`MySql`/`SqlServer`), scans the supplied assemblies, and
  applies pending migrations (`MigrateUp`), wrapping failures in an `InvalidOperationException` that names
  the engine.

### Changed

- The `Themia.Exceptional.*` packages now apply their schema migration through the shared runner instead
  of each carrying an identical inline runner. The adopter-facing `AddThemiaExceptional{Postgres,MySql,SqlServer}`
  API is unchanged. The provider-author extension `AddThemiaExceptionalProvider` now takes a
  `MigrationEngine` instead of an `Action<IMigrationRunnerBuilder>` + display-name pair.

## 0.4.5 — 2026-06-11

SQL Server provider for the EF Core data layer — the EF side starts catching up with the three-engine
Dapper set (DECISION #6: EF and Dapper are selectable first-class peers). The EF layer is restructured
into per-engine provider packages, and framework-column naming is now explicit so adopters keep
idiomatic casing for their own tables.

### Added

- **`Themia.Framework.Data.EFCore.SqlServer`** — SQL Server EF Core provider (`AddThemiaSqlServer`,
  `SqlServerDatabaseProvider`) with DB-per-tenant connection routing, plus a full integration suite
  (Testcontainers mssql 2022) covering tenant isolation, audit, soft delete, `rowversion`
  concurrency, and the naming split.
- **`Themia.Framework.Data.EFCore.PostgreSql`** — the PostgreSQL provider, extracted from the core
  package into its own per-engine package (mirrors the Dapper layer topology).
- `DatabaseConnectionStringResolver` — shared tenant-or-default connection-string resolution in core,
  used by both providers so the resolution rule cannot drift between engines.

### Changed

- **(breaking)** `Themia.Framework.Data.EFCore` is now **provider-agnostic**: `AddThemiaPostgres`
  moved to `Themia.Framework.Data.EFCore.PostgreSql`, and core no longer references Npgsql or
  EFCore.NamingConventions.
- **(breaking)** Framework columns (entity key + audit/tenant/soft-delete/concurrency) are mapped to
  explicit snake_case in `ThemiaDbContext`; the providers no longer force a global naming convention,
  so adopter columns follow the EF provider default (PascalCase on SQL Server). Whole-model
  snake_case remains available via the standard EF mechanism: reference `EFCore.NamingConventions`
  and pass `configureOptions: o => o.UseSnakeCaseNamingConvention()` — the provider packages no
  longer carry that dependency.

### Removed

- **(breaking)** `AddThemiaDbContextWithProvider` (string-name provider factory) — call the
  per-engine `AddThemiaPostgres` / `AddThemiaSqlServer` entry points instead.

### Fixed

- **Cross-tenant leak via `DbSet.Find`/`FindAsync`** — EF's pre-compiled entity-finder query baked
  the first-seen ambient tenant into the cached by-PK plan (the runtime filter was rooted at a static
  property). The filter is now rooted at the context instance, so every path — including `Find` —
  parameterizes the tenant per execution. Pre-existing since the EF data layer shipped; exposed by
  the new SQL Server integration suite. Analysis:
  `docs/2026-06-11-efcore-sqlserver-find-isolation-issue.md`.

## 0.4.4 — 2026-06-10

SQL Server engine for the Dapper data layer — completes the three-engine set (PostgreSQL, MySQL, SQL Server),
so a Dapper-first app on SQL Server gets the framework's tenant isolation, audit, soft-delete, and
unit-of-work guarantees.

### Added

- **`Themia.Framework.Data.Dapper.SqlServer`** — SQL Server engine for the Dapper data layer
  (`Microsoft.Data.SqlClient` + SqlKata `SqlServerCompiler`). Completes the three-engine set
  (PostgreSQL, MySQL, SQL Server). Native `uniqueidentifier`↔`Guid` mapping, `OFFSET/FETCH` paging
  (`UseLegacyPagination = false`), `datetime2(7)` audit timestamps via a `DbType.DateTime2`
  `DateTimeOffset` handler, and store-generated `INT IDENTITY(1,1)` keys via native `scope_identity()`.
  Conformance is Dapper-only (the EF data layer remains PostgreSQL-only), proven against a real SQL Server
  container.

### Changed

- The per-engine `DateTimeOffset` type-handler registration is now a single shared mechanism in the Dapper core
  (`DapperConfiguration.ConfigureEngine`). Because Dapper's type-handler registry is process-global, registering
  two engines in one process now **fails fast** with a clear error instead of silently corrupting one engine's
  timestamp writes — a single Themia Dapper engine per process was always the contract; it is now enforced.

## 0.4.3 — 2026-06-10

MySQL engine for the Dapper data layer — the sibling to the PostgreSQL engine, so a Dapper-first app on MySQL
gets the framework's tenant isolation, audit, soft-delete, and unit-of-work guarantees.

### Added

- **`Themia.Framework.Data.Dapper.MySql`** — MySQL engine for the Dapper data layer (`MySqlConnector` +
  SqlKata `MySqlCompiler`), registered via `AddThemiaDapperMySql`. Honours the full shared data-layer contract
  (tenant isolation, audit, soft-delete, unit of work) — proven by the conformance suite against `mysql:8.4`.
  `GuidFormat=Char36` is enforced for Guid keys; store-generated keys use `LAST_INSERT_ID()` (AUTO_INCREMENT
  integers; store-generated UUID remains PostgreSQL-only).

## 0.4.2 — 2026-06-10

Write-path tenant isolation: both data layers now reject a cross-tenant `UPDATE`/`DELETE`, closing the EF
write gap where a detached entity carrying another tenant's primary key could mutate that tenant's row.

### Changed

- **Write-path tenant isolation is now enforced on both data layers.** A tenant-scoped `UPDATE`/`DELETE`
  that targets a row outside the current tenant throws `ConcurrencyException` (EF verifies the stored row's
  tenant by primary key; Dapper scopes the SQL predicate). `IDataFilterScope.BypassTenantFilter()` now also
  applies to writes as an admin/migration escape hatch on both layers.

## 0.4.1 — 2026-06-09

A Dapper (+ SqlKata) data layer as a first-class sibling to EF Core, behind a shared,
provider-agnostic abstraction (specifications, repositories, unit of work) with multi-tenant
isolation, audit, soft-delete, and a dual-provider conformance suite — PostgreSQL first.

### Added

- **`Themia.Framework.Data.Abstractions`** — provider-agnostic data-access contracts: `ISpecification<T>`
  (+ `Specification<T>` base and And/Or/Not combinators), `IReadRepository`/`IRepository`, `IUnitOfWork`/
  `ITransactionScope`, `IDataFilterScope` (tenant-filter bypass), `ICurrentUserAccessor`, `PagedResult<T>`,
  and a `ConcurrencyException` raised when a single-entity update/delete affects no rows (a lost write —
  missing row, concurrent delete, or outside the tenant scope) on both the Dapper and EF Core layers.
- **`Themia.Framework.Data.Dapper`** + **`Themia.Framework.Data.Dapper.PostgreSql`** — a Dapper + SqlKata
  data layer implementing the shared contracts with multi-tenant isolation, audit, soft-delete, and a
  deferred-write unit of work, plus a tenant-seeded native-SqlKata path (`ITenantQueryFactory`) and an
  `ISpecification<T>`→SqlKata translator. PostgreSQL via `AddThemiaDapperPostgres`. (PostgreSQL this release;
  MySQL/SQL Server are planned 0.4.x follow-ups.)
- **`Themia.Framework.Data.EFCore`** now also implements the shared contracts via
  `AddThemiaDataRepositories<TContext>()` (`EfReadRepository`/`EfRepository`/`EfUnitOfWork`), so application
  code written against the abstraction runs on either the EF Core or the Dapper data layer. A Testcontainers
  conformance suite runs the same behavioural tests against both providers.

### Changed

- **`Themia.Framework.Data.EFCore` (PostgreSQL): automatic transient-fault retry (`EnableRetryOnFailure`)
  is no longer enabled.** A retrying EF execution strategy is incompatible with the user-initiated
  transactions now exposed via `IUnitOfWork.BeginTransactionAsync`. Hosts needing retry and not using
  manual transactions can re-enable it through the `configureOptions` delegate of `AddThemiaPostgres`.
- The Dapper data layer auto-stamps the ambient tenant on insert (matching the EF layer); the EF
  repository adapter now does the same. Inserting a global (null-tenant) row through the repository is
  therefore not possible while a tenant is ambient — seed global/shared rows via migrations or direct
  `DbSet`/raw SQL.

## 0.4.0 — 2026-06-07

Scheduling capability: a framework-neutral Quartz dashboard core + an EF-backed scheduling module.

### Added

- `Themia.Quartz` (`net8.0;net10.0`) — framework-neutral Quartz.NET dashboard, vendored from SilkierQuartz
  (re-namespaced `Themia.Quartz.Dashboard`) for full ownership. Provides `AddThemiaQuartz(...)` +
  `MapThemiaQuartz()`/`UseThemiaQuartz()`, a host-supplied `ThemiaQuartzOptions.Authorize` delegate
  (**deny-all when unset** — the cookie/login `AuthenticateController` is dropped; the host owns auth),
  the vendored `RecentHistory` execution-history contract (`IExecutionHistoryStore`) + an in-memory store,
  and a DI→scheduler-context store bridge. Validated end-to-end (routes, 403-when-denied, embedded
  dashboard content) on net8 + net10.
- `Themia.Modules.Scheduling` (`net10.0`) — `SchedulingModule : ThemiaModuleBase` wiring the dashboard +
  an **EF-backed global execution-history store** (`EfExecutionHistoryStore`, **not tenant-scoped** — the
  scheduler is process-wide admin infrastructure). Schema is created via an EF Core migration on
  `InitializeAsync`. The store creates a short-lived `DbContext` per operation via `IDbContextFactory`,
  so it is safe under concurrent Quartz job listener callbacks.

### Notes

- **`Themia.Quartz` is now System.Text.Json-only** — `Newtonsoft.Json`, `JsonSubTypes`, and
  `Microsoft.AspNetCore.Mvc.NewtonsoftJson` have been removed. The vendored SilkierQuartz dashboard's JSON
  layer was migrated to STJ: a polymorphic type-handler converter (replaces `JsonSubTypes`) + a
  `System.Type` converter, with a wire-format regression suite pinning the exact JSON output on both
  `net8.0` and `net10.0`.
- **`Themia.Modules.Scheduling` is PostgreSQL-only in this phase** (hardcoded Npgsql provider + `scheduling`
  schema); generalizing to the framework's multi-provider story is deferred. Its dashboard `Authorize`
  default is authenticated-only — hosts should tighten it to an admin check (the dashboard is platform-admin).

## 0.3.2 — 2026-06-07

P3 hardening: SqlServer write precision, de-duplicated provider registration, a shared engine
conformance test suite, and real DI-generator incrementality (clearing two 0.3.1 known limitations).

### Fixed

- `Themia.Exceptional` — write-side temporal parameters (INSERT/rollup/soft-delete/purge) are now bound
  with the provider's correct `DbType` via dialect-owned write parameters, so **SqlServer `datetime2`
  columns keep sub-3.33 ms precision** (Dapper's default `DateTime` inference rounded to legacy `datetime`,
  silently truncating on write). Postgres/MySQL behavior is unchanged.
- `Themia.SourceGenerator` — the DI registration generator is now **genuinely incremental**: all semantic
  analysis runs in the `transform` and the pipeline carries only equatable, compilation-free data (a
  registration record + a replayable `DiagnosticInfo`), so the output node caches across unrelated edits
  instead of re-running. Generated output and every diagnostic are byte-identical. Resolves the 0.3.1
  known limitation.

### Changed

- `Themia.Exceptional` — provider packages (`PostgreSql`/`MySql`/`SqlServer`) now delegate to a shared
  neutral `AddThemiaExceptionalProvider` helper; each provider package retains only its four deltas
  (method name, dialect, FluentMigrator runner call, display name). No behavior change.

### Tests

- `Themia.Exceptional` — the three engine integration suites now share an `ExceptionStoreConformanceTests`
  base (one `IExceptionStore` contract asserted identically on PostgreSQL/MySQL/SQL Server), replacing
  ~640 lines of triplicated tests; engine-specific tests (e.g. SqlServer `datetime2` precision) stay local.

## 0.3.1 — 2026-06-06

Hardening pass: unblock cross-assembly consumers of the DI generator, fix two EF Core correctness
issues, and sweep cheap wins across Exceptional / Mediator / tooling.

### Fixed

- `Themia.SourceGenerator` — the generated DI registration class (`Themia.Generated.ThemiaServiceRegistrations`)
  is now `internal`, fixing **CS0121** ambiguity when a consumer references a package that also uses the
  generator (e.g. `Themia.Mediator`) and runs the DI generator itself. Each assembly registers its own services.
- `Themia.Framework.Data.EFCore` — `Find`/`FindAsync` now read the **same tenant source as the runtime query
  filter** (the static `TenantContextAccessor` under `RuntimeTenantAccess`), so a Find can no longer disagree
  with the filter (and leak/hide a cross-tenant row) under non-standard wiring.
- `Themia.Framework.Data.EFCore` — optimistic concurrency on **PostgreSQL** now uses the server-maintained
  `xmin` system column (a `uint` rowversion shadow property), so a conflicting `SaveChanges` correctly throws
  `DbUpdateConcurrencyException` (previously the `byte[]` rowversion mapped to non-server-populated `bytea` and
  never fired).
- `Themia.Exceptional` — `ExceptionHash` includes `Source` and the inner-exception type in its fallback when
  `StackTrace` is null, reducing rollup collisions between distinct same-message errors.
- `Themia.Exceptional` — added an index on the purge predicate `(IsProtected, CreationDate)`, and the migration
  now throws a clear `NotSupportedException` for an unsupported database provider (instead of a silent no-op).

### Changed

- `Themia.SourceGenerator` — the DI registration generator now filters at the syntax level via
  `ForAttributeWithMetadataName` (attribute path) and narrowed syntax predicates with the semantic model
  (marker/registrar paths). This pipeline refactor does not alter generated output — the only output change in
  this release is the `internal` visibility fix listed above under Fixed. **Note:** full incremental-generation *caching* is
  not yet achieved — the pipeline data model still carries Roslyn symbols/syntax nodes across the
  `Collect()`/`Combine()` boundary (non-equatable, roots the compilation), so the output stage re-runs on every
  edit. Output-stage cache equality is tracked as a 0.3.2 follow-up (see Known limitations).
- `Themia.Exceptional` — the **dialect now owns From/To temporal parameter binding**
  (`IExceptionalSqlDialect.AddTemporalFilters` replaces `TemporalFilterDbType`); `ExceptionStoreEngine` takes
  `ExceptionalOptions` (single source for the rollup period).
- `Themia.Mediator` — `MediatorCachingOptions.KnownTypeSuffixes`/`KnownVerbPrefixes` are now
  `IReadOnlyList<string>` (immutable element access); `CacheableAttribute` expiration defaults to `0`
  ("not set") instead of `-1` (`int?` is not a valid attribute-argument type).

### Known limitations (0.3.x backlog)

- **Targeted for 0.3.2 (P3):** `Themia.Exceptional` — SqlServer `datetime2` write precision (Dapper infers
  legacy `datetime` ~3.33 ms on INSERT/rollup); extract a shared internal `AddThemiaExceptionalProvider` helper
  (DI/`RunMigration` triplicated ×3); shared parameterized conformance test harness over `IExceptionalSqlDialect`.
- **Targeted for 0.3.2 (P3):** `Themia.SourceGenerator` — complete DI-generator incrementality. The pipeline
  model (`DiscoveredTypeInfo`) carries `INamedTypeSymbol`/`ClassDeclarationSyntax`/`AttributeData` into the
  output node, defeating cache equality. Fix relocates all semantic analysis into the `transform` and emits
  equatable record types (registration record + a replayable `DiagnosticInfo`); snapshot/diagnostic tests pin
  the unchanged output. All-or-nothing (one symbol in the model defeats the cache), so it is its own task.
- **Deferred (P4):** `Themia.Exceptional` — `ListSql` uses `SELECT *` (project a summary column set together
  with the dashboard); the migration runs synchronously at DI-registration (consider a post-build migrate step).

## 0.3.0 — 2026-06-05

The **`Themia.Exceptional`** family: a framework-neutral exception-logging engine plus PostgreSQL,
MySQL/MariaDB, and SQL Server dialects (each proven against the real engine via Testcontainers).

### Added

- `Themia.Exceptional` — framework-neutral exception-logging engine: rollup-aware Dapper store
  (`IExceptionStore`/`ExceptionStoreEngine`), `IExceptionalSqlDialect` strategy, FluentMigrator schema,
  Serilog sink + HTTP enricher (scrubs Cookie/Authorization), and an opt-in request-body middleware.
  Request body captured by the middleware is now persisted to a `RequestBody` column on the
  `Exceptions` table and surfaced on `ExceptionEntry.RequestBody`.
- `Themia.Exceptional.PostgreSql` — PostgreSQL dialect (Npgsql) + `AddThemiaExceptionalPostgres(...)`.
  Registers `ExceptionalSerilogSink` and `HttpContextEnricher` as DI singletons for the host to wire
  into its own Serilog `LoggerConfiguration`; this package does not configure the global logger itself.
- `Themia.Exceptional.MySql` — MySQL/MariaDB dialect (MySqlConnector) + `AddThemiaExceptionalMySql(...)`.
- `Themia.Exceptional.SqlServer` — SQL Server dialect (Microsoft.Data.SqlClient) + `AddThemiaExceptionalSqlServer(...)`.

### Fixed

- `Themia.Exceptional` — temporal filter parameters (`From`/`To`) now delegate their `DbType` to the
  dialect (`IExceptionalSqlDialect.TemporalFilterDbType`), fixing text-comparison mismatches on SQLite
  and `Kind=Unspecified` timestamp errors on PostgreSQL. All entry timestamps are coerced to `Kind=Utc`
  on write so callers building `ExceptionEntry` with `Kind=Unspecified/Local` no longer throw.
- `Themia.Exceptional` — `HttpContextEnricher` captures `StatusCode` whenever the response code
  is non-200, not only after `Response.HasStarted`.
- `Themia.Exceptional` — `ExceptionalSerilogSink.Emit` writes synchronously; high-throughput hosts
  should wrap it with `Serilog.Sinks.Async`. (Documented in XML remarks, not a behavior change.)

### Known limitations (0.3.x backlog)

- `ExceptionHash` falls back to `Message` when `StackTrace` is null — distinct same-message errors
  from different call sites can be rolled into one row.
- `AddThemiaExceptionalPostgres` runs the FluentMigrator migration synchronously at DI-registration
  time, requiring the database to be reachable at startup. Consider an explicit post-build migrate step.
- `ListSql`/`CountSql` WHERE predicate is duplicated per dialect (and across the 3 dialects). Extract a
  shared predicate fragment with dialect-supplied leaf tokens (quote char, paging syntax, bool literal).
- `ExceptionStoreEngine` exposes the rollup period both through `ExceptionalOptions` (wired by
  `AddThemiaExceptionalCore`) and a redundant constructor parameter; constructing the engine directly
  bypasses the options value. Consider collapsing to a single source.
- The three provider DI extensions + their `RunMigration` are near-identical (only the dialect ctor and
  the `.AddXxx()` runner differ). Extract a shared internal `AddThemiaExceptionalProvider` helper.
- SqlServer write path: Dapper infers legacy `SqlDbType.DateTime` (~3.33 ms) for the `datetime2` timestamp
  columns on INSERT/rollup, losing sub-3 ms precision. A clean fix needs per-parameter `datetime2` typing
  without a process-global Dapper `DateTime` handler.
- `ExceptionLogMigration.Up()` is a whitelist of three `IfDatabase` branches with no default; table + indexes
  are created together per provider, so an unmatched provider produces an empty (no-op) migration and the first
  store call then fails with "Exceptions does not exist". Add a matching branch when adding a dialect (e.g. SQLite,
  Oracle); a migration-time fail-fast for unsupported providers would be a further improvement.
- Integration suites are duplicated per engine (counts drift: Postgres 11 vs MySQL/SqlServer 13). Introduce a
  shared parameterized conformance fixture over `IExceptionalSqlDialect`.
- `ListSql` uses `SELECT *` (pulls `Detail`/`RequestBody` per list row); project a summary column set for
  the dashboard list view. `PurgeSql`'s `(IsProtected, CreationDate)` predicate is unindexed.

## 0.2.0 — 2026-06-05

The complete **Phase 0** framework rename (zenity-v2 → `Themia.*`): build-time tooling, the
framework core, the cross-cutting packages, and the EF Core data + ASP.NET Core host layers.
All packages share this version (single-version monorepo).

### Added

- `Themia.Generators.Abstractions` (`netstandard2.0`) — reusable Roslyn helpers (compilation
  scanner, service-type/lifetime resolvers, deterministic source writer, diagnostics factory +
  reserved diagnostic-ID ranges) shared by the source generator and analyzers.
- `Themia.DependencyInjection` (`net8.0;net10.0`) — DI marker attributes
  (`[Scoped]`/`[Singleton]`/`[Transient]`, init-only, with `ServiceType`/`ServiceKey`/
  `AllowSelfRegistration`), lifetime marker interfaces (`IScopedService<T>` etc.), and
  `IThemiaServiceRegistrar`.
- `Themia.SourceGenerator` (`netstandard2.0`) — reflection-free, compile-time DI registration
  generator emitting `AddThemiaServices(IServiceCollection)` from attributes + markers +
  registrars, including keyed registrations via `ServiceKey`; diagnostics `THEMIA001`–`THEMIA010`.
- `Themia.Analyzers` (`netstandard2.0`) — `THEMIA101` (catch-log-rethrow) and `THEMIA102`
  (sync-over-async wrapped in `Task.FromResult`).
- `Themia.Framework.Core` (`net10.0`) — DDD core: `Entity`/`AuditableEntity`, `ValueObject`,
  `Result`/`Error` + `ResultExtensions`, domain events (`IDomainEvent`/`IDomainEventDispatcher` +
  dispatcher), tenant context (`TenantId`/`TenantContext`/accessor), and the `IThemiaModule`
  module system. (Ported from the canonical Zenity-v2 core.)
- `Themia.Caching` (`net10.0`) — memory + Redis cache providers with JSON/MessagePack
  serialization, a fluent builder, and options (`AddThemiaCaching`).
- `Themia.Logging` (`net10.0`) — Serilog-backed logging with a fluent builder, console/file
  sinks, thread/environment enrichers, and options (`AddThemiaLogging`).
- `Themia.MultiTenancy` (`net10.0`) — tenant resolution stack: `Header`/`Path`/`Default`
  strategies, `InMemory`/`Cached`/`Dapper` catalog stores, `ITenantResolver`, and a fail-closed
  `TenantResolutionMiddleware` that bridges the resolved tenant into both the rich `ITenantAccessor`
  (read-only `Current`; writes via `ITenantSetter`) and the framework's ambient `TenantContextAccessor`
  so the data layer filters on the same tenant. `MultiTenancyBuilder` + validated options
  (`ValidateOnStart`). `TenantInfo.ConnectionString` is redacted from `ToString`/JSON; the Dapper
  catalog query is parameterized, table-name-allowlisted, and engine-portable. Supports both
  shared-DB tenant-filtering and DB-per-tenant (via the per-tenant connection string).
- `Themia.Mediator` (`net10.0`) — CQRS mediator: `IRequest`/`IRequestHandler`, `ICommand`/`IQuery`,
  and pipeline behaviors (`Validation`/`Logging`/`Caching`/`Performance`/`Transaction`). Query
  caching is tenant-scoped with attribute-driven invalidation by type/prefix/scope. Handler
  registration + an `IMediator` dispatcher are generated at compile time by `Themia.SourceGenerator`
  (opt in with `[assembly: GenerateMediatorHandlers]`; handler lifetime via `[SingletonHandler]`/
  `[TransientHandler]`; diagnostics `THEMIA011`–`THEMIA013`).
- `Themia.Services` (`net10.0`) — cross-cutting service taxonomy: the `IService`/`IDomainService`/
  `IInfrastructureService`/`IIntegrationService` markers plus infrastructure-service contracts
  (email, SMS, push, storage, report export, background jobs, secrets, audit, tokens, event bus)
  as forward-seams for future modules. Business-domain contracts deliberately stay out (framework/app
  boundary).
- `Themia.Framework.Data.EFCore` (`net10.0`) — canonical EF Core data layer: the `ThemiaDbContext`
  base with a tenant-isolating global query filter that **fails closed** (a null current tenant
  returns only global rows, never another tenant's), soft-delete, and audit/concurrency stamping; a
  pluggable `IDatabaseProvider` (built-in PostgreSQL via Npgsql + snake-case naming) with DI
  extensions (`AddThemiaPostgres`/`AddThemiaDbContext`). Supports **DB-per-tenant**: when a tenant is
  resolved and carries a connection string (`ITenantAccessor.Current?.ConnectionString`), the provider
  uses it per scope; otherwise — including when no tenant accessor is registered — it falls back to the
  `Default` connection string (shared-DB + tenant filter). (Ported from Zenity-v2.)
- `Themia.Framework.AspNetCore` (`net10.0`) — ASP.NET Core host wiring: `AddThemiaAspNetCore()`
  registers the scoped `ITenantContext`, and `UseThemia()` composes the neutral
  `UseThemiaProblemDetails()` (RFC-7807, outermost) with the `Themia.MultiTenancy` tenant-resolution
  middleware.

## 0.1.0 — 2026-06-02

### Added

- Repository scaffold: `Themia.sln`, `Directory.Build.props` / `Directory.Packages.props`,
  `nuget.config`, and the MIT `LICENSE`.
- CI/CD (GitHub Actions): build & test on `net8.0` + `net10.0`, a separate Testcontainers
  integration workflow, and a NuGet release workflow using **Trusted Publishing (GitHub OIDC)** —
  version read from `Directory.Build.props`, pack the solution, publish + tag + GitHub Release.
- Dependabot (NuGet + GitHub Actions) with **native auto-merge** for non-major and Actions bumps.
- `Themia.AspNetCore` (`net8.0;net10.0`) — framework-neutral typed exception hierarchy
  (`ThemiaException` base + `Validation`/`NotFound`/`Conflict`/`Forbidden`/`Unauthorized`/
  `ExternalService` exceptions) and an RFC-7807 `ProblemDetailsMiddleware` that maps them to
  HTTP statuses and writes `application/problem+json` with `traceId`/`errorCode`/metadata
  extensions, plus the `UseThemiaProblemDetails()` registration extension. Exceptions are
  HTTP-agnostic (the type→status map lives only in the middleware); unknown exceptions return a
  generic 500 without leaking internal details.

## Older releases

_No archived years yet._ As the changelog grows, each past year's releases move to
`docs/changelog/changelog-YYYY.md`, leaving a stub here — for example:

<!--
## 2027

All Themia versions published in 2027 (x.y.z through a.b.c) are in
[changelog-2027.md](docs/changelog/changelog-2027.md).
-->


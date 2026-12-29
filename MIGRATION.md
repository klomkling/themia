# Migration Guide

Upgrade notes and breaking-change guidance between **Themia** versions. Every
**(breaking)** entry in [CHANGELOG.md](CHANGELOG.md) has a matching section here
with the *why* and concrete upgrade steps.

## How to read this guide

- Sections are ordered **newest first**, headed by the version that introduced the change.
- Each entry states: **What changed**, **Why**, and **How to upgrade** (before → after).
- Non-breaking changes are *not* listed here — see the CHANGELOG.

## 0.84.0

### Quartz.NET upgraded from `3.x` to `4.10.1` (breaking)

**What changed.**
- Upgraded `Quartz`, `Quartz.Extensions.Hosting`, and `Quartz.Serialization.SystemTextJson` to **`4.10.1`** (#636).
- `Themia.Quartz.ExecutionHistoryPlugin` lifecycle methods (`Initialize`, `Start`, `Shutdown`, `JobToBeExecuted`, `JobWasExecuted`, `JobExecutionVetoed`) now return `ValueTask` instead of `Task`.
- `IJob.Execute` now takes `(IJobExecutionContext context, CancellationToken cancellationToken = default)` and returns `ValueTask`.
- `IScheduler` / `ISchedulerFactory` / builder APIs migrated to Quartz 4 (`GetMetadata()`, `Status`, `Exists()`, `LookupScheduler()`, `QueryFireInstances()`, `Pause/Resume*Groups()`, `InterruptFireInstance()`, `AddJobOptions` / `AddCalendarOptions` / `ScheduleJobOptions`, `CronExpression.TryParse`, `QuartzSchedulerBuilder`, `Matchers.AllJobs()`, `JobKey.DefaultGroup` / `TriggerKey.DefaultGroup`).
- Added idempotent, online-safe PostgreSQL migration `Quartz4SchemaUpgradeMigration` (`[Migration(202612290001)]`) in `Themia.Scheduling`, porting the 10 mandatory Quartz 4.x schema scripts (`4.0` → `4.2` → `4.3` × 3 → `4.6` × 3 → `4.7` → `4.9`) against `quartz.qrtz_*`.

**Why.** Keeps Themia on the supported Quartz 4.x major line alongside `Microsoft.Extensions.*` `11.0.1`, `Serilog` `11.0.1`, and `PublicApiAnalyzers` `5.6.0` (clearing `GHSA-mr7c-36pq-2g89` and `GHSA-jhxf-6qff-p2jg`).

**How to upgrade.**
- **Jobs & plugins:** update custom `IJob` implementations from `Task Execute(IJobExecutionContext context)` to `ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)`. Update any direct callers of `ExecutionHistoryPlugin` lifecycle methods to await `ValueTask`.
- **Scheduler APIs & tests:** replace `StdSchedulerFactory` with `QuartzSchedulerBuilder.Create().UseProperties(...).BuildScheduler()`, `CheckExists` with `Exists`, `AddJob(..., replace: true)` with `AddJob(..., AddJobOptions.Replacing)`, `AddCalendar(..., replace: true, ...)` with `AddCalendar(..., AddCalendarOptions.Replacing)`, and `CronExpression.IsValidExpression` with `CronExpression.TryParse(..., out _)`.
- **Database rollout:** run `SchedulingSchema.Migrate` (applies `Quartz4SchemaUpgradeMigration`) before starting Quartz 4 nodes. All added columns are nullable except `preferred_node_auto BOOL NOT NULL DEFAULT false` (metadata-only in PostgreSQL 11+), so it is safe to run while Quartz 3.x nodes are still draining. `Down()` is a deliberate no-op.
- **Note on `Microsoft.Extensions.*` `11` / `Serilog` `11`:** hosts pinning `Microsoft.Extensions.Hosting.Abstractions` at `10.x` may observe a benign `MSB3277` unification warning during transition.

## 0.83.0

### SQL Server support removed — Themia is now PostgreSQL-only (breaking)

**What changed.**
- Removed all 11 dedicated `*.SqlServer` packages (`Themia.Framework.Data.Dapper.SqlServer`, `Themia.Framework.Data.EFCore.SqlServer`, `Themia.Modules.Notifications.SqlServer`, `Themia.AspNetCore.DataProtection.SqlServer`, `Themia.Audit.SqlServer`, `Themia.Challenges.SqlServer`, `Themia.Content.SqlServer`, `Themia.Conversations.SqlServer`, `Themia.Data.Migrations.SqlServer`, `Themia.Exceptional.SqlServer`, `Themia.Messaging.SqlServer`) and 6 `*SqlServer*` integration test projects (#618).
- Removed `FluentMigrator.Runner.SqlServer`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.Data.SqlClient`, `Testcontainers.MsSql`, and the transitive `System.Security.Cryptography.Pkcs` pin from `Directory.Packages.props`.
- Removed enum members `DatabaseProviderNames.SqlServer`, `SequenceEngine.SqlServer`, `AuditEngine.SqlServer`, `MigrationEngine.SqlServer`, internal `AlertSqlFlavor.SqlServer`, and internal `MigrationLock.TextKey`/`TextKeyPrefix`.
- Removed SQL Server branches, DDL (`SqlServerDdl`/`SqlServerDrop`), `InternalsVisibleTo`, and tests (`PinTokenHashBinaryCollationMigration` remains as a PostgreSQL-only no-op to preserve migration ledger sequence).

**Why.** All active ecosystem consumers run PostgreSQL on `.NET 10`. Removing SQL Server eliminates `Microsoft.Data.SqlClient` CVE pin maintenance, heavy `Testcontainers.MsSql` CI runtime, and cross-dialect parity overhead.

**How to upgrade.**
- **PostgreSQL apps:** update packages normally; you may also remove any transitive security pins that existed solely for `Microsoft.Data.SqlClient`.
- **Apps requiring SQL Server (or other dropped targets):** stay pinned on or fork from the corresponding tag:
  - Last release with **`.NET 8` (`net8.0`)** + MySQL/MariaDB (patched `MySqlConnector 3.1.0`) + SQL Server: **`v0.80.1`**
  - Last release with **MySQL / MariaDB** (`net10.0`, patched `MySqlConnector 3.1.0`): **`v0.81.0`**
  - Last release with **SQL Server** (`net10.0`): **`v0.82.0`**

## 0.82.0

### MySQL and MariaDB support removed (breaking)

**What changed.**
- Removed all 10 dedicated `*.MySql` packages (`Themia.Framework.Data.Dapper.MySql`, `Themia.Modules.Notifications.MySql`, `Themia.AspNetCore.DataProtection.MySql`, `Themia.Audit.MySql`, `Themia.Challenges.MySql`, `Themia.Content.MySql`, `Themia.Conversations.MySql`, `Themia.Data.Migrations.MySql`, `Themia.Exceptional.MySql`, `Themia.Messaging.MySql`) and 3 `*MySql*` integration test projects (#616).
- Removed `MySqlConnector`, `FluentMigrator.Runner.MySql`, `Testcontainers.MySql`, and `Testcontainers.MariaDb` from central package management and `Themia.Framework.Data.Sequences`. (`Microsoft.Extensions.*` remains aligned at `10.0.16`.)
- Removed enum members `DatabaseProviderNames.MySql`, `SequenceEngine.MySql`, `AuditEngine.MySql`, `MigrationEngine.MySql` (`Postgres = 0` and `SqlServer = 2` remain pinned), and internal `AlertSqlFlavor.MySql`.
- Removed MySQL/MariaDB branches across migrations, dialects, DI extensions, and tests.

**Why.** Themia is maintained as a public MIT monorepo focused on PostgreSQL (all active consumers run PostgreSQL). Maintaining unused MySQL/MariaDB drivers, CVE exposure (`MySqlConnector`), and Testcontainers slowed CI and increased maintenance overhead.

**How to upgrade.**
- **PostgreSQL / SQL Server apps:** update packages normally; remove any unused references to `*.MySql` packages. If you relied on `MySql` enum members, switch to `Postgres` or `SqlServer`.
- **Apps requiring MySQL / MariaDB:** stay pinned on or fork from tag **`v0.81.0`** (last release supporting MySQL/MariaDB on `net10.0`, including the `MySqlConnector 3.1.0` fix for `CVE-2026-160212`), or implement the dialect interfaces externally.

## 0.81.0

### `.NET 8` (`net8.0`) target framework removed (breaking)

**What changed.**
- All 96 multitargeted packages now target **`net10.0` only** (#614).
- Removed redundant explicit `PackageReference` items (`NU1510` on `net10.0`) from `Themia.Audit`, `Themia.AspNetCore.DataProtection`, and `Themia.Exceptional`.
- Collapsed conditional `net8.0`/`net10.0` pins in `Directory.Packages.props` (`System.Security.Cryptography.Pkcs` → `10.0.13`, `Microsoft.AspNetCore.TestHost` → `10.0.9`), dropped `8.0.x` SDK entries from CI workflows, and removed `.github/dependabot-nuget/Manifest.Net8.csproj`.

**Why.** `.NET 8` reached EOL in November 2026 and all ecosystem consumers already run `net10.0`. Dropping `net8.0` halves build/test legs and removes dual-version package pinning.

**How to upgrade.**
- **Apps on `net10.0`:** update packages normally — no code changes required.
- **Apps still on `net8.0`:** upgrade the host app to `net10.0`, or stay pinned on / fork from tag **`v0.80.1`** (last release supporting `net8.0`, including the `MySqlConnector 3.1.0` fix for `CVE-2026-160212`).

## 0.80.0

### Typst-only DI & `Themia.Pdf` decoupling (breaking)

**What changed.**
- Legacy HTML/Handlebars/Chromium rendering moved to the new opt-in package **`Themia.ETax.Chromium`**: `TaxDocumentRenderer`, `AddThemiaETaxRendering`, `ChromiumWithholdingPdfRenderer`, `AddThemiaETaxWithholdingChromiumRendering`, and all `.hbs` embedded templates.
- `Themia.ETax`, `Themia.ETax.Typst`, and `Themia.ETax.Withholding` no longer depend on `Themia.Pdf`, `PuppeteerSharp`, or `Handlebars.Net`.
- `AddThemiaETaxDocuments(configure, configureValidation?)` drops the `configurePdf` parameter and registers a lazy `ILegacyTaxDocumentPdfRenderer` lookup (failing closed when no renderer is registered).
- `AddThemiaETaxTypst()` works standalone and in any call order relative to `AddThemiaETaxDocuments`, `AddThemiaETaxRendering`, and `ConfigureThemiaETaxTemplates`. On Typst-only hosts, legacy versions `"1"`–`"7"` return `Supports(_) == false`.
- `WithholdingCertificateRenderer` replaces its `IVersionedPdfRenderer` constructors with `(ITypstPdfRenderer)` and `(ITypstPdfRenderer?, ILegacyWithholdingPdfRenderer?)`. `AddThemiaETaxWithholdingRendering()` drops `configurePdf` and registers via explicit factory lambda.
- Added `"taxabb/v1"` (`TypstTaxDocumentTemplateCatalog.AbbreviatedVersion`, 9 chars <= `varchar(10)`) and `TaxDocumentTypstData.ForTaxAbbreviatedV1`. `TaxDocumentService` validates all 4 issuable `(kind, form)` pairs at construction (while keeping `HasLogoSlot` on the 3 `Full` pairs only).

**Why.** Allow Typst-only apps to drop `Themia.Pdf`, `PuppeteerSharp`, and Chromium binaries entirely from their dependency graph and container images, and support abbreviated tax invoices (§86/6) natively in Typst.

**How to upgrade.**
- **Pre-flight check (historical rows):** before dropping `Themia.ETax.Chromium` / `Themia.Pdf`, check whether your database holds any historical rows stamped with legacy template versions (tax `"1"`–`"7"` or WHT `"1"`/`"2"`), including pending outbox rows awaiting send or reprints:
  ```sql
  SELECT DISTINCT template_version FROM tax_documents;
  SELECT DISTINCT template_version FROM withholding_certificates;
  ```
  On a Typst-only host (without `Themia.ETax.Chromium`), historical tax `"1"`–`"7"` and WHT `"1"`/`"2"` rows **cannot be rendered** (reprints and pending outbox sends fail closed with `InvalidOperationException`). If any legacy rows exist and must remain printable in-app, keep referencing `Themia.ETax.Chromium` and registering `AddThemiaETaxRendering` / `AddThemiaETaxWithholdingChromiumRendering`.
- **Typst-only apps:** keep `Themia.ETax`, `Themia.ETax.Typst`, `Themia.ETax.Withholding`; delete `<PackageReference Include="Themia.Pdf" />`, remove `AddThemiaETaxRendering()`, call `AddThemiaETaxDocuments(configure, configureValidation)` + `AddThemiaETaxTypst()` + `AddThemiaETaxWithholdingRendering()`, and configure `"tax/v2"` and `"wht/v1"`.
  - **Note on WHT default:** `WithholdingTemplates.CurrentVersion` remains `"2"`, so a Typst-only host using defaults fails closed when resolving `WithholdingCertificateService`. Call `ConfigureThemiaETaxWithholdingTemplates(o => o.TemplateVersion = WithholdingTemplates.TypstVersion)` explicitly.
- **Apps or offline tools that still render legacy HTML templates (`"1"`–`"7"` / WHT `"1"`–`"2"`):** add `<PackageReference Include="Themia.ETax.Chromium" />`, call `AddThemiaETaxRendering(configurePdf)` and/or `AddThemiaETaxWithholdingChromiumRendering(configurePdf)`, and construct `ChromiumWithholdingPdfRenderer` when calling `WithholdingCertificateRenderer` directly.

## 0.79.0

### Tenant storage logs the object id, not the blob key (breaking behaviour)

**What changed.** The four warnings and errors of `TenantStorage` log a `MaskedException`, the storage object id as
`ObjectId`, and `(masked)` as `Key`.

**How to upgrade.**
- To find the blob behind a log entry, read the storage object row with that id; its tenant, key and visibility give
  the physical key. A deleted object's row is soft-deleted, so query it with the soft-delete filter off.
- A log search or alert rule that matches on the blob key no longer finds it. Match on `ObjectId`.
- `services.Configure<ExceptionLogDetailOptions>(o => o.IncludeExceptionDetail = true);` restores the original
  exception and key.
- Recompile anything that calls the `TenantStorage` constructor directly; DI registrations need no change.

## 0.78.0

### Failed requests are logged without the exception message (breaking behaviour)

**What changed.** `LoggingBehavior` and `ProblemDetailsMiddleware` hand the logger a `MaskedException` in place of the
original: the same stack trace and type name, with no message and no `Data`. Inner exceptions are masked the same way.

**Why.** Driver and domain exception messages carry e-mail addresses, phone numbers and other personal data into every log sink.

**How to upgrade.**
- Nothing to do to keep the exception store and its alerts: `Themia.Exceptional` still groups by the original type and
  stack trace. The stored message now reads `<type> (message masked)`.
- A log filter, sink or alert rule that tests the exception object (`ex is TimeoutException`) or searches its message now
  sees `MaskedException`. Use `MaskedException.OriginalTypeName`.
- To log the original exception again:
  `services.Configure<ExceptionLogDetailOptions>(o => o.IncludeExceptionDetail = true);`
  One switch covers both places. Do not enable it where logs must be free of personal data.
- Your own exception handlers and log calls are not affected: they still receive the original exception.
- The same masking covers the caching behaviour, the cache key index and the tenant guard. `CacheKey` is now an opaque
  tag, `hmac:<16 hex>`: equal values mean the same key only within one process run, and it cannot be recomputed from a
  known key. `IncludeExceptionDetail` restores the raw key.
  Recompile anything that calls those three constructors directly; DI registrations need no change.

## 0.77.0

### Conversations: listing a person's messages (breaking for implementers)

**What changed.**
- `IConversationDataSubject` gained `ListPersonMessagesAsync(actor, tenantId, person, page, ct)`.
- `ConversationAction` gained `ReadPersonMessages = 14`, checked by that method. It returns message bodies unmasked, in every room of the tenant, and Themia writes no audit event for it.

**Why.** A data-subject access export needs the person's own text, and `ListPersonData` only covers attachments.

**How to upgrade.**
- Your own implementation or fake of `IConversationDataSubject` (test doubles included) must add the method.
- A policy written as an allow-list is safe: it denies the new value. A policy written as "allow everything except ..." now grants it; add `ReadPersonMessages` to its deny set, and grant it only to the actor that runs data-subject exports.
- Callers loop until `NextCursor` is null: the limit is clamped to `ConversationOptions.MaxListLimit`, and each page is a point in time.

## 0.76.0

### SecondFactor.PostgreSql: host start checks the admin-reset functions (behaviour change)

**What changed.**
- A host that registers `AddThemiaSecondFactorPostgres` or `AddThemiaSecondFactorPostgresStores` now also checks, at start, that `second_factor_reset_user(text,text,text,text,text,timestamptz)` and `second_factor_break_glass_reset(text,text,text)` exist in the schema that holds `second_factor_audit` and run with `search_path = pg_catalog, <schema>, pg_temp`. When one does not, start throws `SchemaVisibilityException`; the message prints the repair statement.
- A connection or query fault while checking only logs a warning, as the table probe does.

**Why.** A function whose `search_path` is unpinned can be shadowed by a schema earlier on a caller's `search_path`, and a missing one fails the first admin reset. Nothing detected either state before.

**How to upgrade.**
- Before upgrading, run this on each database and expect two rows:
  ```sql
  SELECT p.oid::regprocedure AS fn, p.proconfig
  FROM pg_proc p
  WHERE p.proname IN ('second_factor_reset_user', 'second_factor_break_glass_reset');
  ```
  Each `proconfig` must contain `search_path=pg_catalog, <schema>, pg_temp`, where `<schema>` is the schema of `second_factor_audit`.
- To repair a function whose migration is already recorded, run as the function owner (`SecondFactorPostgresSchema.Migrate` skips recorded migrations and does nothing here):
  `ALTER FUNCTION <schema>.<signature> SET search_path = pg_catalog, <schema>, pg_temp`.
- A copy of either function that the connection's `search_path` resolves before the one in the schema of `second_factor_audit` (a decoy or a stale copy) is refused too: remove it or put that schema first on the connection's `search_path`.
- A function that was dropped or moved must be restored in the schema of `second_factor_audit`. A function re-created by hand is executable by `PUBLIC`: also run `REVOKE ALL ON FUNCTION <schema>.<signature> FROM PUBLIC`, then grant `EXECUTE` as `docs/second-factor-admin-reset-runbook.md` describes: `second_factor_reset_user` to the application role and the operator role, `second_factor_break_glass_reset` to the operator role only.
- A container that is not run by a host (for example a nested `BuildServiceProvider()`) does not run the probes.

## 0.75.0

### Notifications: SMTP non-acceptance is a `Failed` result, not an exception (breaking)

**What changed.**
- The built-in SMTP email sender returns `NotificationOutcome.Failed`, where it used to throw, when the message was provably not accepted: the connection or TLS handshake failed, the server answered with a 4xx/5xx refusal, or every recipient was refused.
- A refusal of only some recipients, a dropped connection and any other unknown shape still throw.

**Why.** A caller that must not send twice could not tell "not sent" from "maybe sent": both were exceptions.

**How to upgrade.**
- Check the result of every send. Before: `await sender.SendAsync(message, ct);` with retry or error handling in a `catch`. After: also handle `!result.Succeeded` (`result.Outcome` tells `Failed` from `NotConfigured`).
- `Failed` is safe to send again and may be temporary (connection refused, 421, 450). Permanent refusals (for example 530 or 535 authentication) look the same, so cap retries.
- Keep the `catch`: an exception that is not argument or format validation means acceptance is unknown.
- A custom `IEmailSender` follows the same contract: return `Failed` only when the message was not accepted, and throw when it cannot tell.
- The notification outbox already treats `Failed` as a transient retry; nothing to change there.

## 0.73.3

### Storage: Local download links serve non-images as `attachment` (breaking)

**What changed.**
- `MapThemiaLocalStorage` serves a link without a signed disposition as `attachment` unless the stored type is JPEG, PNG, WebP or GIF. PDF, SVG, HTML, text and unknown types download instead of opening in the browser.
- The Local provider signs `PresignedUrlRequest.ContentDisposition` into the link and sends it. A value outside printable ASCII now throws `ArgumentException`; before, the value was ignored.
- `IStorageUrlService` and `ITenantStorage` gained `GetDownloadUrlAsync` overloads that take a `contentDisposition`. They are default interface methods that throw `NotSupportedException`.

**Why.** A stored document opened on the API's origin. Which uploads are safe to render is not something the endpoint can know, so it now renders only raster images unless the host signs otherwise.

**How to upgrade.**
- Upgrade `Themia.Storage` and `Themia.Storage.AspNetCore` together. An older endpoint answers `403` to a link that carries `cd`; during a rolling deploy such links can fail on old instances.
- A file **the host generated itself** that must keep opening inline: call the new overload with `"inline"`. Never use `inline` for user uploads. Check that your target browsers (in-app browsers included) render it; the endpoint also sends `Content-Security-Policy: sandbox`.
- For a non-ASCII file name, send it encoded (`filename*`), not as raw characters.
- If you implement or decorate `IStorageUrlService` or `ITenantStorage` (a test fake, a logging wrapper), override the new overload. Without it the code compiles and the call throws `NotSupportedException` at run time.

## 0.71.0

### Conversations: room-scoped purge, `PurgeConversationAsync` (breaking for implementers)

**What changed.**
- `IConversationDataSubject` gained two members, `PurgeConversationAsync(actor, tenantId, conversationId, ct)` and `PurgeConversationBySubjectAsync(actor, tenantId, subject, ct)`. Both return `ConversationPurgeResult`.
- `ConversationAction` has a new value `PurgeConversation = 13`.
- `PostAsync` and attachment staging now answer `PostOutcome.Closed` for a room that is `Purging` (they already refused a closed room); nothing is written into a room being deleted.

**Why.** An app has to delete one finished conversation, not every conversation of a person. The purge reuses the retention sweep's code path, so files, rows, the tombstone and the `Purged` event behave the same.

**How to upgrade.**
- If you only resolve `IConversationDataSubject` from DI, nothing breaks. If you implement it (a test fake), add the two members.
- The access policy is asked `ConversationAction.PurgeConversation` with the conversation (or subject) as target. No existing policy grants a value it has never seen, so every call answers `Refused` until your host policy allows it; grant it to the actor that performs deletions only.
- A caller that posts to a room can now get `Closed` while that room is being purged; treat it like any closed room.
- The outcomes are `Purged`, `NotFound` (already gone; counts come from the tombstone), `Deferred` (legal hold, no `ILegalHoldPort` and `NoLegalHoldPort` unset, or an upload in flight) and `Failed` (a file could not be deleted; the room stays claimed and a retry resumes). Alert on `Failed`.

## 0.70.0

### Exceptional dashboard: `EnableActions` defaults to `false`

**What changed.** `ExceptionalDashboardOptions.EnableActions` was `true` by default and is now `false`. With it off, the protect, delete and hard-delete routes are not mapped and the buttons are not rendered; list and detail are unchanged.

**Why.** The write routes shared the read policy (`Authorize`), so an app that forgot to set the option exposed deletion to every reader. A destructive capability should be opt-in.

**How to upgrade.** If your operators use protect or delete, set `EnableActions = true` in the `MapThemiaExceptional` options. Apps that already set it explicitly need no change. A read-only dashboard needs nothing.

### Quartz dashboard: strict-CSP markup, and `{{value}}` is encoded again

**What changed.** The dashboard no longer needs `'unsafe-inline'` for scripts or styles. Page data is a JSON block read by `Content/Scripts/pages/*.js`; inline styles became `Site.css` classes. View output is now HTML-encoded (see CHANGELOG, Security).

**How to upgrade.** Nothing to do. If you serve a custom `ViewsRootDirectory`, copy the new views, scripts and `Site.css` from the package: old views with inline scripts still work only without a strict CSP. `HeadHtml` and `BodyStartHtml` are adopter HTML injected raw; keep them free of inline script/style when you enforce the CSP.

## 0.69.0

### Conversations: `IConversationDataSubject.ListPersonAttachmentsAsync` and `ConversationAction.ListPersonData`

**What changed.** `IConversationDataSubject` has a second member, `ListPersonAttachmentsAsync(actor, tenantId, person, ct)`, and `ConversationAction` has a new value `ListPersonData = 12`.

**Why.** A data-subject access request needs the person's files listed by the rule erasure uses, not by a second query that can drift.

**How to upgrade.**
- If you only resolve `IConversationDataSubject` from DI, nothing breaks. If you implement it (a test fake), add the new member.
- The access policy is asked `ConversationAction.ListPersonData` with a tenant-wide target (no conversation). No existing policy grants a value it has never seen, so nobody gains the right on upgrade. Grant it to the DSR or staff actor only, for example `action is ConversationAction.Erase or ConversationAction.ListPersonData`.
- A listed `StorageKey` may no longer resolve (erasure deletes files before its row transaction); report "file no longer available" for that file rather than failing the export.

## 0.68.0

### `IExternalLoginLinkService.LinkReplacingHolderAsync` (breaking for implementers)

**What changed:** `IExternalLoginLinkService` gained `Task<ExternalLoginLinkResult> LinkReplacingHolderAsync(Guid userId, ExternalIdentity identity, Guid expectedHolderId, CancellationToken cancellationToken = default)`.

**Why:** an app that lets a real user take over an identity held by a stub had to call `FindUserByLoginAsync`, `UnlinkAsync` and `LinkAsync` as three transactions; a failure between them left the identity with nobody. The new member does it atomically and refuses unless the holder is still the expected one.

**Who is affected:** anything that implements `IExternalLoginLinkService`; `ExternalLoginLinkService` is the only implementer in Themia. Callers are unaffected.

**How to upgrade:** add the member. A decorator forwards it to the inner service; a test fake can return `LinkedToAnotherUser`. If you adopt it: a hook that refuses unlinking a user's last channel will refuse every stub release unless it exempts the stub, and revoke the holder's sessions after `Linked` with `IRefreshTokenService.RevokeAllForUserAsync`.

## 0.67.2

### Challenges: `MaxLiveChallenges` above 1 is now a real cap

A purpose with `MaxLiveChallenges = N` (N > 1) used to keep every issued code live until its TTL. Issuing the (N+1)th code now voids the oldest live one, so only the newest N verify. Nothing to change if you issue at most N codes per TTL (the intended resend-tolerance use). If a flow issues more and relied on older codes still verifying, raise N to cover the real worst case. The cap is exact for sequential issues; two issues racing for one scope at the same instant can leave N + 1 live until the next issue.

## 0.67.1

### Do not use 0.66.0 or 0.67.0: analyzers and source generator do not load (CS9057)

Those two releases reference Roslyn 5.12; no released .NET SDK ships a compiler that new (10.0.403 and 10.0.404 run 5.9), so every build reports `CS9057`, no THEMIA rule runs and the source generator does not run (a consumer of `ApplicationGeneratedServiceRegistration` fails with `CS1061`). `CS9057` is a warning by default and an error under `TreatWarningsAsErrors`; either way the rules and the generator are off. Move to 0.67.1, which references Roslyn 5.0.0 and loads on every .NET 10 SDK. There is nothing to change in your code or your SDK. Do not suppress `CS9057`/`CS8032`. After the bump confirm one build still reports a THEMIA rule.

## 0.67.0

### Challenges: verify an anonymous code by handle (optional, recommended for e-mail OTP)

**What changed.** New `IChallengeHandles.VerifyByHandleAsync` and `PurposeOptions.RequireHandle`. Nothing existing changes; `IChallengeService` has no new member.

**Why.** `VerifyAsync(scope, code)` finds the challenge by (key, purpose) and charges `VerifyWindow` per key before reading anything, and each wrong code costs every live challenge of the scope an attempt. When the key is an address a stranger knows, the stranger can make the owner's correct code come back `RateLimited` or `AttemptsExhausted`, and a per-IP limiter in the app cannot stop it.

**How to adopt.**
1. Configure the purpose with `MaxLiveChallenges = 2` (or more) so a stranger's issue does not void the owner's live challenge, and `RequireHandle = true`.
2. After `IssueAsync`, return `ChallengeId` to the sender of the issue request only (the response body, or an HttpOnly SameSite=Strict cookie scoped to the verify path). Never put it in the message that carries the code.
3. The verify endpoint takes (handle, code), parses the handle with `Guid.TryParse` (a failure answers like `NotFound` without calling the library) and calls `VerifyByHandleAsync`. Map the outcomes as before.
4. Keep a per-IP limiter on issue and on verify as defence in depth: an unknown handle costs one primary-key lookup and is not counted.
5. Never pass a client-supplied handle to `RefundAsync`; it takes the same id and a refund is a server-side decision.

**Brute-force bound.** It is now issuance x `MaxAttempts` per key and window (`PerScopeWindow`/`PerKeyWindow`), because the per-key `VerifyWindow` no longer caps handle verifies: 3 issues per 15 minutes x 5 attempts is 15 guesses, against 10 on the scope-keyed path. Keep `PerScopeWindow.Limit x MaxAttempts` at or below the old `VerifyWindow.Limit` if it must not grow.

**Not covered.** A stranger can still spend the issue quota (`PerScopeWindow`, `PerKeyWindow`) of an address, so the owner cannot request a new code; the owner's already-live code keeps working.

## 0.66.0

### THEMIA105: exception text in a logging call (build warning)

**What changed.** `Themia.Analyzers` has a new rule, THEMIA105, a Warning like THEMIA101-104. It reaches an app through any Themia data package (`Themia.Framework.Data.Dapper`, `.EFCore`, `.Abstractions`) with no csproj change.

**Why.** A library exception message can carry personal data (a failing serializer or store call echoing the value it rejected), and a log line is retained and shipped.

**How to upgrade.** On the first build after the bump, an app that builds with warnings as errors fails on each hit until it is fixed or suppressed. Fix first: log a fixed message, the ids and `ex.GetType().Name`; pass `ex` as the exception argument only where the stack trace is needed. Passing `ex` does NOT keep personal data out of the log: a console or file sink renders `ex.ToString()`, message included. To justify a hit: `#pragma warning disable THEMIA105` or `[SuppressMessage("Themia.Privacy", "THEMIA105", Justification = "...")]`. To soften it, set `dotnet_diagnostic.THEMIA105.severity = suggestion` in `.editorconfig`. A project with no Themia data package reference gets the rule by adding `<PackageReference Include="Themia.Analyzers" PrivateAssets="all" />`.

**Behaviour note.** `LoggingBehavior` (Mediator) and `TenantResolutionMiddleware` (MultiTenancy) changed a log property name, see the CHANGELOG.

### Conversations: audit entries for oversight file opens (additive)

`OversightRead` has a new init-only `Guid? AttachmentId`, set when staff open a file through `IConversationOversightAttachments` (then `Count` is 1). Existing `IConversationReadAudit` ports compile unchanged, but a port that does not store `AttachmentId` records an open as a one-message read, and a dedupe that ignores it (for example one row per reader and conversation per 15 minutes) hides downloads. Persist it and key the dedupe on it. A policy that grants `OversightRead` now also allows staff to download the room's files; narrow the policy if that is not wanted.

## 0.65.0

### Themia.ETax: invoice discount (additive, needs an upgrade order)
- `TaxDocumentSnapshot.Discount` is optional; nothing changes for a document without one. Issuing a discounted document needs template version `"4"` to `"7"` (`TaxDocumentTemplateOptions.TemplateVersion`); under `"1"` to `"3"` (the default is `"1"`) the issue is refused with `NotAllowed` on `discount`.
- **Upgrade every Themia consumer before the first discounted document is issued.** The snapshot reader rejects unknown properties, so a build older than this release throws on a stored snapshot that carries `discount`. Rolling back after issuing one leaves those rows unreadable until the upgrade is back.
- Totals: `ExVatSatang` = sum of the lines - `Discount.AmountExVatSatang` (the "remaining" amount); `VatSatang` and `InclVatSatang` follow from it as before. Keep the total equal to the cash paid with: `net = VatMath.Split(cashPaid, rate)`, `discount = VatMath.Split(orderTotal, rate).ExVatSatang - net.ExVatSatang`. Splitting the credit on its own can print a satang off (101 satang order, 50 credit, 51 paid: the naive split prints 0.50) and the validator accepts it.
- A `FullCancellation` credit note against a discounted invoice carries the net lines (their sum = the original `Totals.ExVatSatang`); a credit note cannot carry a discount.

## 0.64.0

### `Themia.Modules.Identity.*`: sign-in session minted from a fresh user read (not breaking)

**What changed:** after the success hook runs, the password, OTP, second-factor-completion and external flows re-read the user and mint the session from that copy, re-applying the active, lockout and tenant checks. A hook that grants a role (which rotates the security stamp) no longer yields a token with a stale `themia:security_stamp`, and a hook that deactivates or locks the account now denies the login. Platform (tenant-less) users are re-read through the new `IPlatformUserReader` (implemented by `UserService`). `ExternalAuthenticationFlow` gained an optional trailing constructor parameter `IUserService? users`.

**Who is affected:** apps that register a custom or decorated `IUserService`: the flows test the registered instance with `is IPlatformUserReader`, so a wrapper hides the reader and platform users keep the pre-hook copy. Apps that construct `ExternalAuthenticationFlow` by hand and pass no `IUserService` keep the old behaviour. Apps whose success hook deactivates or locks an account now see that login denied.

**How to upgrade:** nothing for the stock `UserService`. A wrapper around `IUserService` should also implement `IPlatformUserReader` and forward `FindPlatformUserByIdAsync` to the inner service.

## 0.63.2

### `Themia.Conversations.AspNetCore` (new package, not breaking)

**What changed:** a new package; no schema change and no change to existing packages except `GuestSessionKey.Reveal()`.

**Who is affected:** apps that adopt it. Three things to get right: the web app and the API must be same-site (the guest cookie is `SameSite=Strict`); set `ConversationHttpOptions.ClientKey` from the header your edge guarantees, or every caller behind a proxy shares one rate-limit bucket; the rate limits are per node, so add an edge limit for a hard cap. No env var is added.

### `Themia.Conversations`: attachments on post (not breaking)

**What changed:** migration `202611150001` adds `conversation_attachments.file_name` (NOT NULL, default empty) and the table `conversation_attachment_uploads`, which has no foreign keys by design (a purge must still find a leaked key). `Themia.Conversations` references `Themia.Imaging`. New `IConversationAttachments` and `AddThemiaConversationAttachments()`; `IConversationService` is unchanged.

**Who is affected:** nobody who does not attach files. An app that rolls the application back must run `DROP TABLE conversation_attachment_uploads` only after its staged objects are deleted (run the retention sweep first); the table is the only record of an object whose post did not finish.

**Large tables:** the `file_name` column is a NOT NULL add with a default. PostgreSQL 11+ and MySQL 8.0 (instant `ADD COLUMN`) do it without rewriting `conversation_attachments`. On SQL Server it is a metadata-only change on Enterprise edition only; on Standard it rewrites the table and holds a schema lock, so run it in a quiet window on a large `conversation_attachments`.

**Interrupted run:** every step of the migration checks its own state (column, table, key collations, both indexes), so after a run that died partway, which MySQL cannot roll back, running it again finishes the remaining steps.

**How to upgrade:** nothing for a forward upgrade. To use attachments register `IStorageProvider`, `AddThemiaImaging()` and `AddThemiaConversationAttachments()`. Use a storage backend that signs `Content-Disposition` (S3); the local provider cannot, so its downloads are not forced to attachment. A fake that implements `IConversationDialect` or uses the `ConversationService` constructor needs no change (the new parameters are optional).

## 0.63.1

### `Themia.Exceptional.AspNetCore`: browser access hardening (not breaking)

Apps on 0.63.0 should move straight to 0.63.1; apps adopting `BrowserAccess` start at 0.63.1.

- **One-time cookie invalidation.** The dashboard cookie is now bound to `ExceptionalOptions.ApplicationName` and the
  dashboard mount, so cookies issued by 0.63.0 stop working; users simply open the alert link again (15 min lifetime).
  Give each app a unique `ApplicationName` (and `SetApplicationName` for Data Protection) when apps share a key ring.
- **Frame headers.** Dashboard HTML now sends `X-Frame-Options: DENY` and, unless the host already set a
  `Content-Security-Policy`, `frame-ancestors 'none'`. An app that embeds the dashboard in a frame must allow it itself.
- `{prefix}/ticket` now requires the `Authorize` predicate to pass before `MintUser`; with `SameSite` Strict,
  `{prefix}/session` refuses cross-site navigations; startup fails when no `IChallengeService` is registered.

## 0.63.0

### `Themia.Exceptional.AspNetCore`: opt-in browser access (not breaking)

Nothing changes unless `ExceptionalDashboardOptions.BrowserAccess` is set. To make Telegram alert links open in a
browser, set it and register the purpose with `AddThemiaChallenges(o => o.AddExceptionalDashboardPurpose())`
(startup fails if Challenges or the purpose is missing). `Themia.Exceptional.AspNetCore` now references
`Themia.Challenges`. `SameSite` defaults to Strict; an app whose web page and API are on different registrable
domains must set `SameSite = SameSiteMode.Lax` (startup does not guess). Full guide: `docs/exceptional-browser-access.md`.

## 0.62.1

### `Themia.Conversations` gains the table `conversation_notify_cursors` (not breaking)

**What changed:** migration `202611140001` creates `conversation_notify_cursors`, the per-recipient state of the notification drain. Its foreign key to `conversation_participants` has no cascade. The purge deletes cursor rows before the participants, in code.

**Who is affected:** an app that rolls back to a version without this migration, or runs old and new nodes together while a purge can run. An old node's purge does not know the table and its participant delete fails on the foreign key.

**How to upgrade:** nothing for a forward upgrade. For a rollback of the application, run `DROP TABLE conversation_notify_cursors` first (the table holds only notification progress, so dropping it loses no messages; recipients may be notified once more when it is recreated). During a rolling upgrade keep `IConversationNotifications.DrainAsync` and the retention purge off until every node runs the new version.

## 0.62.0

### `RefundCreation` gains `Amount`: `Deconstruct` has three outputs and equality includes it (breaking)

**What changed:** `Themia.Payments.RefundCreation` is now `RefundCreation(string? RefundId, PaymentStatus Status, Money? Amount = null)` (coord #0211). The positional record's compiler-generated `Deconstruct` has three outputs instead of two, its constructor has a third parameter, and `Equals`/`GetHashCode` include `Amount`. The two-argument constructor is kept, so `new RefundCreation(id, status)` still compiles.

**Why:** a caller that must not mark a refund Succeeded on an answer it cannot reconcile needs the amount the provider echoed. `null` means none was echoed (or it could not be read), never zero.

**Who is affected:** code that deconstructs a `RefundCreation` into two variables (source break), and any assembly compiled against 0.61.x that calls the old two-output `Deconstruct` (binary break: recompile). Code that compares two creations that differ only in `Amount` now sees them unequal.

**How to upgrade:**

```csharp
// before
var (id, status) = creation;

// after
var (id, status, _) = creation;    // or read creation.RefundId / creation.Status
```

Recompile every project that references `Themia.Payments` 0.61.x. A gateway that builds `new RefundCreation(id, status)` needs no change; fill `Amount` when the provider echoes one.

## 0.61.1

### A custom `IRefreshTokenService` may override `IsSessionLiveForRotationAsync` (not breaking)

**What changed:** `IRefreshTokenService` gains `IsSessionLiveForRotationAsync(userId, familyId)`, with a default implementation that calls `IsSessionLiveAsync`. The refresh flow asks it, instead of `IsSessionLiveAsync`, right after it rotated a token. The default `RefreshTokenService` overrides it to resolve the owner in any tenant, because a refresh carries no JWT, and where the ambient tenant stays empty (`PerTenantModel`, a fixed/custom `ITenantContext`), `IsSessionLiveAsync` cannot see a tenant user (0.61.0 refused such a refresh).

**Who is affected:** only an app that replaced `IRefreshTokenService`. With no change it keeps today's behaviour, which still refuses a tenant user's refresh from a scope with no tenant.

**How to upgrade:** override `IsSessionLiveForRotationAsync` with the same rules as `IsSessionLiveAsync` (family exists, not revoked, not expired, stamp still matches) but resolve the owner in any tenant. Call it only from the refresh flow after a token-hash match, never with a user id the caller supplied.

## 0.61.0

### A custom `IRefreshTokenService` must implement `IsSessionLiveAsync` for refresh

**What changed:** when an `ISessionProofStore` is registered, a refresh of a session that has no stored second-factor proof is now refused unless `IRefreshTokenService.IsSessionLiveAsync(userId, familyId)` is true. The refresh path did not ask it before (`RenewSessionAsync`, the restricted-session gate and the proof store already did).

**Why:** a session that ended (revoked family, changed security stamp) could otherwise still mint a new access token through a refresh when no proof row existed to check.

**Who is affected:** an app that replaced `IRefreshTokenService` with its own implementation. *Correction (0.61.1):* the default implementation was also affected where the ambient tenant stays empty during a refresh (which carries no JWT): `PerTenantModel` or a fixed/custom `ITenantContext`; the default `RuntimeTenantAccess` runs the refresh inside the owner's tenant and was not affected. There the liveness check resolved the owner in the ambient tenant only, so a tenant user read as not live and the refresh returned `Invalid`. 0.61.1 fixes the default; see [0.61.1](#0611).

**How to upgrade:** implement `IsSessionLiveAsync` to answer true only for a family that exists, is not revoked and has not expired (and, if you bind sessions to the security stamp, whose stamp still matches). The default interface implementation returns false (fail closed), so an implementation that does not override it now refuses every such refresh.

## 0.60.0

### `IClaimService.ReplaceRoleClaimsAsync` (breaking for implementers)

**What changed:** `IClaimService` gained `Task ReplaceRoleClaimsAsync(Guid roleId, IReadOnlyCollection<string> claimTypes, IReadOnlyCollection<(string Type, string Value)> desired, CancellationToken cancellationToken = default)`.

**Why:** an app that keeps several claim types per role could not replace them atomically: `AddRoleClaimAsync` and `RemoveRoleClaimAsync` each run their own transaction, and a nested one is refused by the Dapper unit of work.

**Who is affected:** anything that implements `IClaimService`. `ClaimService` is the only implementation in Themia; a test fake or a decorator fails to compile with CS0535.

**How to upgrade:** add the member. A decorator forwards it to the inner service; a test fake can replace the role's claims of those types in its own list.

## 0.58.0

### Second-factor and session APIs (breaking)

**What changed:** (1) `ISecondFactorTicketService` gained `Task<SecondFactorTicketData?> PeekAsync(string ticket, CancellationToken cancellationToken = default)`, which reads a ticket without burning it. (2) `MfaProof` is now `MfaProof(MfaStrength Strength, DateTimeOffset AuthenticatedAt, bool RecoveryCodeOnly)`. (3) `IssueOutcome` gained `SecondFactorDenied`, returned by `IAuthTokenIssuer.StartSessionAsync` when the second-factor policy denies the user. (4) `amr` and `auth_time` are reserved claim types. (5) `SessionRequest` gained an optional `Proof` parameter, which `IAuthTokenIssuer` refuses; `AddThemiaSecondFactor` now fails options validation when another `ITotpReplayStore` or `IWebAuthnChallengeStore` is registered.

**Why:** the second-factor proof now lives on the session instead of in token claims, and a recovery-code session must be told apart from a full one.

**Who is affected:** (1) anything that implements `ISecondFactorTicketService`; `SecondFactorTicketService` is the only implementation in Themia. (2) code that builds an `MfaProof` by hand or reads one from a store. (3) an exhaustive `switch` on `IssueOutcome`. (4) an app that passes `amr` or `auth_time` in `SessionRequest.AppClaims`. (5) a prebuilt consumer of `SessionRequest` (binary only; source is unchanged), and an app that replaced the TOTP replay or WebAuthn challenge store.

**How to upgrade:**
- Add `PeekAsync`; a wrapper forwards it to the inner service, a test fake returns the ticket without removing it.
- Pass `RecoveryCodeOnly` (`false` for a proof from a normal verification), or build the proof with `SecondFactorResult.ToProof()`.
- Add a `SecondFactorDenied` arm to every `switch` on `IssueOutcome`; map it like `Inactive` (refuse the sign-in), since the user may not sign in under the current second-factor policy.
- Drop `amr` and `auth_time` from `AppClaims`; Themia sets them from the session's proof.
- Rebuild against 0.58.0. Register your own replay or challenge store only through the second-factor layer, not beside it.

The new package `Themia.Modules.Identity.SecondFactor` and its `session_second_factor` migration are additive; keep the bridge off until PR C ships (see the CHANGELOG).

## 0.56.0

### Themia.Modules.Identity: `users.concurrency_version`, `UserMutationOutcome.Conflict`

Run the new migration `202611060001` (`ALTER TABLE identity.users ADD concurrency_version bigint NOT NULL DEFAULT 0`). It is metadata-only on PostgreSQL 11+; on SQL Server it is online on Enterprise and a size-of-data update under a schema lock on Standard, so run it in a quiet window on a large `identity.users`. Existing rows start at 0; nothing to backfill.

Add a `Conflict` arm to every `switch` on `UserMutationOutcome` (the build breaks where the switch is exhaustive, by design): it means the user changed after it was loaded, nothing was written, and the caller should reload and decide again. Typically map it to HTTP 409.

Code that loads a `User` and later calls `Update` now throws `ConcurrencyException` if the row was written in between, and also if a set-based `UpdateWhereAsync` touched it earlier in the same scope. Reload the user after a bulk write. Anything that writes `identity.users` with raw SQL should add `concurrency_version = concurrency_version + 1`, or stale saves will not be detected.

## 0.55.0

### Erasure announces `UserMutation.Password | UserMutation.Anonymised`

**What changed:** `IIdentityAnonymiser.AnonymiseAsync` now passes both flags to `IUserLifecycleHooks.OnUserMutatedAsync` and `IIdentityEventObserver.OnUserMutatedAsync`; it used to pass `Anonymised` alone. `OnUserMutatedAsync` observers also run before the lifecycle hook for every mutation.

**Why:** erasure nulls the password hash, and observers that void reset/invite links key on the password mutation. They never fired on erasure.

**How to upgrade:** replace an exact match (`mutation == UserMutation.Anonymised`, or a `switch` on the value) with `mutation.HasFlag(UserMutation.Anonymised)`, and test the other flags separately. A handler that mails the user on `Password` should skip a mutation that also has `Anonymised`: the address is already cleared.

## 0.54.0

### Themia.ETax: `TaxDocumentSnapshot.Form`, `ITaxDocumentNumberSource.NextNumberForFormAsync`

Nothing to change for an existing app: `Form` defaults to `Full` and is not written, so stored hashes are unchanged, and the new interface method has a default body that calls `NextNumberAsync`. To give abbreviated invoices their own running number, override `NextNumberForFormAsync` in your source. An older Themia reads an abbreviated snapshot without its `form` and renders it as a full one, so upgrade every reader before the first abbreviated document is issued. The buyer of an abbreviated snapshot is stored but not printed; it exists so a later credit note can copy it. A custom `ITaxDocumentStore` or renderer needs nothing.

## 0.53.0

### `IChallengeService` has a new member (breaking)

**What changed:** `IChallengeService` gained `Task<int> InvalidateLiveAsync(ChallengeScope scope, CancellationToken cancellationToken = default)`, which voids every live challenge of one scope and returns how many. `ChallengeService` is the only implementation in Themia.

**Why:** an app that must kill outstanding links when something else changes (a password change, say) had no call for it short of writing to the challenges table.

**Who is affected:** anything that implements `IChallengeService`: a fake or a wrapper in a test or an app. Callers of the existing members are not affected.

**How to upgrade:** add the member. A wrapper forwards it to the inner service; a test fake voids its own live entries for the scope and returns the count.

## 0.52.0

### `IOtpLoginFlow` has a new member (breaking)

**What changed:** `IOtpLoginFlow` gained `VerifyAsync(Guid challengeId, string code, SessionRequest session, CancellationToken cancellationToken = default)`, which signs in with a one-time code and issues the session on an application channel. `OtpLoginFlow` is the only implementation in Themia.

**Why:** an app that labels its sessions with its own channel had to choose between the one-time-code gate (login-method switch, hooks, phone binding, second-factor policy) and the channel label. The flow now takes the channel, so the gate stays in one place.

**Who is affected:** anything that implements `IOtpLoginFlow`: a fake or a wrapper in a test or an app. Callers of the existing overload are not affected.

**How to upgrade:** add the member. A wrapper forwards it to the inner flow; a test fake returns what its existing overload returns. `session.AppClaims` must be empty (the overload refuses a non-empty set) and `session.ExpectedTenant` is checked against the challenge's tenant.

For a one-time-code second-factor ticket made through the channel overload, `SecondFactorContext.Provider` and `SecondFactorCompletionResult.Provider` are now the channel (they were `null` for `SecondFactorMethod.Otp`). A policy that reads `Provider` must check `Method` too.

### A custom `IChallengeDialect` must enforce the attempt bound (behaviour change)

**What changed:** the `MaxAttempts` bound of `Themia.Challenges` is now enforced by the statements that record an attempt and consume a challenge: `RecordAttemptSql` and `ConsumeSql` carry `attempts < @MaxAttempts` and take a `@MaxAttempts` parameter. The PostgreSQL, MySQL and SQL Server dialects ship with it.

**Why:** the check was done on a value read before the write, so parallel wrong guesses could be recorded beyond the configured budget.

**Who is affected:** apps with their own `IChallengeDialect`. Without the condition a custom dialect keeps the old, unbounded behaviour; nothing fails to compile.

**How to upgrade:** add `attempts < @MaxAttempts` to both statements and accept the `@MaxAttempts` parameter, as the shipped dialects do. A peek is neither charged nor consuming.

## 0.42.0

### `AllowedAttachmentContentTypes` replaces the default list (behaviour change)

**What changed:** `SmtpEmailOptions.AllowedAttachmentContentTypes` started as `{ "application/pdf" }`, and configuration binding adds to an existing set, so `application/pdf` could never be removed. The set now starts EMPTY; an empty set allows `application/pdf` only, and once any type is listed ONLY the listed types are allowed.

**Why:** a host that wants to refuse PDFs, or to allow images only, had no way to say so in appsettings.

**Who is affected:** apps (0.41.0) that added a type, in code (`options.AllowedAttachmentContentTypes.Add("image/png")`) or in configuration, and still send PDFs. They now get an `ArgumentException` for the PDF. Apps that never touched the set see no change.

**How to upgrade:** list every type you want, `application/pdf` included: `"AllowedAttachmentContentTypes": ["application/pdf", "image/png"]`.

## 0.40.0

### The logo of the paged e-tax templates comes from a host source (rollback limit)

**What changed:** `TaxDocumentTemplateOptions.Logo` (one logo for every seller) or your own `ITaxDocumentLogoSource` (`GetCurrentAsync(sellerId)` for new documents, `FindAsync(sellerId, sha256)` for issued ones) now supplies the logo of template versions `"4"` and `"5"`. `TaxDocumentService` records the SHA-256 of the logo in `TaxDocumentSnapshot.LogoSha256` when it issues a document, and copies and the ORIGINAL send print exactly that image (`TaxDocumentRenderer.RenderForSellerAsync`). Nothing changes until you set a logo: no logo means no logo box and no new field in the stored JSON, and `RenderWithLogoAsync(snapshot, ..., logo)` still works for a document without a recorded logo.

**Why:** a document must re-render to the same bytes for as long as it may be sent or copied. A logo that lives only in the host's current configuration would change every older document the day the brand changes, or be printed on the wrong seller's documents.

**Who is affected:** apps that opt into a logo. Others only see new public members.

**How to upgrade:**
- One seller, never rebranded: `ConfigureThemiaETaxTemplates(o => { o.TemplateVersion = "4"; o.Logo = new TaxDocumentLogo(bytes); });`.
- Several sellers, or a rebrand: register your own `ITaxDocumentLogoSource` and keep every logo that an issued document may still reference, looked up by seller and `TaxDocumentLogo.Sha256`. Both calls run on the issue path and on every render, so serve them from memory or a cache.
- If the logo recorded on a document is gone, `RenderCopyAsync` throws `TaxDocumentLogoException` and the sender fails the document at once with `logo_unavailable` (no retry); restore the image and requeue it.
- `TaxDocumentRenderer.RenderAsync(snapshot, ...)` has no seller and throws for a snapshot that records a logo; use `RenderForSellerAsync(sellerId, snapshot, ...)`. A `TaxDocumentRenderer` built by hand with `new TaxDocumentRenderer(pdf)` has no logo source and fails such documents closed; pass one, or resolve the renderer from DI.
- `Logo` set together with template version `"1"` to `"3"` throws at registration.

**Rollback limit:** documents issued WITHOUT a logo are byte-identical to 0.39 documents and stay readable by 0.39. A document issued WITH a logo carries `logo_sha256`, which a 0.39 reader rejects (the snapshot reader refuses unknown members), so rolling an app back to 0.39 makes only those documents unreadable (the sender records `snapshot_integrity`). Do not turn the logo on in an app that may still roll back.

## 0.39.0

### A new credit note must carry `ReasonKind` (breaking)

**What changed:** `TaxDocumentSnapshotValidator` now requires `TaxNoteReference.ReasonKind` (`TaxNoteReason`: `PriceReduction`, `GoodsReturned`, `Compensation`, `DepositRefund`, `ServiceCancelled`) on every new credit note, refuses it on a debit note, and rejects a `ReasonCode` that differs from `TaxNoteReasons.CodeOf(ReasonKind)` when both are set. A new credit note without a `ReasonKind` fails validation with `Required` on `note.reason_kind`.

**Why:** section 82/10 allows a credit note only for a short list of reasons, and the A5/A4 credit note prints them as ticks. Making the kind a typed field (not a free string) lets the template and the validator agree on it.

**Who is affected:** an app that issues credit notes through `TaxDocumentService` or validates them itself. Documents already issued are untouched: the stored JSON and hash of an old snapshot are byte-identical, and the validator never re-checks stored snapshots.

**How to upgrade:** set the kind where the credit note is built.

```csharp
Note = new TaxNoteReference { /* ... */ Reason = "Price correction", ReasonKind = TaxNoteReason.PriceReduction }
```

### New withholding certificates are issued under template version 2 (behaviour change)

**What changed:** `WithholdingTemplates.CurrentVersion` is `"2"`, so a certificate issued from 0.39.0 records template version 2, a layout closer to the Revenue Department's 50 bis form. Certificates already issued keep rendering under version 1, byte for byte; `IsSupported` accepts `"1"` and `"2"`.

**Why:** version 1 differs from the official form in a few places (indentation of the dividend rows, the footnote's position, the shape of the tax-id cells). A layout change always ships as a new version, never an edit.

**Who is affected:** an app that issues withholding certificates and compares the printed layout, or pins `WithholdingTemplates.CurrentVersion` in a test. The printed words and amounts are the same.

**How to upgrade:** nothing for the common case. A test that asserted `CurrentVersion == "1"` now sees `"2"`.

## 0.36.0

### Reserved claim types, and role/claim writes in their own transaction (behaviour change)

**What changed:** `IClaimService.AddUserClaimAsync` and `AddRoleClaimAsync` throw `ArgumentException` for a claim type Themia sets itself (`ReservedClaimTypes.IsReserved`: `sid`, `tenant_id`, every `themia:*` claim, the role, name and subject claims in long and short form, the registered JWT claims), and `ClaimsPrincipalFactory` skips stored claims of those types. Separately, `AssignRoleAsync`, `RemoveRoleAsync` and the four claim add/remove methods now run in `IUnitOfWork.ExecuteInTransactionAsync`.

**Why:** a stored claim of a type Themia issues could forge or shadow the stamp, tenant or platform marker, session id or roles on the principal. The transaction makes the stamp rotation and the write commit together, so a login in between cannot mint a token with the new stamp and the old roles.

**Who is affected:** an app that stored such a claim (the write now throws and the stored row stops appearing on principals; removing it still works), and an app that calls those methods inside an outer transaction or a joined connection on the Dapper peer (it refuses nested transactions; they used to join). A custom `MultiTenancyOptions.ClaimType` is not reserved: do not store it as a user or role claim.

**How to upgrade:** nothing for the common case. Remove stored claims of reserved types with `RemoveUserClaimAsync` / `RemoveRoleClaimAsync`, and call the role and claim methods outside an outer transaction.

## 0.35.3

### `IUserService.SetPasswordAsync` clears the lockout (behaviour change)

**What changed:** setting a password now also zeroes `AccessFailedCount` and clears `LockoutEnd`, so the owner can log in straight after a reset.

**Why:** with the new `LockoutPolicy.KeepCount` / `Progressive` a lock can last up to `MaxLockoutDuration`, and someone else's wrong guesses could otherwise leave the owner locked out after recovering the account. The default policy gets the same behaviour so there is one rule.

**Who is affected:** a host that calls `SetPasswordAsync` for an admin password set and relied on a locked account staying locked. Lock it another way (`IsActive = false` via `SetActiveAsync`, or an `IUserLifecycleHooks.OnBeforeSetPasswordAsync` refusal) if that matters.

**How to upgrade:** nothing for the common case. `LockoutPolicy` and `MaxLockoutDuration` are opt-in (default `ResetCountOnLock`).

## 0.35.2

### `ThemiaMigrations.Run` retries a dropped lock connection (behaviour change, opt out with `LockConnectRetries = 0`)

**What changed:** opening the connection that takes the migration lock, and taking the lock on a session that dropped, are retried on a fresh connection when the failure is transient: a socket or stream error, a connect timeout, or on PostgreSQL a connection-class server state (SQLSTATE 08xxx, 57P01, 57P03). Defaults are 3 retries with a 1 s doubling backoff, each logged as a Warning with the exception type only.

**Why:** nothing has been applied when that connection drops, so a retry is safe, and without it a busy host (load average 40-80 behind a Docker port forward) failed opsezy's test gate 4 runs in 5 with `MigrationLockException`.

**Who is affected:**
- Any host that calls `ThemiaMigrations.Run`: a database that is really unreachable now throws after about 7 s of retries instead of at once.
- Hosts that wrapped `Run` in their own retry for this failure.
- Custom `IMigrationEngineAdapter` implementations: the new `IsTransientFailure(Exception)` member has a default body (`false`), so nothing breaks. The runner no longer trusts `DbException.IsTransient`, because Npgsql also sets it for server errors (55P03, 40001, 40P01, 53300) that a new connection does not cure. Only the PostgreSQL adapter classifies driver errors so far; MySQL and SQL Server retry socket, IO and connect-timeout failures only.

**How to upgrade:**

```csharp
// before: a local retry around Run
Retry(() => ThemiaMigrations.Run(MigrationEngine.Postgres, connectionString, assemblies));

// after: drop the wrapper; tune or disable the built-in retry if needed
ThemiaMigrations.Run(MigrationEngine.Postgres, connectionString,
    new ThemiaMigrationOptions { LockConnectRetries = 0 }, assemblies); // 0 = fail at once, as before
```

A genuine lock wait timeout and any failure inside a migration are never retried.

## 0.35.1

### Log events no longer carry `IpAddress`, `RequestBody` or `RequestContext` (behaviour change for custom sinks and for async-wrapped Exceptional sinks)

**What changed:** `HttpContextEnricher` used to add `IpAddress`, `RequestBody` and (with `CaptureRequestContext` on) `RequestContext` to every log event, so a host that attached it to its whole Serilog logger wrote the caller's address and a JSON blob of every request header, cookie, query and form value on every line of every sink. It now adds only `Url`, `HttpMethod`, `Host` and `StatusCode`. `ExceptionalSerilogSink` reads the other three from the current request itself while it stores an exception, so the stored `ExceptionEntry` and the dashboard are unchanged.

**Why:** the first version broke a no-PII log policy for any host that followed the registration docs (found in the ezy-assets production logs).

**Who is affected:**
- Hosts that wrap `ExceptionalSerilogSink` in `Serilog.Sinks.Async` (or any batching or background-queue wrapper). The wrapper emits on its own thread, where `IHttpContextAccessor.HttpContext` is null, so the sink has no request to read and the stored `IpAddress`, `RequestBody` and `RequestContext` are empty.
- Custom sinks or enrichers that read `IpAddress`, `RequestBody` or `RequestContext` from the log event.

**How to upgrade:**

```csharp
// before: wrapped, which now loses the request data
.WriteTo.Async(a => a.Sink(sp.GetRequiredService<ExceptionalSerilogSink>()))

// after: register the sink directly
.WriteTo.Sink(sp.GetRequiredService<ExceptionalSerilogSink>())
```

A host that must not block the logging thread on the store should queue inside its own `IExceptionStore` decorator. A custom sink that needs the caller address reads it from `IHttpContextAccessor` while it emits. Hosts that attach the enricher and the sink as documented need no change.

## 0.35.0

### `IRefreshTokenService.RevokeAsync` and `IAuthenticationFlow.LogoutAsync` report whether anything was revoked (breaking for implementers and test doubles)

**What changed:** `IRefreshTokenService.RevokeAsync(rawToken, allForUser, ct)` now returns `Task<int>` (the number of tokens revoked) instead of `Task`, and `IAuthenticationFlow.LogoutAsync(refreshToken, allSessions, ct)` returns `Task<LogoutOutcome>` (`Revoked` or `NotFound`). The mounted `logout` endpoint answers 204 only for `Revoked`, otherwise the generic 401.

**Why:** with a claims-only tenant strategy the logout request has no tenant scope, the owner lookup found nobody, nothing was revoked, and the endpoint still said 204, so a caller believed a session had ended when its token still refreshed. An enum or a count that every caller must read cannot be ignored the way a silent `Task` could (coord #0166).

**Who is affected:** classes that implement `IRefreshTokenService` or `IAuthenticationFlow` (decorators, test doubles), and code that awaits `LogoutAsync` or `RevokeAsync` and assumes success. Callers that only `await` the call still compile.

**How to upgrade:**

```csharp
// before
public Task RevokeAsync(string rawToken, bool allForUser, CancellationToken ct) { ...; return Task.CompletedTask; }
public Task LogoutAsync(string refreshToken, bool allSessions, CancellationToken ct) { ... }

// after
public Task<int> RevokeAsync(string rawToken, bool allForUser, CancellationToken ct) { ...; return Task.FromResult(revokedCount); }
public Task<LogoutOutcome> LogoutAsync(string refreshToken, bool allSessions, CancellationToken ct) { ...; return Task.FromResult(LogoutOutcome.Revoked); }
```

Treat `0` and `LogoutOutcome.NotFound` as "nothing happened", not as a completed logout.

**Decorators:** a class that wraps `IRefreshTokenService` must also forward the new `FindOwnerAsync`. Without it the default answers from `ResolveOwnerAsync` with `RefreshTokenOwner.TenantKnown` false, the owner's tenant is lost, and the logout hooks run in the caller's scope.

**HTTP clients:** `POST logout` now answers 401 (it was 204) when nothing was revoked, that is for an unknown or already-revoked refresh token. A client that treated any logout response as success should treat 401 as "already signed out" and clear its local session.

### A refresh token now rotates as its own owner whatever tenant scope the request has (breaking for code that relied on the old rejection)

**What changed:** `IRefreshTokenService.ValidateAndRotateAsync` used to return `Invalid` for a token whose owner was not visible in the caller's tenant scope. The token hash is now the proof: the owner is found in whatever tenant it belongs to and the rotated pair is that owner's, in that owner's tenant.

**Why:** a refresh request has no JWT, so under a claims-only strategy the scope is null and every tenant user's refresh was rejected (coord #0166). The token can still only act as the user it was issued to.

**Who is affected:** anyone who depended on "a token presented in another tenant's scope is rejected" as an isolation check. It is not one anymore; the 256-bit token is the credential. `RevokeAllForUserAsync(userId)` and `IUserService` are unchanged and still resolve in the caller's scope.

**Platform users:** refresh also refuses a platform user's token (without consuming it) when `IdentityModuleOptions.AllowPlatformLogin` is `false`, so a platform session opened while the option was on ends at its next refresh once it is turned off.

**How to upgrade:** nothing to change for hosts that already set the tenant scope. Hosts with a claims-only strategy can drop their own scope-setting endpoints for refresh and logout.

### `OtpLoginFlow` constructor gained `IOtpRecipientResolver` and `IdentityModuleOptions` (breaking for hand-construction of the 0.34.0 type)

**What changed:** the 0.34.0 `OtpLoginFlow` constructor gained two parameters: `IOtpRecipientResolver recipients` as the 2nd argument (after `users`) and `IdentityModuleOptions identityOptions` just before `timeProvider`. `OtpRecipientResolver` is new in this release and takes the same options. One-time-code login now honours `AllowPlatformLogin`.

**Who is affected:** only code that calls `new OtpLoginFlow(...)` itself (tests, custom composition). Hosts that use `AddThemiaIdentityOtpLogin` need no change.

**How to upgrade:**

```csharp
// before (0.34.0)
new OtpLoginFlow(users, challenges, sender, phoneNormalizer, principalFactory, accessTokens,
    refreshTokens, hooks, observers, timeProvider, logger);

// after
new OtpLoginFlow(users, recipients, challenges, sender, phoneNormalizer, principalFactory, accessTokens,
    refreshTokens, hooks, observers, identityOptions, timeProvider, logger);
```

## 0.31.3

### `Themia.Payments.Beam` pre-flights refunds and refuses non-refundable/missing payment methods (breaking for unserviceable refund attempts)

**What changed:** `BeamPaymentGateway.RefundAsync` now reads the charge's payment method via `GetByIdWithPaymentMethodAsync` for full refunds as well as partial refunds, refusing methods outside `CARD`, `CARD_INSTALLMENTS`, `QR_PROMPT_PAY`, `ALIPAY`, and `WECHAT_PAY` locally with `PaymentApiException(FailureKind.Validation, "refund_method_unsupported", 0)`. A full refund on a charge whose Beam payload lacks `paymentMethod.paymentMethodType` (null or omitted) is failed closed and refused locally with `FailureKind.Validation` instead of being posted to Beam's `/api/v1/refunds`.

**Why:** Non-refundable methods (bank apps, e-wallets) have no API refund on Beam. Previously, full refunds skipped the payment method check and posted directly to Beam, where failures were unmapped or asynchronous, causing caller retry loops (e.g. `propertiezy`'s `BoostPaymentReconcileJob`) to retry indefinitely. Failing closed locally ensures unserviceable refunds terminate immediately and route to manual staff settlement.

**Who is affected:** Callers requesting refunds for charges paid with non-refundable methods, or charges where Beam does not report `paymentMethod.paymentMethodType`. Callers issuing legitimate refunds for refundable methods (`CARD`, `QR_PROMPT_PAY`, etc.) are unaffected, though full refunds now perform an additional `GET /api/v1/charges/{id}` call (bringing total calls to 3 by charge ID, 5 by link ID).

**How to upgrade:** Ensure callers treat `PaymentApiException` with `FailureKind.Validation` as terminal (routing to staff review) rather than retrying.


## 0.31.0

### `IAuditRecorder` added `RecordOnAsync` (breaking for external `IAuditRecorder` implementers)

**What changed:** `IAuditRecorder` added a second member:
```csharp
ValueTask<Guid> RecordOnAsync(
    AuditEntry entry,
    object? payload,
    DbConnection connection,
    DbTransaction? transaction = null,
    CancellationToken cancellationToken = default);
```

**Why:** Adopters needing transactional audit recording without taking `Themia.Modules.Audit` (such as `ezy-assets` under coord #0156) need to record directly on the caller's open `DbConnection` and ambient `DbTransaction`.

**Who is affected:** Any consumer that directly implements `IAuditRecorder` (e.g. test mocks or custom recorders). Consumers who only consume `IAuditRecorder` are completely unaffected.

**How to upgrade:** Implement `RecordOnAsync` on custom `IAuditRecorder` implementations or delegate to `AuditRecorder.RecordOnAsync`.


## 0.30.2

### `LocalStorageProvider` throws at construction for a half-configured public container (breaking for such configs)

**What changed:** `new LocalStorageProvider(options)` throws `ArgumentException` when exactly one of
`LocalStorageOptions.PublicRootPath` and `PublicBaseUrl` is set.

**Why:** the public container is both-or-neither, but only `LocalStorageOptions.Validate()` enforced it and the
constructor does not call `Validate()`. A config with only `PublicBaseUrl` constructed, `GetPublicUrl` returned a URL,
and every read or write of a `public/` key then threw `InvalidOperationException` at request time. A config with
only `PublicRootPath` could store public objects that had no URL. `S3StorageProvider` already refused the same
state at construction.

**Who is affected:** a Local config that sets one of the two and never touched a `public/` key, which worked
until now. A config that calls `Validate()` was already refused, and one that sets both or neither is unaffected.

**How to upgrade:** set both, or neither.

```csharp
// before: constructs, then fails on the first public/ key
new LocalStorageOptions { RootPath = root, PublicBaseUrl = "https://cdn.example.com/media" };

// after: both...
new LocalStorageOptions { RootPath = root, PublicRootPath = publicRoot, PublicBaseUrl = "https://cdn.example.com/media" };
// ...or neither
new LocalStorageOptions { RootPath = root };
```

Nothing else about the constructor changed: it still does not require a `SigningKey` or check the rest of `Validate()`.

## 0.30.1

### `IStorageProvider.PutAsync` throws when the key prefix and `Visibility` disagree (breaking for direct provider callers)

**What changed:** `LocalStorageProvider.PutAsync` and `S3StorageProvider.PutAsync` throw `ArgumentException`
when `StoragePutOptions.Visibility` does not match the key: `Private` with a key starting `public/`, or
`Public` with a key that does not.

**Why:** the provider picks the container from the key prefix alone, so `Visibility` was silently ignored.
A caller who asked for `Private` on a `public/` key got a world-readable object and nothing said so — for a
document carrying personal data, a disclosure (coord #0147).

**Who is affected:** code calling `IStorageProvider.PutAsync` directly in either mismatched shape:

- a `public/` key with the default `Visibility` (`Private`) — previously stored public;
- an unprefixed key with `Visibility = Public` — previously stored private, so the object was never
  reachable at its public URL.

`ITenantStorage` builds the prefix from `Visibility`, so its callers are unaffected.

**How to upgrade:**

```csharp
// before — stored publicly because of the key; Visibility defaulted to Private and was ignored
await provider.PutAsync("public/listings/42.jpg", stream, new StoragePutOptions("image/jpeg"));

// after — say what the key already says
await provider.PutAsync("public/listings/42.jpg", stream,
    new StoragePutOptions("image/jpeg", Visibility: StorageVisibility.Public));

// before — asked for Public, stored private because the key has no prefix
await provider.PutAsync("listings/42.jpg", stream,
    new StoragePutOptions("image/jpeg", Visibility: StorageVisibility.Public));

// after — a public object's key carries the prefix
await provider.PutAsync(StorageKey.PublicPrefix + "listings/42.jpg", stream,
    new StoragePutOptions("image/jpeg", Visibility: StorageVisibility.Public));
```

## 0.29.0

### Original link/unlink hook overloads lose their `CancellationToken` default (breaking for direct callers)

**What changed:** `IUserLifecycleHooks.OnBeforeLinkExternalLoginAsync(Guid, string, string, CancellationToken)`
and `OnBeforeUnlinkExternalLoginAsync(Guid, string, CancellationToken)` no longer default the token. The
default moved to the new overloads that take `IReadOnlyList<ExternalLoginInfo> currentLogins`.

**Why:** the new overloads exist so a hook can see the user's current links (coord #0139). The public-API
analyzer requires an optional parameter to sit on the overload with the most parameters (RS0027), and two
overloads that both default the token are ambiguous to extend later (RS0026).

**Who is affected:** only code that *calls* one of the original overloads without passing a token — usually a
test invoking a hook directly. Implementations compile unchanged, and are still consulted: the module calls
the new overloads, whose defaults forward to the originals.

**How to upgrade:**

```csharp
// before
await hooks.OnBeforeUnlinkExternalLoginAsync(userId, "telegram");

// after — pass the token, or move the rule to the overload that carries the user's links
await hooks.OnBeforeUnlinkExternalLoginAsync(userId, "telegram", CancellationToken.None);
```

## 0.27.0

### `IRefreshTokenService.RevokeAllForUserAsync` (breaking for custom implementations)

**What changed:** `IRefreshTokenService` gains
`Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken = default)`, with **no
default implementation**.

**Why:** a caller that unlinks a compromised external identity has no token of that session to present,
and sessions are not tagged by the identity that opened them — revoking every session of the user by id is
the only way to end the compromised one. A default that did nothing would compile everywhere and let that
caller believe the sessions had ended while every one stayed valid. The previous addition to this
interface (`ResolveOwnerAsync`) *did* get a default, because returning null only loses an audit
attribution; this one cannot fail safe, so it fails to compile instead.

**Who is affected:** only code that implements `IRefreshTokenService` itself — including test doubles.
Two of Themia's own test fakes broke on this change; that is the signal, not an accident. Callers of the
interface, and anyone using the built-in `RefreshTokenService`, change nothing.

**How to upgrade:**

```csharp
// before — compiled against 0.26
public sealed class MyRefreshTokenService : IRefreshTokenService { /* ... */ }

// after — revoke every non-expired, non-revoked token the user holds, and say how many
public async Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
{
    // resolve the user in the caller's tenant scope first: an id from another tenant revokes nothing
    return await _store.RevokeActiveForUserAsync(userId, _clock.GetUtcNow(), ct);
}
```

A test double that never issues real tokens can return `Task.FromResult(0)` — but record the call, so the
test that needs sessions ended can assert they were.

## 0.25.1

### `IMigrationEngineAdapter.CreateConnection` (breaking for third-party adapters)

**What changed:** `IMigrationEngineAdapter` has a new member:

```csharp
DbConnection CreateConnection(string connectionString);
```

**Why:** `Themia.Scheduling` built its execution-history connections from a `switch` on
`MigrationEngine` that constructed `NpgsqlConnection` / `SqlConnection` itself, which forced the
package to declare **both** drivers — so a PostgreSQL-only adopter still took
`Microsoft.Data.SqlClient` and, with it, `Microsoft.IdentityModel.*` and `Azure.Identity` (coord
#0126). Routing through the adapter means only the single engine package an adopter chose carries a
driver. It is a *pooled* connection, distinct from `CreateUnpooledConnection`: that one exists for the
migration lock, which is held for an entire migration, and a Quartz ADO job store must not inherit
that.

**How to upgrade:** nothing to do if you use Themia's own adapters — the three in-box implementations
are updated. If you implement `IMigrationEngineAdapter` yourself, add the member; for every engine
Themia supports the body is the plain constructor:

```csharp
public DbConnection CreateConnection(string connectionString) => new NpgsqlConnection(connectionString);
```

### Engine-specific calls now populate `MigrationEngineRegistry`

**What changed:** behaviour only, and strictly additive. `AddThemiaExceptional{Engine}`,
`AddThemiaAudit{Engine}`, `AddThemiaChallenges{Engine}` and `PersistKeysToThemia{Engine}` now also call
`MigrationEngineRegistry.Add(...)` for their engine.

**Why:** those calls knew their engine at compile time and skipped the registry on purpose, which left
an adopter who used *only* engine-specific calls with an empty registry — and then anything resolving
the same engine by enum (`SchedulingSchema.Migrate`, any `Themia.Modules.*` constructor) threw
`InvalidOperationException: … no adapter is registered` at startup, after a clean build. `THEMIA2001`
could not catch it, because the engine package **was** referenced (see the note under 0.25.0).

**How to upgrade:** nothing required. If you added `AddThemiaDataMigrations{Engine}()` only to satisfy
that error, you may now drop it *provided* you make at least one engine-specific call — but keeping it
is harmless and still correct, and it remains **required** if you use `Themia.Scheduling` or a module
without any engine-specific package.

## 0.25.0

### `Themia.Data.Migrations` split by engine

**What changed:** `Themia.Data.Migrations` no longer bundles a FluentMigrator runner or ADO driver for
every engine. Each engine now lives in its own package —
`Themia.Data.Migrations.{PostgreSql,MySql,SqlServer}` — carrying that engine's
`FluentMigrator.Runner.*`, its driver, and an `IMigrationEngineAdapter` implementation. The core keeps
only `FluentMigrator` and `FluentMigrator.Runner.Core`.

**Why:** the pre-split core measured at fifteen nuspec dependencies — three runners and three ADO
drivers (`Npgsql`, `MySqlConnector`, `Microsoft.Data.SqlClient`) a given deployment mostly does not
use, dragged in by a `ProjectReference` and flattened into every consumer's restore graph (coord
#0116, #0117). `Themia.Data.Migrations`'s resolved dependency set is now pinned by a packaging test
that fails the moment any of those three drivers returns by any path.

**How to upgrade** depends on which family you use:

**No source change *if you already make the engine-specific call*** — `Themia.Audit`,
`Themia.Exceptional` (through its engine package,
`AddThemiaExceptionalPostgres`/`…MySql`/`…SqlServer`), `Themia.Challenges`, and
`Themia.AspNetCore.DataProtection`. Each of these families has an engine-specific call
(`AddThemiaAuditPostgreSql()`, `PersistKeysToThemiaPostgres(…)`, …) that knows its engine at compile
time; that call now also registers the adapter. If you make it, `Program.cs` is untouched, the
documented call order still works, and `runMigration: false` still means no migration — a
package-reference bump only. Add the matching `Themia.Data.Migrations.{PostgreSql,MySql,SqlServer}`
package reference (it usually arrives transitively through the engine package you already reference)
and rebuild.

**But `AddThemiaAudit(runMigration: true)` now needs `AddThemiaAudit{Engine}()` to migrate at all.**
Before this change `AddThemiaAudit` applied the migration on its own. It now only records the request,
and the migration runs when `AddThemiaAuditPostgreSql()` / `…MySql()` / `…SqlServer()` supplies the
engine on the same `IServiceCollection` (either call order works). An adopter using the neutral
`Themia.Audit` with their **own** `IAuditDialect`/`IAuditStore` — a custom dialect, SQLite — previously
got the table from `AddThemiaAudit` alone and would now get nothing. That case is not left silent: the
requested-but-unpaired migration fails `AuditOptions` validation at startup, naming the call to add. To
upgrade, either add the `AddThemiaAudit{Engine}()` call for your engine, or pass `runMigration: false`
if you create the audit table yourself.

**One new line** — `Themia.Scheduling`, all seven `Themia.Modules.*` (`Export`, `Identity.Dapper`,
`Identity.EFCore`, `Messaging`, `Notifications`, `Pdf`, `Storage`), and any caller of the
custom-dialect `AddThemiaExceptionalProvider(...)` overload (an adopter supplying their own
`IExceptionalSqlDialect` rather than going through an engine package). These resolve their engine
through a runtime registry — the migration engine is a config-bound `MigrationEngine` enum value, not
known at compile time — so add:

```csharp
services.AddThemiaDataMigrationsPostgreSql();   // or …MySql() / …SqlServer(), matching your engine
```

**Position matters in exactly one of these cases.** The seven modules migrate from
`IThemiaModule.InitializeAsync`, which runs after the container is built, so
`AddThemiaDataMigrations{Engine}()` may go anywhere in `Startup`/`Program.cs`. `Themia.Scheduling`
follows the same rule. The **custom-dialect `AddThemiaExceptionalProvider` path is the exception**: it
migrates synchronously during registration, so there `AddThemiaDataMigrations{Engine}()` must be
called *before* `AddThemiaExceptionalProvider(...)`, not merely before the host starts:

```csharp
// custom-dialect Exceptional — order required
services.AddThemiaDataMigrationsPostgreSql();
services.AddThemiaExceptionalProvider(myDialect, configure, MigrationEngine.Postgres, connectionString, runMigration: true);
```

**If you upgrade and add nothing:** an app whose `OutputType` is `Exe` and which references **no**
engine package at all fails at build with `THEMIA2001`, naming the packages to choose from. Otherwise
you get a runtime `InvalidOperationException` the first time `ThemiaMigrations.Run` (or a module's
migration step) resolves an engine with nothing registered, naming the package and the
`AddThemiaDataMigrations{Engine}()` call to add.

**What `THEMIA2001` does and does not cover.** It checks for the engine **package**, not for the
`AddThemiaDataMigrations{Engine}()` **call**. It is an MSBuild target, and a guard that lives in the
build cannot see a call site the build never reaches — MSBuild sees your `PackageReference` graph, not
your C#. So an app that references an engine package (directly, or transitively through
`Themia.Exceptional.PostgreSql`, `Themia.Audit.SqlServer`, …) and never makes the call builds clean and
still fails at boot. That gap is closed from the next release onward — every engine-specific entry point
now registers its adapter as a side effect — but on 0.25.0 exactly, make the call.

**Not fixed by this change:** `Themia.Data.Migrations.SqlServer` still carries
`Microsoft.IdentityModel.*` and `Azure.Identity` — `FluentMigrator.Runner.SqlServer` declares
`Microsoft.Data.SqlClient` itself, which brings the JWT/Azure stack with it regardless of anything
Themia does. Only PostgreSQL and MySQL adopters shed it.

### `Themia.Audit/README.md`: the read surface was never tenant-locked

**What changed:** documentation only — no API or behaviour changed. `Themia.Audit/README.md` now
states plainly that `IAuditStore.QueryAsync` is defined in `Themia.Audit` itself (not in
`Themia.Modules.Audit`), and spells out `AuditQuery`'s two independent tenant knobs:
`AuditQuery.TenantId = null` (the default) means *no filter* — every tenant's rows plus host-level
rows — and `AuditQuery.HostLevelOnly = true` is the single-org case (only rows with a `null` stored
`TenantId`).

**Why:** two independent consumers (coord #0116, #0117) read the previous text and both concluded the
read surface was tenant-locked to the ambient tenant, and treated that as a blocker. It never was —
`ITenantAuditReader` (`Themia.Modules.Audit`) is a convenience wrapper over `QueryAsync`, not a gate in
front of it. Nothing to upgrade; re-read the README if you hit the same conclusion.

## 0.19.0

### `IUserService` mutations return `UserMutationResult`

**What changed:** the seven mutating methods on `IUserService` — `SetEmailAsync`, `ConfirmEmailAsync`,
`SetPhoneNumberAsync`, `ConfirmPhoneNumberAsync`, `SetPasswordAsync`, `SetActiveAsync`, `DeleteAsync` —
now return `Task<UserMutationResult>`. Five returned `Task<bool>`; the other two returned
`SetEmailResult` / `SetPhoneNumberResult`, which are **removed**.

**Why:** `IUserLifecycleHooks` (new in this release) lets an app refuse a mutation *with a reason*
meant for whoever attempted it — "this is the only way you can sign in". A `bool` cannot carry that
reason, and `false` already meant "no such user", so a refusal would have been indistinguishable from
a programming error. Giving all seven the same result type means the reason is reachable from every
mutation, not only the two that happened to have an enum already.

`UserMutationResult` exposes `Outcome` (`Success` / `UserNotFound` / `Duplicate` / `Refused`),
`Reason` (set only for `Refused`), and `Succeeded`.

**How to upgrade:**

```csharp
// before — bool
if (await users.SetActiveAsync(userId, false, ct)) { … }

// after
if ((await users.SetActiveAsync(userId, false, ct)).Succeeded) { … }
```

```csharp
// before — SetEmailResult
switch (await users.SetEmailAsync(userId, email, ct))
{
    case SetEmailResult.Success:      return NoContent();
    case SetEmailResult.Duplicate:    return Conflict("That address is already in use.");
    case SetEmailResult.UserNotFound: return NotFound();
}

// after — same shape, one extra state to map
var result = await users.SetEmailAsync(userId, email, ct);
return result.Outcome switch
{
    UserMutationOutcome.Success      => NoContent(),
    UserMutationOutcome.Duplicate    => Conflict("That address is already in use."),
    UserMutationOutcome.UserNotFound => NotFound(),
    UserMutationOutcome.Refused      => Conflict(result.Reason),
    _ => throw new UnreachableException(),
};
```

Map `Refused` even if you register no hooks today — the exhaustive `switch` is what forces you to
revisit this call site the day someone does.

**If you implement `IUserService` yourself** (including test doubles and decorators), update the seven
signatures. The compiler finds every one: the change is a return-type break, so nothing compiles
silently against the old contract.

**If you construct `UserService` directly**, it takes a new final constructor parameter,
`IUserLifecycleHooks`. Through DI nothing changes — `AddThemiaIdentityCore` registers a permissive
default with `TryAdd`, and an implementation you register first survives.

## 0.17.0

### A table off the `search_path` now stops the host at startup

**What changed:** five PostgreSQL stores — `Themia.AspNetCore.DataProtection`, `Themia.Exceptional`,
`Themia.Challenges`, `Themia.Modules.Messaging` and `Themia.Modules.Pdf` — now verify at host startup
that the table they address without a schema actually resolves through the connection's `search_path`.
A table that does not resolve throws `Themia.Data.Probes.SchemaVisibilityException` from
`IHostedService.StartAsync`, and the host does not start.

**Why:** FluentMigrator ignores `search_path` on PostgreSQL — it resolves an unqualified migration to
`public` for both its existence probe and its DDL — while Themia's stores issue unqualified SQL through
Npgsql, which follows `search_path`. On a non-default `search_path` the migration manages one table and
the store reads another, and nothing says so.

The expensive shape is a fresh database with `public` off the path: the migration creates
`public.<table>`, the deploy goes green, health checks pass, and the first runtime use fails with
`42P01`. For Data Protection the key ring is not read at boot but when the first protector is created —
so it presented as *"deploy went green, users cannot sign in"*, with the fault dating from the deploy.
Moving the failure to startup is the whole point of the change (coord #0088).

**How to upgrade:** nothing to do if your `search_path` resolves the schema holding these tables — which
is every deployment on the PostgreSQL default. If your host now refuses to start, the message names the
identifier and the schemas that do hold a table of that name. Either:

```
# put the schema Themia's migrations write to on the path
ALTER ROLE <app_role> SET search_path = public;
```

or point the connection at the schema that actually holds the table.

**What it does NOT assert:** that the table lives in `public`. If you run Themia tables in your own
schema with your own migrations (`runMigration: false`), that keeps working — resolvability is the only
claim Themia is entitled to make, because it cannot know which schema a table should be in.

**A connection failure does not stop the host.** The probe warns and continues if it cannot reach the
database. It is not a liveness check, and a database blip will not fail your deploy.

**Known limitation — a case the probe cannot reach.** Four migrations mix DDL styles that resolve schema
differently: fluent `Create.Table(...)`, which FluentMigrator forces to `public`, alongside raw
`Execute.Sql` DDL, which follows `search_path`. `Themia.Challenges`, `Themia.Modules.Messaging`,
`Themia.Modules.Pdf` and `Themia.AspNetCore.DataProtection` are all affected; only `Themia.Exceptional`
is clean. On a non-default `search_path` those migrations are internally inconsistent and throw *during
migration*, before the probe runs — so on a first boot you get the migration's own, less specific error.
The migrations are deliberately unchanged: they are shipped, and Themia's migrations are forward-only.

**Module initialisation ordering.** `Themia.Modules.Pdf` and `Themia.Modules.Messaging` create their
tables in `IThemiaModule.InitializeAsync`, which your application drives — nothing in the framework
calls it. If you initialise Themia modules from your own `IHostedService`, register it *before* the
module's `Add...` call, or initialise before `IHost.StartAsync`; otherwise the probe runs first and a
legitimate first boot against a fresh database fails.

## 0.16.2

### Mixed Themia versions are now refused at startup

**What changed:** `ThemiaMigrations.Run` compares its own version against each `Themia.*` migration
assembly it is asked to apply, and throws when the major.minor differ — before opening any connection.

**Why:** Themia ships every package at one version, and a mixed set is how coord #0085 reached
production. A 0.16.0 runner drove a 0.15.0 migration set: the newer runner starts an empty per-assembly
ledger and replays the older migrations, which may predate the guards that make a replay safe. The host
crash-looped on `CREATE TABLE`.

The route in is ordinary. With central package management and `CentralPackageTransitivePinningEnabled`,
a package you reference only transitively is pinned to whatever your direct reference asks for. A
grouped dependency-bot PR that raises most Themia packages and leaves one behind therefore holds that
one — and its transitive core — at the old version. **Nothing is downgraded**, so NuGet warns about
nothing, and restore, build and tests are green. The mismatch exists only in the built image.

**How to upgrade:**

- Align every `Themia.*` package to the same version. If a bot bumps them, group the whole family so a
  partial bump cannot be produced.
- Worth asserting in your own suite, since it is one line and catches the same thing at build time:

```csharp
var versions = AppDomain.CurrentDomain.GetAssemblies()
    .Where(a => a.GetName().Name?.StartsWith("Themia.") == true)
    .Select(a => a.GetName().Version).Distinct().ToList();
Assert.Single(versions);
```

**What is NOT checked:** your own migration assemblies. Passing them to `Run` is the supported way to
use it, and their versioning has nothing to do with Themia's — only names beginning `Themia.` are
compared. A patch-level difference is allowed; the minor is where a pre-1.0 breaking change lands.

## 0.16.0

### Themia migrations move to their own version tables

**What changed:** every Themia migration assembly now records itself in `themia_version_<assembly>`
instead of FluentMigrator's shared `VersionInfo`.

**Why:** `VersionInfo` is also where your own FluentMigrator runner records. Neither runner can see the
other's assemblies, and FluentMigrator skips any version number already listed — so a number used on
both sides made one migration of the pair a silent no-op. Not a failed deploy: a missing table,
discovered whenever something first touched it. ezy-assets lost `data_protection_keys` this way for
fifteen days (coord #0078). Themia had also collided with *itself*: `Themia.Exceptional` and
`Themia.Modules.Notifications` both shipped `202606220001`.

**What happens on your first deploy with this version:**

Each Themia migration **runs once more**. The new ledger is empty, so nothing in it says the migration
already ran. Every Themia migration checks for the objects it creates and returns if they are there, so
you should see no schema change and no error.

> **0.16.0 did not do this for four assemblies.** `Themia.Modules.Identity`,
> `Themia.Modules.Notifications`, `Themia.Modules.Storage` and `Themia.Modules.Export` guarded only the
> *schema* they create and then created their tables unconditionally, so the replay above failed
> `CREATE TABLE` with **42P07 / "already exists"** and crash-looped the host at boot. If you take
> DataProtection, Exceptional, Challenges, Messaging, Pdf or Scheduling only, you were never affected.
> Fixed in **0.16.1** — upgrade straight to it and the replay behaves as described above. Nothing to
> undo if you already tried and rolled back: the failing migration ran in a transaction, so it left
> nothing behind. See coord #0096.

Where a collision had already skipped one of ours, the object genuinely does not exist and the replay
**creates it**. That is the fix, not a side effect: if you have been missing a Themia table, this is the
deploy that restores it.

**Give the container a health check with a start period longer than your migrations.**

Not specific to this version, and not optional if you deploy with rolling updates. Themia migrates during
service registration, so a migration that fails is a process that never starts — and an orchestrator with
no health check has no way to know the new container is sick, so it retires the last healthy one anyway.
That is what turned a revert into an outage on coord #0085: two failures, not one.

Declare it in the Dockerfile so it beats a platform-generated default. The `aspnet` runtime image has no
`curl`, but bash and `/dev/tcp` are there (propertiezy PR #116, on Coolify):

```dockerfile
HEALTHCHECK --interval=15s --timeout=5s --start-period=40s --retries=3 \
  CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080; printf "GET /health HTTP/1.0\r\n\r\n" >&3; grep -q " 200 " <&3'
```

`--start-period` must exceed your slowest migration run, or the probe kills a container that is migrating
correctly.

**What you should do:**

- Nothing, for the upgrade itself. There is no configuration and no opt-out — a consumer choosing the
  table name would be the same coordination problem one level up.
- **Leave your existing `VersionInfo` rows alone.** They are harmless and deleting them makes the
  upgrade irreversible. Themia no longer reads them.
- Consider a reflection guard in your own suite, which catches a future collision at bump time — the
  only window in which anything can still be renumbered:

```csharp
var ours   = VersionsIn(typeof(MigrationAssemblyMarker).Assembly);
var theirs = VersionsIn(typeof(SomeThemiaMigration).Assembly);
Assert.Empty(ours.Keys.Intersect(theirs.Keys));
```

**A backfill was considered and rejected.** Copying Themia's known version numbers out of `VersionInfo`
into the new table would be cheaper, and it would have cemented exactly the bug this fixes: in the
reported production state the row exists while the table does not, so a backfill marks a skipped
migration as applied and the missing table never comes back.

**Version numbers Themia owns**, so you can check them against your own:

| Package | Versions |
|---|---|
| `Themia.Exceptional` | 202606060001, 202606220001 |
| `Themia.Scheduling` | 202606120001, 202606130001 |
| `Themia.Modules.Identity` | 202606140001, 202606150001, 202606160001, 202606160002, 202606160003, 202608050001 |
| `Themia.Modules.Storage` | 202606170001, 202607150001 |
| `Themia.Modules.Notifications` | 202606220001, 202607310002 |
| `Themia.Modules.Export` | 202606270001 |
| `Themia.Modules.Pdf` | 202607070001 |
| `Themia.AspNetCore.DataProtection` | 202607260001 |
| `Themia.Modules.Messaging` | 202607310001 |
| `Themia.Challenges` | 202608040001 |

## 0.14.0

### `IUserService` gained two members

**What changed:** `IUserService` gained `SetEmailAsync` and `ConfirmEmailAsync`.

**Why:** email verification could not be completed through the public surface at all — `EmailConfirmed`
was writable only as an argument to `CreateExternalUserAsync`, and consuming a `TokenPurpose.EmailConfirm`
token invalidates the token while writing nothing to the user. A consumer shipped an endpoint that
answered "Email confirmed successfully" while the flag stayed false forever (coord #0060).

`SetEmailAsync` was not requested and ships anyway: since 0.12.2 a **confirmed email is a login
identifier**, and with no service method to change an address an adopter changes it by writing the entity
directly — which leaves `EmailConfirmed` true across the change, so editing a profile to another user's
address inherits their confirmed status. It always clears confirmation, like `SetPhoneNumberAsync`.

**How to upgrade:**

- **If you resolve `IUserService` from DI, nothing changes.** `UserService` implements both.
- **If you implement `IUserService` yourself — including test doubles and decorators — you must add both
  members.** This is a compile error (CS0535), not a silent break. Themia's own three test doubles broke
  on this change, so a fake in your suite very likely will too.
- **If you already flip `EmailConfirmed` by writing the `User` entity directly, replace that with
  `ConfirmEmailAsync`**, and replace any direct email write with `SetEmailAsync` — a hand-rolled email
  change that leaves `EmailConfirmed` set is the takeover path described above.

## 0.13.0

### `Themia.Modules.Identity` splits into engine packages

**What changed:** the identity store's engine-specific pieces move into
`Themia.Modules.Identity.Dapper` and `Themia.Modules.Identity.EFCore`. The core keeps every service and
carries no data peer, no database driver and no migration runner.

**Why:** the core depended on **both** `Themia.Framework.Data.Dapper` and `Themia.Framework.Data.EFCore`,
so every adopter shipped an engine they do not use — and an application with no EF Core at all could not
adopt Identity without acquiring one (coord #0058).

**How to upgrade — pick exactly one engine package:**

```xml
<PackageVersion Include="Themia.Modules.Identity" Version="0.13.0" />
<PackageVersion Include="Themia.Modules.Identity.Dapper" Version="0.13.0" />   <!-- or .EFCore -->
```

```csharp
  services.AddThemiaDapperPostgres(configuration);   // peer first, unchanged
- services.AddThemiaIdentityServices(o => o.AllowPlatformLogin = true);
+ services.AddThemiaIdentityDapper(o => o.AllowPlatformLogin = true);
```

EF Core adopters call `AddThemiaIdentityEFCore` instead, and continue to call `ApplyThemiaIdentity` from
`OnModelCreating` — the type name and namespace are unchanged, only the package that delivers it.

**`AddThemiaIdentityServices` is now a compile error**, renamed to `AddThemiaIdentityCore`. It used to scan
the service collection for an `EntityMappingRegistry` and contribute the identity mappings to whatever it
found. That inferred the Dapper path rather than being told it, and inferred wrong — silently — whenever
the two registrations ran in the other order: no exception, no log, identity mappings simply never applied,
until a query came back against unqualified `users` instead of `identity.users`.

Leaving the old name callable would have been worse than removing it. Its signature is unchanged, so an
existing Dapper bootstrap — even one that already calls the peer first, in the correct order — would have
recompiled with zero errors and zero warnings and then lost the `identity.` qualification: an auth outage
on first login, with nothing pointing at the upgrade. `[Obsolete(error: true)]` puts the failure at build
time and names the replacement in the message. `AddThemiaIdentityCore` still registers the engine-agnostic
services; call it directly only if you are supplying your own `IRepository` implementations.

**If you use the module:** `new IdentityModule(MigrationEngine.Postgres)` becomes
`new IdentityDapperModule(MigrationEngine.Postgres)` or `new IdentityEFCoreModule(...)`. The
`MigrationEngine` argument is the *database* and is orthogonal to the peer — it stays. **The rename is not
the whole change for this path — two more things move:**

- **⚠ Configure the module AFTER the Dapper peer registration.** `IdentityDapperModule.ConfigureServices`
  contributes the identity mappings and now *throws* when the registry does not exist yet, so a host whose
  module loop runs before `AddThemiaDapperPostgres(configuration)` fails to start. `IdentityModule`
  tolerated either order — wrongly, by leaving the tables unmapped — so a host that happened to be in the
  bad order was working by accident and will now stop at boot with the ordering named. Move the peer
  registration above the module loop.
- **⚠ The module identifier changed, not just the type.** `ModuleDescriptor.Name` goes from
  `"Themia.Identity"` to `"Themia.Identity.Dapper"` / `"Themia.Identity.EFCore"`. That string is the key
  `ModuleDescriptor.Dependencies` resolves against, and hosts commonly key module enablement off it too —
  a `modules` table row, a `Modules:Themia.Identity:Enabled` config entry. A stored `"Themia.Identity"`
  matches nothing after the upgrade, so the module reads as disabled, `ConfigureServices` never runs, and
  every authenticated request fails on an unresolved `IUserService`. Update the stored keys with the type.

**EF Core: the model check now runs at startup.** `AddThemiaIdentityEFCore` registers a hosted service that
verifies the resolved `ThemiaDbContext` actually maps `User` to `identity.users`. If you forgot
`modelBuilder.ApplyThemiaIdentity()`, or applied it to a different context than the one passed to
`AddThemiaDataRepositories<TContext>`, the host now fails to start with that sentence instead of succeeding
into a first user operation that queries a table EF Core has never heard of.

**The core applies no schema on its own.** It carries the FluentMigrator migration classes but no runner —
running them needs a driver for every engine, and the core stays driver-free. Both engine modules run them
on startup. If you reference only the core, pass
`Themia.Modules.Identity.Migrations.IdentityMigrations.Assembly` to a runner of your own.

**No compatibility shim ships** for the two moved members. Both consumers confirmed zero call sites, and a
forwarding type nobody uses is a spare compatibility surface — it lets a caller keep an old assumption
compiling, which is the failure mode `NotificationResult.Success()` demonstrated in 0.12.0.

### Dapper mapping contribution is one mechanism across all modules

**What changed:** `Themia.Framework.Data.Dapper` gains `ContributeDapperMappings` /
`RequireDapperMappings`, and Identity, Storage, Notifications and Messaging all use them. Two behaviours
change for adopters:

- **`AddThemiaStorage` and `AddThemiaNotificationsModule` now throw** when a Dapper peer is registered but
  its `EntityMappingRegistry` is not. They used to return quietly, which is never a legitimate state — it
  means the module was registered before the peer, and the tables stay unmapped until a query fails.
- **`AddThemiaDapperCore` called twice no longer registers two registries.** The second instance won
  resolution while every mapping the modules had contributed sat on the first, so every module-mapped table
  silently fell back to its convention name.

**Why:** four modules had hand-rolled the same service-collection scan and the copies drifted into three
different behaviours for one adopter mistake. Registering the peer after the modules produced a hard
failure from Identity and silently unmapped `storage`/`notifications` tables in the same startup.

**How to upgrade:** if your app starts and nothing throws, nothing to do. If one of these now throws, move
`AddThemiaDapper{Postgres|MySql|SqlServer}(configuration)` above the module registrations — the exception
names the method to move. A genuine EF Core adopter (no registry, no `IDapperConnectionContext`) is
unaffected.

## 0.12.2

### `Themia.Modules.Identity`: multi-identifier login, and a phone number that finally works

**What changed:**

- `IAuthenticationFlow.LoginAsync(string userName, …)` is now `LoginAsync(string identifier, …)` and
  accepts a username, a **confirmed** email, or a **confirmed** phone number.
- `LoginFailureReason` gained `AmbiguousIdentifier`.
- `IUserService` gained `FindByPhoneAsync`, `SetPhoneNumberAsync` and `ConfirmPhoneNumberAsync`.
- `UserService`'s constructor gained an `IPhoneNumberNormalizer` parameter.
- New migration `202608050001` adds `identity.users.normalized_phone_number` and two filtered unique
  indexes.

**Why:** the login path resolved by username only, so a user typing their email got a 401 that could not
be told apart from a wrong password — the production incident behind coord #0054. Underneath it,
`PhoneNumber` had shipped with no normalized form, no uniqueness, no index and nothing that ever wrote
it: storable and unusable.

**How to upgrade:**

- **Positional callers of `LoginAsync` need no change.** Only a named argument (`userName:`) breaks.
- **Handle `LoginFailureReason.AmbiguousIdentifier`** if you `switch` exhaustively. It means one string
  matched two different users, so somebody cannot log in and two accounts overlap in a way per-column
  uniqueness cannot prevent — worth alerting on. Do not surface it to the caller; that would confirm a
  second account holds that string.
- **If you implement `IUserService`**, implement the three new members. If you construct `UserService`
  directly, pass an `IPhoneNumberNormalizer` — `FormattingOnlyPhoneNumberNormalizer` is the default and
  `AddThemiaIdentity` registers it with `TryAdd`.
- **Nothing changes for username-only logins.** Email and phone match only when confirmed, and no
  existing row has a normalized phone number until you set one.

**⚠ THE MIGRATION FAILS IF TWO USERS ALREADY SHARE A PHONE NUMBER.** That is deliberate — creating the
unique index is the first moment the database can tell you two accounts claim one number, and permitting
it would leave exactly the ambiguity that makes phone login unsafe. Find them first:

```sql
-- per tenant
SELECT tenant_id, phone_number, COUNT(*) FROM identity.users
WHERE phone_number IS NOT NULL AND tenant_id IS NOT NULL
GROUP BY tenant_id, phone_number HAVING COUNT(*) > 1;

-- platform scope
SELECT phone_number, COUNT(*) FROM identity.users
WHERE phone_number IS NOT NULL AND tenant_id IS NULL
GROUP BY phone_number HAVING COUNT(*) > 1;
```

Note this checks the raw column; the index is built on the *normalized* form, so two rows that differ
only in formatting will collide even though this query says they are distinct.

**Existing phone numbers are deliberately not backfilled.** They keep a null normalized form and are not
login identifiers until re-set through `SetPhoneNumberAsync`. Normalizing them in the migration is
impossible — the rule lives in your `IPhoneNumberNormalizer` and cannot be reached from there — and
applying some other rule would write values the running application disagrees with: a row findable by the
index but not by the code. They were unusable before this migration anyway.

## 0.12.1

### `IChallengeDialect`: five statements became methods taking a shape

**What changed:** `SelectLiveByScopeSql`, `SelectMostRecentByScopeSql` and `InvalidateLiveForScopeSql`
are now methods taking a `ChallengeTenancy`; `IncrementWindowSql` and `DecrementWindowSql` are methods
taking a `RateWindowBucket`. Two new public enums come with them.

**Why:** each statement used to compare nullable columns with a null-safe form so that one SQL text
covered both a bound parameter and a `NULL` one. Every such form — PostgreSQL's `IS NOT DISTINCT FROM`,
MySQL's `<=>`, SQL Server's `(a = b OR (a IS NULL AND b IS NULL))` — is non-sargable, so none of the
indexes the schema creates could be seeked. On PostgreSQL 16 over 200 000 rows the increment `UPDATE`
that `IssueAsync` runs two or three times per call was a sequential scan at 16.2 ms; the shape-specific
predicate is an index scan at 0.042 ms. The OR-guard does not recover it even with literals, so the SQL
text itself had to change.

**How to upgrade:**

- **If you only reference the shipped engine packages** (`Themia.Challenges.PostgreSql` / `.MySql` /
  `.SqlServer`) — nothing to do. `IChallengeService` is unchanged.
- **If you implement `IChallengeDialect` yourself** — convert those five members from properties to
  methods and emit a shape-specific predicate for each case:

  ```csharp
  // before
  public string DecrementWindowSql => """
      UPDATE challenge_rate_windows SET count = GREATEST(count - 1, 0)
      WHERE tenant_id IS NOT DISTINCT FROM @TenantId AND "key" = @Key
        AND purpose IS NOT DISTINCT FROM @Purpose AND window_start = @WindowStart;
      """;

  // after
  public string DecrementWindowSql(RateWindowBucket bucket)
  {
      var (tenant, purpose) = bucket switch
      {
          RateWindowBucket.TenantAndPurpose => ("tenant_id = @TenantId", "purpose = @Purpose"),
          RateWindowBucket.TenantAllPurposes => ("tenant_id = @TenantId", "purpose IS NULL"),
          RateWindowBucket.PlatformAndPurpose => ("tenant_id IS NULL", "purpose = @Purpose"),
          RateWindowBucket.PlatformAllPurposes => ("tenant_id IS NULL", "purpose IS NULL"),
          _ => throw new ArgumentOutOfRangeException(nameof(bucket)),
      };

      return $"""
          UPDATE challenge_rate_windows SET count = GREATEST(count - 1, 0)
          WHERE {tenant} AND "key" = @Key AND {purpose} AND window_start = @WindowStart;
          """;
  }
  ```

  **A shape that means `NULL` must say `IS NULL` and must never compare the column to its parameter.**
  `column = @Param` against a `NULL` parameter matches zero rows in silence — no error, every
  platform-level challenge and every per-key ceiling row simply invisible, and the per-key ceiling is
  what bounds an SMS bill. `Themia.Challenges.Tests.ChallengeDialectContractTests` enforces both halves
  of that if you run it against your dialect.

### `Themia.Challenges`: `VerifyAsync` is now rate-limited

**What changed:** a new `ChallengeOptions.VerifyWindow` (default 20 per 15 minutes) bounds verification
attempts per key. A refused call returns the new `ChallengeVerifyOutcome.RateLimited`.

**Why:** `MaxAttempts` lives on a challenge row, so it bounded nothing when no challenge was live —
verification traffic against a key with nothing outstanding was unbounded and uncounted.

**How to upgrade:**

- **Handle the new outcome.** If you `switch` exhaustively over `ChallengeVerifyOutcome`, the compiler
  will tell you where. Treat it as a failure the caller should retry later; on an anonymous endpoint it
  must be as indistinguishable from the other failures as they are from each other.
- **Tune it if 20 per 15 minutes is wrong for you.** It cannot be disabled, only tuned — an off switch
  is how a rate limit ships disabled by accident.
- A rate-limited call does **not** count against `MaxAttempts`, so it cannot be used to burn someone
  else's live challenge.

## 0.12.0

### MariaDB is no longer a supported engine

**What changed:** the package descriptions, XML docs and migration error messages that said
"MySQL/MariaDB" now say MySQL. `README.md` and `docs/themia-architecture-overview.md` state the
supported set as SQL Server, **MySQL 8.0.13+**, and PostgreSQL. No code path changed, and nothing
changes for MySQL adopters.

**Why:** the claim was never true for every package that carried it. The MySQL leg of the shared schema
uses **functional key parts** (`CREATE UNIQUE INDEX ... ((expr))`, MySQL 8.0.13+) to emulate the
partial and filtered unique indexes PostgreSQL and SQL Server have natively — see
`Themia.Modules.Pdf.Migrations.PdfTemplateSchemaMigration` and
`Themia.Challenges.Migrations.ChallengeSchemaMigration`. MariaDB has no equivalent syntax at any
version, so those migrations fail to parse and the module cannot install. The claim was inherited
across specs and had never been tested on any package carrying such an index; the only package with
real MariaDB coverage is `Themia.Data.Migrations`, whose `mariadb:11` advisory-lock test still runs and
whose lock semantics stay deliberately portable to it.

**How to upgrade:**

- **On MySQL 8.0.13 or newer** — nothing to do. This is a documentation correction, not a behaviour
  change.
- **On MySQL older than 8.0.13** — `Themia.Modules.Pdf` and `Themia.Challenges` will fail at migration
  time. Upgrade the server; there is no supported workaround.
- **On MariaDB** — Themia does not install. `Themia.Data.Migrations` alone still works, but any module
  whose schema uses a functional index does not. Migrate to MySQL 8.0.13+ or PostgreSQL. If MariaDB
  support matters to you, file a coord request: closing the gap means replacing every functional index
  with a persisted generated column plus an index on it, across every module that uses one, and that
  work is deferred until an adopter actually needs it.

### `Themia.Notifications`: the logger stubs no longer report success

**What changed:** `LoggerEmailSender` and `LoggerSmsSender` returned `NotificationResult.Success()`
without sending anything. They now return `NotificationResult.NoProviderConfigured(reason)` and log at
`Warning` instead of `Information`.

`NotificationResult` gained a `NotificationOutcome Outcome` property with three states — `Sent`,
`Failed`, `NotConfigured`. `Succeeded` is now computed (`Outcome == Sent`) and `NotConfigured` is a
convenience for `Outcome == NotConfigured`. Existing `if (result.Succeeded)` code keeps compiling and
keeps meaning the same thing.

**Why:** `AddThemiaNotifications()` registers those stubs with `TryAdd` so the DI graph always resolves.
That is deliberate and stays. But combined with a success result it meant a host that never configured a
real provider saw every send succeed while nothing was delivered, with no signal anywhere — and a
caller's retry or audit logic recorded deliveries that never happened. "I deliberately did not send
this" and "I sent this" must not be the same value.

**Who is affected:** any host that runs on the stub for a channel — which includes running deliberately
without SMTP, a supported and normal state. Both known consumers do this: ezy-assets falls back to the
stub when `Email:Smtp:Host` is unset, and propertiezy documents an unset `Smtp:Host` as "a normal,
supported state".

**How to upgrade.** Anywhere you treat a non-success result as a failure, separate "not configured"
from "the provider rejected it":

```csharp
// before — an unconfigured channel looked like a successful send
var result = await emailSender.SendAsync(message, ct);
if (!result.Succeeded)
{
    logger.LogError("Email delivery failed: {Error}", result.Error);
    return Problem("Could not send the email.");
}

// after — an intentionally-disabled channel is not an error
var result = await emailSender.SendAsync(message, ct);
if (result.NotConfigured)
{
    // Nothing was sent, and that was the configuration's intent.
    // Fall back to whatever you did before (log the invite link, skip the notification, ...).
    logger.LogInformation("Email delivery is not configured; skipping.");
}
else if (!result.Succeeded)
{
    logger.LogError("Email delivery failed: {Error}", result.Error);
    return Problem("Could not send the email.");
}
```

If you previously relied on `Succeeded == true` from the stub to mean "did I finish handling this",
the control-flow equivalent is `result.Succeeded || result.NotConfigured`.

> **Do not apply that substitution to anything that records or reports delivery.** Writing
> `if (result.Succeeded || result.NotConfigured) await audit.RecordDeliveredAsync(...)` produces a
> "delivered" audit row for a message that was never sent — which is the exact defect this change
> removes, restored under a new spelling. The equivalence is safe for "have I finished with this
> message", and wrong for "was this message delivered".

**If you use `Themia.Modules.Notifications` instead of calling a sender directly, you have nothing to
change — but read this.** `INotificationDispatcher.DispatchAsync` enqueues an outbox row and never hands
you a `NotificationResult`; the result is interpreted inside `NotificationOutboxDispatcher`, which is
framework code. That mapping is updated in this release: a `NotConfigured` result now dead-letters the
row on its **first** attempt rather than being treated as a retryable failure.

That matters because the naive mapping was genuinely wrong. `NotConfigured` reached
`DispatchResult.Transient`, so on a host with no configured provider every notification was retried to
the attempt cap (5 by default) and *then* dead-lettered — messages that previously completed as `Sent`
were lost, ten `Warning` lines were written per message, and with `PurgeEnabled` defaulting to `false`
the dead rows accumulated indefinitely.

Retrying cannot help here: configuration does not change between backoff attempts. Failing on the first
attempt puts the reason in `last_error` immediately, where an operator can see it. **If you run a host
deliberately without a provider and do not want dead rows, either disable the outbox for that channel or
configure a sender** — a `Dead` row is now the honest record of a message that was never sent.

**If you would rather fail fast at startup:** the framework does not currently expose a way to detect a
stub registration (`LoggerEmailSender` and `LoggerSmsSender` are `internal`). The supported approach is
to assert your own configuration — check that `Smtp:Host` (or your provider's equivalent) is set in the
environments where delivery is required, and fail startup yourself. If you want the framework to refuse
a stub outside `Development`, say so on coord #0057 and it can be added.

## 0.11.0

### `Themia.Modules.Notifications`: outbox drain plumbing moved into `Themia.Messaging`

**What changed:** two breaking changes landed together as the shared outbox/inbox core
(`Themia.Messaging`) was extracted so `Themia.Modules.Messaging` could reuse it:

1. `DrainSignal` moved from `Themia.Modules.Notifications.Outbox.DrainSignal` (non-generic) to
   `Themia.Messaging.Outbox.DrainSignal<TRow>` (generic). Both the namespace and the generic parameter
   changed, so no `TypeForwardedTo` can bridge the two.
2. Four `INotificationsSqlDialect` members — `ClaimAsync`, `CompleteAsync`, `CreateConnection`,
   `FailAsync` — moved off `INotificationsSqlDialect` itself onto the shared
   `Themia.Messaging.Outbox.IOutboxDialect<TRow>` base interface it now extends.

**Why:** `Themia.Modules.Messaging`'s outbox needed the identical claim/lease/backoff drain loop
Notifications already had; extracting it into a neutral, row-shape-generic `Themia.Messaging` core lets
both modules share one implementation instead of forking it.

**How to upgrade:**

- **No action** if you only consume Notifications through `AddThemiaNotificationsModule(...)` and its
  documented services (`IOutboxStore`, `INotificationDispatcher`, etc.) — the drain loop's behavior is
  unchanged; only its internal plumbing moved.
- **If you referenced `Themia.Modules.Notifications.Outbox.DrainSignal` directly** (e.g. to call
  `Signal()` after your own write): change the type to
  `Themia.Messaging.Outbox.DrainSignal<Themia.Modules.Notifications.Outbox.ClaimedOutboxRow>` and update
  the `using`.
- **If you implemented `INotificationsSqlDialect` directly** (a custom engine dialect): the four moved
  members now satisfy `IOutboxDialect<ClaimedOutboxRow>` instead of being declared directly on
  `INotificationsSqlDialect` — method signatures are unchanged, only where they're declared, so no
  implementation code changes.

## 0.8.x → 0.9.0

**Breaking: `IStorageProvider.GetPublicUrl(string key)`.** Only affects code that implements
`IStorageProvider` directly — the built-in Local and S3/R2 providers already do. Consumers of
`ITenantStorage` need no change.

If you implement `IStorageProvider`, add:

```csharp
public Uri GetPublicUrl(string key) =>
    throw new InvalidOperationException("This backend has no public container.");
```

**Optional:** to serve public media, configure a public container —
`PublicRootPath` + `PublicBaseUrl` (Local) or `PublicBucketName` + `PublicBaseUrl` (S3/R2) — and write with
`new StoragePutOptions(contentType, Visibility: StorageVisibility.Public)`. A relative `PublicBaseUrl` throws
at startup. **Visibility cannot be changed after a write**; delete and re-upload to move an object.

**Schema:** `storage_objects.visibility` is added by `StorageVisibilityMigration` (FluentMigrator, applied on
boot). Every existing row defaults to `Private`, which is correct: private keys are unchanged and no blob moves.

## 0.6.7

### `OidcExternalAuthProvider` and `ExternalAuthenticationFlow` are now `internal`

**What changed:** the two concrete external-auth implementations in
`Themia.Modules.Identity.ExternalAuth.AspNetCore` — `OidcExternalAuthProvider` and
`ExternalAuthenticationFlow` — changed from `public` to `internal`. They are still registered and used
exactly as before; only direct references to the concrete types break.

**Why:** both are pure DI implementations behind `IExternalAuthProvider` and `IExternalAuthenticationFlow`.
Consumers register them through `AddThemiaExternalAuth()` and resolve the interfaces, so the concrete types
were never part of the intended surface. They were briefly public in 0.6.6 (their first release); narrowing
them now — before any consumer depends on them — keeps the package surface to the interfaces.

**How to upgrade:**

- **No action** for normal use — `AddThemiaExternalAuth()`, the builder, the endpoints, and the
  `IExternalAuthProvider` / `IExternalAuthenticationFlow` abstractions are unchanged.
- **If you referenced `OidcExternalAuthProvider` or `ExternalAuthenticationFlow` directly** (only possible
  on 0.6.6), depend on the interface instead: resolve `IExternalAuthProvider` / `IExternalAuthenticationFlow`
  from DI, or register a provider via the `AddThemiaExternalAuth().AddOidc(...)/.AddProvider(...)` builder.

## 0.6.6

### External-auth + JWT-issuance types extracted into two new packages

**What changed:** the external-OAuth/OIDC and JWT access-token types moved out of
`Themia.Modules.Identity.AspNetCore` into two new packages — `Themia.Modules.Identity.Tokens.AspNetCore`
(JWT issuance) and `Themia.Modules.Identity.ExternalAuth.AspNetCore` (external login) — each depending only
on `Themia.Modules.Identity.Abstractions`. The `AuthResponse` response record moved down to the
Abstractions package. All affected public types changed namespace:

| Old (`Themia.Modules.Identity.AspNetCore.*`)        | New                                                            |
| --------------------------------------------------- | ------------------------------------------------------------- |
| `…Tokens.*` (e.g. `AccessTokenService`)             | `Themia.Modules.Identity.Tokens.AspNetCore.*`                 |
| `…Signing.*`                                        | `Themia.Modules.Identity.Tokens.AspNetCore.*`                 |
| `…Options.JwtOptions`                               | `Themia.Modules.Identity.Tokens.AspNetCore.*`                 |
| `…Authentication.AuthTokenIssuer`                   | `Themia.Modules.Identity.Tokens.AspNetCore.*`                 |
| `…External.*` (e.g. `OidcExternalAuthProvider`)     | `Themia.Modules.Identity.ExternalAuth.AspNetCore.*`           |
| `…Endpoints.*` (external endpoints)                 | `Themia.Modules.Identity.ExternalAuth.AspNetCore.*`           |
| `…Options.ExternalAuthOptions`                      | `Themia.Modules.Identity.ExternalAuth.AspNetCore.*`           |
| `…DependencyInjection.ExternalAuth*`                | `Themia.Modules.Identity.ExternalAuth.AspNetCore.*`           |
| `…Endpoints.AuthResponse`                           | `Themia.Modules.Identity.Abstractions.Authentication.AuthResponse` |

**Why:** to let an adopter consume JWT issuance and/or external login without taking a dependency on the
full Identity user-store stack — external login in particular now works over a bring-your-own
`IExternalLoginService` with no `IUserService`.

**How to upgrade:**

- **Bundled consumers** (you already reference `Themia.Modules.Identity.AspNetCore`) — **update `using`
  directives only.** That package re-references both new packages, so every moved type is still available
  at runtime; only the namespaces changed. **One exception if you use external login:** the external-auth
  flow is no longer auto-registered by `AddThemiaIdentityAspNetCore` — you must add `AddThemiaExternalAuth()`
  yourself (it was previously wired implicitly). If you map `MapIdentityExternalAuthEndpoints` without it,
  the endpoint resolves no `IExternalAuthenticationFlow` and fails on the first request rather than at
  startup, so also call `ValidateThemiaExternalAuth()` during startup to fail-fast on a missing seam.
- **Bring-your-own (BYO) adoption** — reference the new package(s) directly and:
  - call `AddThemiaIdentityTokens` (Tokens) and/or `AddThemiaExternalAuth` (ExternalAuth);
  - register `IExternalLoginService`, `IRefreshTokenService`, and `IClaimsPrincipalFactory`;
    `IAccessTokenService` is defaulted by the Tokens package (override only if you need custom issuance);
  - or use the provider/registry directly to obtain a validated `ExternalIdentity`;
  - call `ValidateThemiaExternalAuth()` at startup to fail-fast on a missing external-only seam.

### Microsoft.IdentityModel.* bumped to 8.19.1 (whole family, pinned as a unit)

**What changed:** the `Microsoft.IdentityModel.*` family — `Protocols`, `Protocols.OpenIdConnect`,
`Tokens`, `JsonWebTokens`, `Logging`, and `System.IdentityModel.Tokens.Jwt` — moved from 8.0.1 to
**8.19.1**, and `OidcExternalAuthProvider`'s key-rotation recovery was reworked for the new behavior.

**Why:** the family must be version-consistent, and `JwtBearer 10.0.9` only pulls 8.0.1 transitively, so
Themia pins the family explicitly to override it. IdentityModel 8.x also **rate-limits
`ConfigurationManager.RequestRefresh()`** (a refresh-flooding guard); the old "force-refresh and retry in
the same request" became a no-op until the refresh interval elapsed, so a token signed by a freshly
rotated IdP key failed to validate. The provider now does a **direct one-shot metadata/JWKS fetch** on a
rotation signature-failure (bypassing the cooldown) and retries once — rotation still recovers within the
same request. (That path is only reachable after a successful authorization-code exchange, so it is not an
unauthenticated refresh vector.)

**How to upgrade:**

- **No action** for normal use — external-login behavior is unchanged; rotation recovery still works.
- **If you reference `Microsoft.IdentityModel.*` directly** in your own project, align to **8.19.1** (bump
  the whole family together — a split version breaks token validation). Dependabot now groups them
  (`identitymodel`); review such bumps against your ASP.NET Core / `JwtBearer` version.

## 0.6.4

### Upgrade straight to 0.6.4 — do not use 0.6.3

**What changed:** the packages published as **0.6.3 are incomplete** and should be skipped. A
release-pipeline race published 0.6.3 from its original commit *before* two fixes (below) merged,
then the corrected release runs self-skipped because the `v0.6.3` tag already existed. 0.6.4 is
0.6.3 *as intended*.

**Why:** the 0.6.3 publish job waited in the `nuget` environment approval gate while
`Themia.Modules.Notifications` follow-ups merged to `main`; when it was approved it built the stale
tagged commit, and the later push-triggered runs hit the "tag already exists → skip" guard. NuGet
versions are immutable, so the fix is a new version, not a re-publish.

**How to upgrade:**

- If you installed any `Themia.*` **0.6.3** package, bump to **0.6.4** (same API surface; no code
  changes). 0.6.3 is recommended for unlisting on nuget.org.
- Nothing else is required for the Notifications API itself — 0.6.4 only adds the MySQL deadlock fix
  and the FluentMigrator bump described next.

### FluentMigrator 7.2.0 → 8.0.1

**What changed:** the `FluentMigrator` core and the `FluentMigrator.Runner.Postgres` /
`FluentMigrator.Runner.MySql` / `FluentMigrator.Runner.SqlServer` packages moved to **8.0.1** (a major
version).

**Why:** stay current with the migration engine; the split per-runner Dependabot PRs could never land
the shared-version bump on their own (each moved the same `FluentMigrator` coordinate and conflicted),
so the four packages are bumped together. Validated against every FluentMigrator-backed integration
suite (Data.Migrations, Scheduling, Exceptional, Notifications) on PostgreSQL/MySQL/SQL Server.

**How to upgrade:**

- **No action** if you run migrations through Themia (`ThemiaMigrations.Run(...)`,
  `NotificationsModule.InitializeAsync`, the Scheduling/Exceptional modules) — the bump is transitive
  and behavior-compatible across the supported engines.
- **Only if you reference the `FluentMigrator*` packages directly** in your own project (e.g.
  hand-authored migrations or a custom runner): align your reference to `8.0.1` and review the
  [FluentMigrator 8.0 release notes](https://github.com/fluentmigrator/fluentmigrator/releases) for
  any of your own usages.

## 0.4.9

### Themia analyzers now run in adopter builds

**What changed:** referencing any `Themia.Framework.Data.*` package now brings the `Themia.Analyzers`
rules into your build: THEMIA103/104 (tenant-isolation gates) and the pre-existing THEMIA101/102 hygiene
rules. They are **Warnings**, not errors.

**Why:** DECISION #6 — tenant isolation should hold by construction. The two gates flag the raw-connection
and `DbSet.Find` bypasses at build time so the safe path is inescapable without an explicit, reviewable
suppression.

**How to upgrade:**

- No action required if you build with warnings as warnings.
- To silence a rule globally, add to `.editorconfig`: `dotnet_diagnostic.THEMIA104.severity = none`
  (or `= error` to enforce it harder), or configure the whole group via
  `dotnet_analyzer_diagnostic.category-Themia.Isolation.severity = …`.
- For a one-off deliberate bypass, suppress at the call site with a justification:
  `#pragma warning disable THEMIA103` or `[SuppressMessage("Themia.Isolation", "THEMIA103", Justification = "…")]`.
- The guarded alternatives are `ITenantQueryFactory.For<T>()` (Dapper) and `DbContext.FindAsync<T>()` /
  `IReadRepository.GetByIdAsync()` (EF).

## 0.4.8

### Scheduling module now owns a persistent Quartz scheduler by default

**What changed:** `Themia.Modules.Scheduling` registers and starts a persistent AdoJobStore scheduler (the
`qrtz_*` tables in a `quartz` schema; System.Text.Json serializer; `UseProperties = true`). Previously the host
supplied the `IScheduler`.

**Why:** scheduled jobs must survive restarts; FluentMigrator owns the `qrtz_*` schema (DECISION #6).

**How to upgrade:**

- Ensure an EF provider is registered (`AddThemiaPostgres`/`AddThemiaSqlServer`) and call the module's
  `InitializeAsync` **before** running the host — the `qrtz_*` tables must exist before the scheduler starts.
- JobDataMap is stored as string key-values (`UseProperties = true`) — job data must be string-serializable.
- To keep managing your own scheduler, set `SchedulingModuleOptions.UsePersistentStore = false`; the module then
  registers no scheduler and the dashboard resolves your host-supplied `IScheduler` as before.
- The scheduler uses the `Default` connection (process-wide, never tenant-routed). SQL Server + PostgreSQL only.

## 0.4.7

### Scheduling module: schema via FluentMigrator + requires an EF provider

**What changed:** `Themia.Modules.Scheduling` applies its schema with FluentMigrator at `InitializeAsync`
(through `Themia.Data.Migrations`) instead of EF Core migrations, and is now provider-agnostic over
PostgreSQL and SQL Server. It resolves the active `IDatabaseProvider` for both the EF provider and the
migration engine.

**Why:** FluentMigrator is the single schema authority (DECISION #6); the module is no longer PostgreSQL-only.

**How to upgrade:**

- Ensure an EF provider is registered before the module initializes — `AddThemiaPostgres<…>(…)` or
  `AddThemiaSqlServer<…>(…)`. Without one, the module throws at startup.
- Stop running `dotnet ef database update` for the scheduling context; the schema is applied automatically
  on startup.
- **Existing PostgreSQL databases:** the FluentMigrator migration is **idempotent** — it skips the
  `scheduling` schema and any `execution_history` / `scheduler_stats` table that already exists, so a database
  carrying the pre-0.4.7 EF-created tables adopts them in place and simply records the FluentMigrator version
  (it does **not** drop or recreate your data). On a fresh database it creates the tables. The table shapes are
  unchanged. (Note: FluentMigrator names the primary-key constraints with its own defaults rather than the EF
  `pk_*` names — cosmetic only; queries are unaffected.)
- SQL Server is now supported.

## 0.4.6

### `AddThemiaExceptionalProvider` takes a `MigrationEngine`

**What changed:** the provider-author extension `AddThemiaExceptionalProvider` (in `Themia.Exceptional`)
replaced its `Action<IMigrationRunnerBuilder> configureRunner` + `string databaseDisplayName` parameters
with a single `Themia.Data.Migrations.MigrationEngine engine`.

**Why:** the FluentMigrator runner moved into the neutral `Themia.Data.Migrations` package so every
neutral core and framework module shares one runner (DECISION #6). The engine enum replaces the
per-call runner-builder callback.

**Who is affected:** only third parties that call `AddThemiaExceptionalProvider` directly to back a
custom dialect. Adopters using `AddThemiaExceptionalPostgres` / `…MySql` / `…SqlServer` are unaffected.

**How to upgrade:**

- Before:
  ```csharp
  services.AddThemiaExceptionalProvider(
      dialect: myDialect,
      configure: opt => opt.ApplicationName = "App",
      configureRunner: rb => rb.AddPostgres(),
      connectionString: connString,
      databaseDisplayName: "PostgreSQL");
  ```
- After:
  ```csharp
  using Themia.Data.Migrations;

  services.AddThemiaExceptionalProvider(
      dialect: myDialect,
      configure: opt => opt.ApplicationName = "App",
      engine: MigrationEngine.Postgres,
      connectionString: connString);
  ```

## 0.4.5

### `AddThemiaPostgres` moved to `Themia.Framework.Data.EFCore.PostgreSql`

**What changed:** the core EF package (`Themia.Framework.Data.EFCore`) is now provider-agnostic.
`PostgresDatabaseProvider` and `AddThemiaPostgres` live in the new
`Themia.Framework.Data.EFCore.PostgreSql` package; core no longer references Npgsql.

**Why:** per-engine provider packages (mirroring the Dapper layer, DECISION #6) — consumers pull
only the engine they use instead of every provider's dependencies.

**How to upgrade:**

- Before:
  ```csharp
  // package: Themia.Framework.Data.EFCore
  using Themia.Framework.Data.EFCore.Extensions;
  services.AddThemiaPostgres<AppDbContext>(configuration);
  ```
- After:
  ```csharp
  // packages: Themia.Framework.Data.EFCore.PostgreSql (core comes transitively)
  using Themia.Framework.Data.EFCore.PostgreSql;
  services.AddThemiaPostgres<AppDbContext>(configuration);
  ```

### `AddThemiaDbContextWithProvider` removed

**What changed:** the string-name provider factory (`AddThemiaDbContextWithProvider(configuration,
"postgres")`) was removed from core.

**Why:** core can no longer construct provider types it does not reference; each provider package
ships its own type-safe entry point.

**How to upgrade:** call the per-engine extension directly — `AddThemiaPostgres<TContext>(…)`
(`Themia.Framework.Data.EFCore.PostgreSql`) or `AddThemiaSqlServer<TContext>(…)`
(`Themia.Framework.Data.EFCore.SqlServer`).

### App-table columns are no longer forced to snake_case

**What changed:** the providers no longer apply `UseSnakeCaseNamingConvention()` to the whole model
by default. Themia's framework columns (`id`, `tenant_id`, `created_at`, `is_deleted`,
`row_version`, …) are now explicitly mapped to snake_case in `ThemiaDbContext` regardless; your own
entities' columns follow the EF provider default (property name as-is — PascalCase on SQL Server).

**Why:** Themia owns the naming of *its* columns (parity with the Dapper layer and one
FluentMigrator schema across engines) but should not dictate the adopter's app-table naming.

**How to upgrade:**

- If your existing PostgreSQL schema has snake_case **app** columns (the previous forced behavior),
  reference `EFCore.NamingConventions` in your app and re-apply the convention via the registration
  delegate:
  ```csharp
  services.AddThemiaPostgres<AppDbContext>(
      configuration,
      configureOptions: o => o.UseSnakeCaseNamingConvention());
  ```
- New apps (and SQL Server apps wanting idiomatic PascalCase) need no change — no global convention
  is applied by default, and the provider packages no longer depend on `EFCore.NamingConventions`.

## Template

````markdown
## x.y.z

### <short title of the breaking change>

**What changed:** …

**Why:** …

**How to upgrade:**

- Before:
  ```csharp
  // old usage
  ```
- After:
  ```csharp
  // new usage
  ```
````

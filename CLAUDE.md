# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Current state

This package **ships**. `Themia.sln` holds every Themia package across
`src/{tooling,framework,neutral,modules}` plus its test projects. Read the current release from `<Version>` in
`Directory.Build.props` (or the top of `CHANGELOG.md` / `git tag --sort=-v:refname`) — it is
deliberately not recorded here, because a number in this file goes stale every release. Read
`docs/themia-architecture-overview.md` first — it is the master document every spec references, and
its §B (module catalog) + "Specs index" carry the per-package status and the release each shipped in.

When implementing, follow the TDD flow the plans use (failing test → implement → pass → commit) and the
superpowers `executing-plans` / `subagent-driven-development` skills they call out.

## What Themia is

Themia is a **.NET 10** application framework — a **framework core** plus a catalog of **pluggable
modules** (`IThemiaModule`), rebranded from the in-repo `zenity`/`zenity-v2` and assembled by
merging four existing codebases (Zenity, ezy-assets, PowerACC, Idevs.Net.CoreLib). Its **neutral**
cross-cutting packages additionally target **.NET 8** (so net8 apps like PowerACC can consume
them); the framework core and modules are net10-only. All packages ship under the `Themia.*` NuGet prefix.

## Architecture (big picture)

Layered, with a strict dependency direction (lower layers never depend on higher ones):

```
Tooling (build-time, netstandard2.0)   Themia.SourceGenerator | Themia.Analyzers | Themia.Generators.Abstractions
Framework core (net10.0)               Themia.Framework (metapackage) | .Core | .Data.Abstractions | .AspNetCore
                                       .Data.EFCore(.PostgreSql/.SqlServer) | .Data.Dapper(.PostgreSql/.MySql/.SqlServer)
                                       .Data.Sequences | Themia.MultiTenancy(.Mediator) | Themia.Mediator
                                       Themia.Caching | Themia.Logging | Themia.Services
Neutral cores (net8.0;net10.0)         Themia.AspNetCore(.DataProtection + 3 engines) | Themia.Quartz | Themia.Scheduling
                                       Themia.Exceptional(3 engines/.AspNetCore) | Themia.Audit(3 engines/.AspNetCore)
                                       Themia.Messaging(3 engines/.Hmac/.Http/.AspNetCore) | Themia.Notifications(.Line) | Themia.Pdf
                                       Themia.Storage(.S3) | Themia.Export(.Excel) | Themia.Geo(.Google) | Themia.AI(.Gemini/.OpenAiCompatible)
                                       Themia.Challenges(3 engines) | Themia.Totp | Themia.WebAuthn | Themia.PromptPay | Themia.Imaging
                                       Themia.Data.Migrations(3 engines) | Themia.Data.Probes | Themia.DependencyInjection
                                       Themia.Logging.Abstractions
                                       Themia.Content(3 engines/.AspNetCore)
Modules (net10.0)                      Themia.Modules.* (Scheduling, Identity(+5), Storage, Notifications(+3 engines),
                                       Pdf, Export, Audit, Messaging) — no .ExceptionLogging/.Geo/.AI, see overview §B
```

Two structural rules drive nearly every design choice:

1. **Framework / app boundary (scope guard).** Only framework + cross-cutting infrastructure
   enters Themia. Business domains (ezy-assets' Billing/CRM/Inventory, PowerACC's accounting) stay
   in their apps. When deciding whether something belongs in Themia, ask "is this cross-cutting
   infra or app domain?" — domain stays out.

2. **Three-layer pattern for cross-cutting concerns:** neutral core (`Themia.X`, no framework
   dependency) → Themia module (`Themia.Modules.X`, `IThemiaModule`, tenant-aware, EF- or Dapper-backed) →
   **[deferred]** Serenity adapter (`Idevs.Net.CoreLib.X`). The neutral core is kept Serenity-free
   to preserve PowerACC reuse, **but PowerACC is never a design driver** — the Serenity adapter is
   built only if/when PowerACC actually migrates (YAGNI).

## Target-framework policy (non-negotiable)

- **Neutral cores + cross-framework `Themia.*`** (`Themia.Quartz`, `Themia.Exceptional.*`,
  `Themia.AspNetCore`) → `net8.0;net10.0`. The **net8 leg is mandatory** — PowerACC (net8) cannot
  reference net10-only packages, and net10-only would kill the reuse option.
- **`Themia.Framework.*` + `Themia.Modules.*`** → `net10.0`.
- **Tooling** (analyzers/source generators) → `netstandard2.0` (Roslyn, build-time).

## Key resolved decisions (don't relitigate)

- **Data layer (UPDATED 2026-06-11 — supersedes the original EF-default / Dapper-read-only-hatch
  decision):** EF Core (`Themia.Framework.Data.EFCore`) and Dapper (`Themia.Framework.Data.Dapper(.*)`)
  are **selectable first-class peers** — an adopter picks one and the whole system runs on it; both
  enforce tenant isolation + audit + soft-delete + UoW over the **same schema**. **Schema/DDL is owned
  by FluentMigrator** (one migration, `IfDatabase(...)` per engine) as the single authority for *both*
  layers — **no module uses `dotnet ef migrations add`.** **Gate on Dapper-as-peer:** tenant-isolation
  parity with EF — the raw-connection escape hatch (`IDapperConnectionContext`) must be made
  conspicuous/reviewable and **analyzer-enforced** (a `Themia.Analyzers` rule flags raw-connection use
  outside the data layer), so isolation holds by construction, not just by convention. The sanctioned
  ad-hoc query path is `ITenantQueryFactory.For<T>()` (pre-seeds the tenant predicate). Full rationale +
  acceptance criteria: DECISION #6 in `docs/themia-architecture-overview.md`.
- **Multi-DB Phase 1:** SQL Server, MySQL **8.0.13+**, PostgreSQL via a dialect strategy +
  per-provider packages. **MariaDB is NOT supported** (UPDATED 2026-08-04 — supersedes the earlier
  "incl. MariaDB"): the MySQL leg of the shared schema uses functional key parts
  (`CREATE UNIQUE INDEX ... ((expr))`) to emulate partial/filtered unique indexes, and MariaDB has no
  equivalent at any version, so `Themia.Modules.Pdf` and `Themia.Challenges` fail at migration time.
  Do not re-add the claim. The one real MariaDB coverage is `Themia.Data.Migrations`' `mariadb:11`
  advisory-lock test — keep it. Full rationale: "Multi-database requirement" in
  `docs/themia-architecture-overview.md`.
- **Exception logging engine** is a custom Dapper store with an `IExceptionalSqlDialect` strategy
  and **one schema across all three engines** — *not* built on StackExchange.Exceptional's store.
- **Typed exceptions + ProblemDetails middleware live in `Themia.AspNetCore`**, NOT in
  `Themia.Exceptional` (capture/persist/dashboard only). Exceptions are **HTTP-agnostic** (no
  `StatusCode` property) — the middleware owns the single type→status map.
- **Sequences / document numbering:** port `ISequenceProvider` into `Themia.Framework.Data`,
  tenant-scoped (`(TenantId, SequenceKey)` PK), table-based (not `CREATE SEQUENCE` — MySQL 8 lacks
  it), keeping the **separate-transaction allocation** semantic (survives outer rollback; gaps OK,
  dups catastrophic).
- **Tooling moves to Themia** as one build-time family, merging Idevs `.Generators`/`.CodeFixes`
  with Zenity's mediator source-gen; rename diagnostic IDs `IDEVSGEN1xx → THEMIA1xx`.

## Build & test (once the solution is scaffolded)

The `Directory.Build.props` set by Task 1 of the plan enforces `Nullable`, `ImplicitUsings`,
`TreatWarningsAsErrors=true`, `GenerateDocumentationFile=true`, and central package management
(`Directory.Packages.props`). Treat warnings as build failures.

```bash
# from Packages/themia/
dotnet build Themia.sln                              # builds all TFMs (net8.0 + net10.0)
dotnet build Themia.sln --no-incremental             # clean build (use to surface RS0016 PublicAPI diagnostics)
dotnet test Themia.sln                               # all tests, all TFMs
dotnet test Themia.sln --filter ProblemDetailsMiddlewareTests   # single test class
dotnet test Themia.sln --filter "FullyQualifiedName~Maps_domain_exception"  # single test
```

Cross-cutting packages track a **PublicAPI** surface (`PublicAPI.Shipped.txt` /
`PublicAPI.Unshipped.txt`); a clean build reports undocumented public members as `RS0016`.

## Conventions specific to this codebase

- Use `System.Text.Json` only — **never introduce `Newtonsoft.Json`**.
- Log via `ILogger<T>` only — no `Console.Error.WriteLine` (a deliberate fix vs. the ezy-assets
  source the code is ported from).
- Avoid double-logging in middleware/pipeline catch clauses — log once per handled exception.
- New cross-cutting code follows: neutral core (no framework dep) first, then the module wrapper —
  not the other way around.
```

## Session memory — capture to ai-brains

This Themia effort is tracked in the **ai-brains vault** (`/Users/sarawut/Obsidian/ai-brains`):

- Design / decision note: `03-Resources/Quartz.NET Dashboards & Porting SilkierQuartz.md`
- Timeline log: `Note Timeline Hub.md`

> [!TIP]
> `ai-brains` and `coord` are accessible directly via **MCP Server tools** (`read_note`, `search_notes`, `list_folder`, `read_moc`, `append_timeline`, `write_session_log`, `upsert_design_note` / `list_requests`, `show_request`, `get_note`, `new_request`, `set_status`, `next_request`, `sync`) connected centrally to Homelab over Tailscale (coord = `http://100.97.42.23:3001/sse`, ai-brains = `:3002/sse`). Changes auto-commit and sync via Git (`klomkling/ai-brains.git`).
>
> **Reading long coord threads:** a well-discussed request's full JSON exceeds the context window. Call `show_request(id, history: "index")` first — one preview line per history entry — then `get_note(id, index)` for any single entry in full. Only use the default `history: "full"` on short threads. Read the WHOLE index before re-asking anything: on #0050 an already-posted answer was missed and re-asked because the thread was grepped narrowly instead of read. Writes (`set_status`, `new_request`) return compact confirmations that include per-field character counts — check them (a malformed filing shows up as `proposed_api=0 chars` with everything crammed into `intent`) instead of re-reading the request.

**What the vault hooks auto-capture** (global `~/.claude/settings.json`) — and *where*:

- `vault-plan-logger` — fires on the **ExitPlanMode** and **TodoWrite** tools → appends to
  `AI/logs/<repo>/<YYYY-MM-DD>-plans.md`.
- `vault-precompact-snapshot` — fires on **PreCompact** → reasoning backstop in `AI/logs/<repo>/`.

These trigger on **those tools/events only — not on "using a superpowers skill".** A superpowers
`writing-plans` / `brainstorming` run that merely `Write`s a doc (no TodoWrite, no Plan Mode) is
**not** captured. And the hooks log to `AI/logs/`, **not** the curated `03-Resources/` note.

**So manually capture to the curated note + timeline** (via `upsert_design_note` and `append_timeline` MCP tools or file edit) for any substantive decision, design change,
or chunk of work that the hook triggers above did **not** record — i.e. ad-hoc reasoning, or
design/doc work done without ExitPlanMode/TodoWrite. Do it before the session ends:

1. Extend the design note (don't duplicate; follow the vault's own `CLAUDE.md` — YAML frontmatter,
   `[[YYYY-MM-DD]]` date link, ≤4 meaningful tags, update the folder MOC).
2. Log the edit in `Note Timeline Hub.md` under today's date heading.
3. Keep it tight: **what changed + why** (the decision/rationale), not a transcript.

Always read `/Users/sarawut/Obsidian/ai-brains/CLAUDE.md` first and obey it when writing there.

## graphify

This project has a knowledge graph at `graphify-out/` with god nodes, community structure, and cross-file relationships.

Rules:
- For codebase questions, first query the graph in `graphify-out/graph.json` when it exists. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts.
- If `graphify-out/wiki/index.md` exists, use it for broad navigation instead of raw source browsing.
- Read `graphify-out/GRAPH_REPORT.md` for broad architecture review.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, fast & free).


# Milestone Status — Morvariz Backend

Single source of truth for milestone state. Status values: `Planned | InProgress | Implemented | Tested | Blocked | Deferred`.
Rule: a capability is `Tested` only after acceptance criteria + related tests + review pass. No fake-done.

## Roadmap overview

| ID | Name | Status | Notes |
|----|------|--------|-------|
| M00 | Repository reconnaissance | Tested | Greenfield confirmed 2026-10-19. This file is the report. |
| M01 | Product/domain discovery | Implemented | Spec reviewed 2026-10-19; no code/tests by design. Report below. |
| M02 | ADRs | Implemented | 20 ADRs (6 Accepted grounded, 14 Proposed) + 9 arch docs + conformance review. Report below. M03 waits for explicit approval. |
| M03 | Foundation | Tested | Solution builds 0/0; 57/57 tests green; decisions recorded. Report below. M04 ready. |
| M04 | Identity & Organization | Tested | 75/75 green incl. 18 new M04 tests; IDOR/revocation/audit proven. Report below. Frontend slice blocked-pending-decision. |
| M05 | CRM & Catalog | Tested | M05CrmCatalogTests + M05ApiTests + E2E crm.spec green 2026-10-21. |
| M06 | Cases & Orders | Tested | M06CaseTests + M06ApiTests + cases/chart/preflight/notes E2E green. |
| M07 | Digital assets | Tested | M07AssetTests + FileStoreTests + files.spec + studio.spec green. |
| M08 | Workflow engine | InProgress | Task lifecycle (Open→InProgress→Blocked→Completed/Cancelled) Tested; workflow definitions NOT built (capability-map C4.1). |
| M09 | Tasks & Meetings | InProgress | Tasks covered under M08 slice (ProductionTests); meetings Missing. |
| M10 | Collaboration & approvals | InProgress | Notes + measurements Tested; versioned designs/approvals Missing. |
| M11 | Production planning | InProgress | Server-filtered queues + ops KPIs Tested; capacity/scheduling Missing. |
| M12 | Quality/Rework/CAPA | Implemented | Inspections + rework loop Tested; versioned checklists/CAPA open. |
| M13 | Inventory/Procurement | Planned | No entities/endpoints/UI (verified 2026-10-21). |
| M14 | Equipment/Maintenance | Planned | No entities/endpoints/UI (verified 2026-10-21). |
| M15 | Finance | Implemented | FIN-1 invoice/payment Tested (FinanceTests 13/13 + Journey E); credit/refund/tax open. |
| M16 | Shipping | Planned | No entities/endpoints/UI (verified 2026-10-21). |
| M17 | Notifications/Communication | Planned | LoggingSender only; no provider (verified 2026-10-21). |
| M18 | Automation | Planned | Outbox/job mechanics only; no business rules. |
| M19 | Reporting | Planned | Live ops KPIs only; historical reports/exports Missing. |
| M20 | AI | Blocked | No provider/config in repo (verified 2026-10-21; never mocked). |
| M21 | SaaS subscription | Planned | — |
| M22 | Integration platform | Planned | — |
| M23 | Security/privacy hardening | Planned | — |
| M24 | Performance/reliability | Planned | — |
| M25 | Release readiness | Planned | — |

> **Correction 2026-10-21:** the M05–M20 rows above were stale since 2026-10-19 (known AUD-001).
> They are now updated to verified reality; the per-milestone report sections below are
> historical records and intentionally left verbatim. Execution-turn labels M06–M20 in
> `docs/roadmap/EXECUTION_CHECKPOINT.md` are sequential work logs, not these roadmap IDs —
> where both cover the same scope it is noted in the checkpoint, not by rewriting history.

---

## M00 Report — Repository reconnaissance (2026-10-19)

### Milestone

- ID/name: M00 / Repository reconnaissance
- status: Tested (recon + baseline + docs; zero code changes by design)
- objective: Inspect real repo state (Git, SDK, solution, projects, deps, configs, migrations, tests, DB), run baseline build/test, record Existing/Missing/Partial/Risk + assumptions + adapted plan. No broad changes.

### Baseline

- branch/Git status: **NOT a git repository** (`git status` → `fatal: not a git repository`). Folder `Dental Lab Management` contains **0 files** (recursive count = 0). No branches, no history, no remotes. Nothing of the user to preserve (folder was empty). No commit performed (policy: explicit approval required).
- SDK: 10.0.402 (roll-forward capable). Also installed: 9.0.315, 10.0.301. Runtimes: ASP.NET Core + .NET 8.0.x / 9.0.x / 10.0.x. Workloads: maui/android/ios/maccatalyst (irrelevant). No `global.json`. TFM **not yet pinned** — decision deferred to M02 (candidates: `net8.0` LTS-battle-tested vs `net10.0` current LTS; SQL 2019 compat must be verified per choice).
- build: N/A — no solution/projects exist. Nothing to build. Zero warnings/errors by vacuity (not claimed as success).
- tests: N/A — no test projects. Counts: pass 0 / fail 0 / skip 0.
- environment limits:
  - OS Windows 10.0.26100 (Win32NT), PowerShell (no `ls -la` semantics — use `Get-ChildItem`).
  - SQL Server 2019 Enterprise RTM 15.0.2000.5 on `localhost` — reachable via Windows Auth (`sqlcmd -S localhost -E`), existing DBs are unrelated (SharePoint, DmsDb, Sazmanyar, …). **No project database created yet.**
  - LocalDB (`MSSQLLocalDB`) present. Docker NOT installed (container-based integration-test strategy must account for this; alternatives: LocalDB/SQL Express instance or dedicated local SQL Server database).
  - `sqlcmd` present; `docker`, `sqlpackage` (not found in PATH check) absent.

### Changes

- files/modules: `README.md` (new), `docs/project/milestone-status.md` (this file, new), `docs/project/assumptions-and-open-questions.md` (new). Docs-only. No `.sln`, no `src/`, no code, no packages, no migrations.
- implemented behavior: none (M00 is inspect-only per Master Prompt §17).
- architecture decisions: none made in M00. Candidates queued for M02 (see assumptions file Q1–Q8).
- migrations: none (no DbContext, no database).

### Verification

- actual commands (all executed, PowerShell):
  - `(Get-ChildItem -Force -Recurse . | Measure-Object).Count` → `0`
  - `git status / rev-parse / branch / log` → `fatal: not a git repository`
  - `dotnet --info` → SDK 10.0.402; SDKs 9.0.315/10.0.301/10.0.402; runtimes 8/9/10
  - `Get-Command sqlcmd,sqlpackage,docker` → only `SQLCMD.EXE` found
  - `Get-Service MSSQL*` → `MSSQLSERVER Running`, `MSSQLFDLauncher Running`
  - `sqlcmd -S localhost -E -Q "SELECT @@VERSION; SELECT name FROM sys.databases;"` → SQL 2019 Enterprise, 13 existing unrelated DBs, connection OK
- pass/fail/skip counts: N/A (no tests exist).
- build result: N/A (no code).
- security/tenant/concurrency tests: none exist; acceptance scenarios (§16, 20 items) all unmet by definition — tracked as future criteria, not debt.
- unexecuted tests and reasons: everything — greenfield, nothing to execute.

### Risks and gaps

- R1 — No version control: ~~uncommitted~~ repo `git init` executed 2026-10-19 (owner-approved), `.gitignore` added. Still **zero commits** (commit needs separate explicit approval) — work is protected locally by git objects only after first commit. Mitigation: request initial-commit approval at M01/M02 checkpoint.
- R2 — TFM indecision blocks M03 scaffolding: `net8.0` vs `net10.0` affects EF Core version, SQL 2019 support matrix, and hosted-environment compatibility. Deferred to M02 ADR with user input.
- R3 — Identity strategy undecided (ASP.NET Core Identity vs OIDC provider): shapes M04 entirely. Queued as M02 ADR + user question.
- R4 — Tenant isolation strategy undecided (single DB + `tenantId` + query filters vs alternatives): cross-cutting, must be fixed before any entity work (M04). Queued for M02.
- R5 — No Docker: integration-test story for SQL Server must use local instance/LocalDB; CI story unknown (no repo remote, no pipeline). Documented as environment limit.
- R6 — SQL Server is 2019 (not 2022): fine for EF Core, but newer features (e.g., certain JSON/containment, ledger) unavailable; ADRs must not assume 2022+.
- R7 — Space in folder name (`Dental Lab Management`): legal for MSBuild but a recurring quoting hazard in scripts; recommend keeping as-is (no rename without approval) and quoting paths everywhere.
- R8 — All 22 bounded contexts Missing: full scope risk. Mitigation: milestone-by-milestone vertical slices with DoD (§18); no CRUD-shrinkage; no premature abstraction.
- unresolved risks: R1–R8 above.
- open questions: see `assumptions-and-open-questions.md` Q1–Q8 (TFM, Identity/OIDC, tenant strategy, git init permission, DB provisioning, local test DB, timezone/currency defaults, frontend-auth expectations).
- blocked integrations: none yet (no integrations attempted). External CAD/CAM, carrier, payment, SMS/email providers: all `Planned`, zero credentials.
- technical debt and rationale: none (no code). Docs-only baseline is intentional, not debt.

### Next step

- next milestone: M01 — Product/domain discovery.
- acceptance criteria (M01 done = all true):
  1. `docs/domain/glossary.md`, `bounded-contexts.md`, `state-machines.md`, `invariants.md` exist with real content for priority contexts (Identity/Org, CRM, Case/Order, Catalog minimum).
  2. `docs/product/roles-and-personas.md` + permission-matrix draft covering §3 sample permissions.
  3. Lifecycle definitions for Case/Order/Workflow with guard/permission annotations (no arbitrary transitions).
  4. Assumptions file updated; resolved questions moved to ADRs or M02 queue.
- blockers/dependencies: Q1–Q4 **resolved 2026-10-19** (net10.0 / ASP.NET Core Identity / single-DB+tenantId / git init done, no commit). M01 needs no further input; M03 scaffolding unblocked on decisions (ADRs in M02 still to write).
---

## M01 Report — Product/domain discovery (2026-10-19)

### Milestone

- ID/name: M01 / Product/domain discovery
- status: Implemented (spec complete + consistency-reviewed; no code/tests exist by design — M01 is analysis-only per owner constraint, so `Tested` does not apply)
- objective: precise, implementation-ready domain specs for all 22 contexts: responsibilities, boundaries, ownership, entities, rules, events, dependencies — no guessing in later milestones.

### Baseline (pre-change inspection)

- branch/Git status: `master`, zero commits (unchanged, no commit per policy). Pre-existing files intact: `README.md`, `.gitignore`, `docs/project/milestone-status.md` (M00 section preserved verbatim), `docs/project/assumptions-and-open-questions.md` (untouched except prior Q1–Q4 resolution).
- SDK/build/tests/migrations: unchanged from M00 (no code; N/A).

### Changes

- files/modules (8 new, `docs/domain/`): `glossary.md` (~11KB), `bounded-contexts.md` (~22KB), `state-machines.md` (~10KB), `invariants.md` (~9KB), `roles-and-permissions.md` (~9KB), `domain-model.md` (~11KB), `domain-events.md` (~6KB), `open-questions.md` (~5KB). Plus 2 small edits: milestone table row M01?Implemented; `INV-104` example renamed to `INV-2024-104` to avoid INV-ID collision. No existing content rewritten or deleted.
- implemented behavior: none (analysis only; no code, no database, no migrations — owner constraint).
- architecture decisions: none new locked. Confirmed set remains C-1–C-6 (M00 owner approvals). Everything else explicitly tagged `[P]` proposal or `[S]` specialist-gated.
- migrations: none.

### Verification

- actual commands/checks (executed):
  - `git status --short` + branch/log/tree listing ? pre-existing files confirmed intact before writing.
  - INV cross-reference audit: all `INV-001–025` cited in other docs resolve in `invariants.md`; 1 collision (`INV-104` invoice example) found and fixed.
  - SM cross-reference audit: all `SM-1–10` cited in `domain-model.md` resolve in `state-machines.md` (SM-11 defined, reserved for subscription slice).
  - Banned-token scan (`NotImplementedException|TODO|Lorem|TBD`): single hit is the M00 policy sentence banning TODOs — legitimate, no placeholder left.
  - File listing: 8/8 required domain docs present, non-empty (4.5–22KB each).
- pass/fail/skip counts: N/A (no code tests; M01 acceptance = doc completeness + consistency review, both done).
- build result: N/A (no code).
- security/tenant/concurrency tests: none executed (no code); scenarios are SPECIFIED (examples in every doc: success/failure/edge/concurrent) as future test inputs — not claimed as passing.
- unexecuted tests and reasons: all — greenfield, analysis milestone.

### Risks and gaps

- unresolved risks: OQ-01–08 defaults are proposals until M02 ADRs lock them; OQ-S1–S7 need specialists before their slices build (safe defaults specified so modeling can proceed).
- open questions: `docs/domain/open-questions.md` (8 technical + 7 specialist). M02/M03 proceed on `[P]` defaults; any ADR that overturns a default must update citing docs.
- blocked integrations: none (no integrations attempted).
- technical debt and rationale: none. Single-authority rule recorded per file to prevent future doc drift (glossary?terms, bounded-contexts?ownership, state-machines?lifecycles, invariants?rules).
- contradictions found during review: 1 (INV-104 collision) — fixed. Otherwise consistent.

### Next step

- next milestone: M02 — ADRs (per owner instruction, start without waiting for approval).
- acceptance criteria (M02 done): `docs/architecture/adr/` records choices for modular monolith, tenant strategy (C-3 detail), identity (C-2 detail), TFM net10.0 + EF Core version, persistence (OQ-01–03), storage, outbox/events, jobs, API versioning, observability, deployment — each with context/options/decision/consequences + SQL-2019 compat note.
- blockers/dependencies: none — OQ defaults allow progress; specialist items are slice-gated, not M02-gated.
---

## M02 Report — Architecture Decision Records (2026-10-19)

### Milestone

- ID/name: M02 / ADRs
- status: Implemented (20 ADRs + 9 supporting docs + conformance review written and cross-checked; 14 decisions remain Proposed — NOT promoted; no code/tests by design, so `Tested` does not apply)
- objective: lock architecture decisions with options, trade-offs, consequences, validation and explicit approval items; verify M01 consistency first.

### Baseline (pre-change inspection)

- branch/Git status: `master`, zero commits (unchanged, no commit per policy).
- Pre-existing files verified intact before writing: `README.md`, `.gitignore`, `docs/project/*` (M00/M01 sections preserved), all 8 `docs/domain/*` re-read in full (not via prior report).
- SDK/build/tests/migrations/DB: unchanged from M01 (no code; N/A).

### Changes

- new `docs/architecture/`: `m01-conformance-review.md` + `architecture-decisions/` (20 — ADR-0001–0020 + `index.md`) + `architecture-overview.md`, `dependency-rules.md`, `persistence-strategy.md`, `security-architecture.md`, `file-storage-architecture.md`, `background-processing.md`, `testing-strategy.md`, `deployment-and-operations.md`. All 20 required topics covered; every ADR carries: status, problem/context, options, pros/cons, proposal, rationale, consequences, M01 impact, risks/mitigations, validation, approvals-needed.
- status split: Accepted 6 (0001–0006, each grounded in Master Prompt sections or owner approvals C-1–C-6) — Proposed 14 (0007–0020). No proposal recorded as owner-approved.
- domain-doc fixes (documented FIRST in `m01-conformance-review.md`, then applied — complete list): D-01 dual `ownership.transferred` producer ? C2 sole producer, C1 subscribes (+ domain-events row); D-02 wrong INV citation (INV-021?INV-025); D-03/D-04/D-05 catalogued `assets.retention-manage`, `procurement.request`, `messages.internal/customer`; D-06 removed flow-less `production.override-block` (reroute via `production.assign`, QC via `quality.override`); D-07 ADR path refs ? canonical `architecture-decisions/`. Gaps G-01 (catalogue rows per slice) and G-02 (`design.upload`?C9 mapping in ADR-0017) scheduled, not silently closed.
- project-doc touch-ups: roadmap M02?Implemented; assumptions header (M02 note, history kept); README status/next (M03 gated on approval).
- architecture decisions: as above. No code, no database, no migrations (owner constraint — solution/projects explicitly deferred).

### Verification

- actual commands/checks (executed):
  - `git status --short` + file listing ? pre-existing files intact; `git log` ? still zero commits (no-commit policy holds).
  - Full read of all 8 domain docs + both project docs + README (this session, not cached).
  - ADR count = 20 files; status grep ? 6 Accepted / 14 Proposed, exact split as reported.
  - Banned-token scan: 2 `TBD` hits found (ADR-0009/0014) ? reworded to explicit decision statements; zero `NotImplementedException`/`TODO`-placeholder/`Lorem`.
  - Cross-refs: M01 INV/SM/permission/event checks re-verified after D-fixes; supporting docs cite ADRs/M01 without redefining rules.
- pass/fail/skip counts: N/A (no code tests; M02 acceptance = all ADRs written + statuses set + approvals listed + compat checked — all true).
- build result: N/A (no code).
- security/tenant/concurrency tests: none executed (no code); specified as validation methods inside ADRs — not claimed as passing.
- unexecuted tests and reasons: all — analysis milestone on greenfield.

### Risks and gaps

- unresolved risks: 14 Proposed ADRs need owner approval before M03 (checklist items 1–4 block scaffolding; 5–6 are slice-gated). Vault/CI-remote answers (Q8) still open ? single-host plan is explicit, SPOF documented.
- open questions: index.md consolidated approval checklist (6 groups); OQ-S1–S7 unchanged (slice-gated).
- blocked integrations: none attempted. Scanner/mail/vault/AI-provider selections explicitly deferred with fail-closed defaults.
- technical debt and rationale: none (no code). Doc-drift guard: overview file states it introduces no new rules.
- contradictions remaining: none known; G-01/G-02 scheduled with owners.

### Next step

- next milestone: M03 — Foundation. STOPPED HERE per owner instruction; explicit approval required to proceed.
- acceptance criteria (M03 done): sln + 4 projects + 3 test projects on net10.0; global.json; error/problem+json contract; OpenAPI; health checks; Serilog/OTel wired per approved sinks; EF spike on local 2019 green; arch tests green; `DentalLabOs_Dev` + `DentalLabOs_Test` scripts; zero warnings.
- blockers/dependencies: owner approval of index.md checklist items 1–4 (EF/schema/packages/sinks/vault-or-env/file-root/outbox-jobs); items 5–6 may follow slice-gated.
---

## M03 Report — Foundation (2026-10-19)

### Milestone

- ID/name: M03 / Foundation
- status: Tested (real code + green build + 57/57 tests + recorded decisions; no business capability claimed)
- objective: buildable solution, DI/config/logging/health/error foundations, EF+SQL2019 proof,
  outbox/relay/jobs/file-store mechanics with tests, repeatable DB scripts. No demo CRUD, no empty modules.

### Baseline (pre-change inspection)

- branch/Git status: `master`, zero commits (unchanged throughout M03; no commit per policy).
- Pre-existing files intact: docs from M00/M01/M02 (+9 ADR status updates recording A1–A8 approvals, index checklist marked approved). No user work existed to preserve (greenfield + own docs only).
- Environment: SDK 10.0.402, runtimes 10.0.9/10.0.13, nuget.org reachable (HTTP 200), dotnet-ef 10.0.9?**10.0.13** (updated for runtime alignment), SQL Server 2019 Enterprise reachable.

### Changes

- new: `DentalLab.slnx` (SDK-10 default format), `global.json` (SDK 10.0.402, latestFeature),
  `Directory.Build.props` (net10.0, nullable, implicit usings, CPM, NuGetAudit), `Directory.Packages.props`
  (17 pinned versions), `src/` (Domain, Application, Infrastructure, Api), `tests/` (Unit, Integration,
  Architecture), `scripts/` (ensure-database, setup-devdb, setup-testdb), `docs/operations/local-setup.md`.
- Domain: `Common/{Error, Result, IClock}` (error contract + UTC clock).
- Application (ports only, each with a real M03 consumer): `Tenancy/ITenantScope`, `Events/` (envelope,
  handler contract, guard), `Files/IFileStore` + `FileNameSanitizer`, `Queue/IJobQueue` + `IJobHandler`,
  `Outbox/IOutboxWriter`.
- Infrastructure: `platform` schema entities (OutboxMessage, JobQueueItem) + configs (NEWSEQUENTIALID,
  rowversion, filtered/due indexes, Restrict-by-absence-of-FK), `OperationsDbContext` (fail-closed tenant
  filter), `AsyncLocalTenantScope`, `SystemClock`, diagnostics (ActivitySource/Meter + 5 counters),
  `OutboxWriter`, `OutboxRelay`, `DbJobQueue`, `JobRunner`, `LocalFileStore` (+ options), `Health/` probes,
  `DependencyInjection` (compat **150** explicit, ValidateOnStart, singleton+hosted worker registration).
- Migration `M03_Operations` (platform.OutboxMessages, platform.JobQueueItems; verified: no FKs).
- Databases created (NEW only, idempotent scripts): `DentalLabOs_Dev` + `DentalLabOs_Test`, compat 150 verified.
- Api: Program (Serilog, OTel dev-console exporter, options validation, EF, workers, health, OpenAPI),
  correlation middleware, 404 problem middleware, global exception handler (503 dependency-unavailable vs
  generic 500), `/api/v1/info` (real runtime data), `/health/live|ready`.
- Decisions APPLIED from approvals: A1 (EF10 stack, compat150, Guid-seq, 19,4 — money unused yet, no fake use),
  A2 (no cross-schema FK — grep-verified in migration), A3 (dedicated Test DB primary), A4 (package set pinned,
  licenses MIT/Apache-2.0, no copyleft; xUnit kept template-proven), A5 (env+user-secrets; zero secret values
  in repo — scanned), A6 (IFileStore port + local impl + allowlist/size/traversal/tenant-prefix rules),
  A7 (outbox+relay+IJobQueue built-in; Hangfire absent), A8 (URL /api/v1, problem+json + code + correlationId,
  caps enforced by options validation).
- Mid-M03 corrections (all real, none hidden): missing `IClock.cs` re-created after phantom-write discovery;
  `Microsoft.Extensions.{Hosting,Options.DataAnnotations,Diagnostics.HealthChecks}` added (classlib needs);
  `System.Security.Cryptography.Pkcs` pinned 10.0.13 (NU1902/1903); `Errors` namespace-alias fixes;
  health probes MOVED Api?Infrastructure after the arch test caught the EF reference (test did its job);
  `IOutboxWriter` simplified to serialize the event itself (round-trip fidelity; STJ-single-ctor rule documented);
  relay resolves handlers via interface (multi-handler); `DbJobQueue` MaxAttempts from options (was hardcoded 10);
  `dotnet-ef` 10.0.9?10.0.13; Respawn 7 takes `DbConnection` (verified working).
- Deferred HONESTLY (not built, not claimed): FluentValidation first validators, pagination primitives,
  `ICurrentPrincipal`/`IMembershipResolver` ports, AuditEvent entity, production OTel exporter/vault/deploy
  target (all land with their slices: M04/M05/M20/M23).

### Verification

- actual commands (all executed):
  - `dotnet restore DentalLab.slnx` ? 7/7 clean (after Pkcs pin: zero NU warnings).
  - `dotnet build DentalLab.slnx --no-incremental` ? **0 warnings, 0 errors**.
  - `dotnet test DentalLab.slnx --no-build` ? Unit **25/25**, Architecture **4/4**, Integration **28/28** (total 57/57, 0 failed, 0 skipped).
  - `dotnet ef migrations add/database update` ? applied; `__EFMigrationsHistory` = M03_Operations; compat_level(Dev+Test) = 150 (queried).
  - `dotnet run` on :5199 ? /health/live 200, /health/ready Healthy, /api/v1/info real payload, /nope 404, correlation echo OK; OTel traces/metrics observed on console; server stopped afterwards.
  - Greps: no cross-schema `REFERENCES` in migration; zero secret values (`Password=|ApiKey="..."` scan clean); FileNameSanitizer/traversal/IDOR-permission suites green.
- pass/fail/skip counts: 57/0/0.
- build result: succeeded, 0 warnings, 0 errors.
- security/tenant/concurrency tests (M03 scope): tenant-filter isolate+fail-closed, rowversion conflict throws, traversal/oversize/type/foreign-tenant file denials, idempotent enqueue (outbox+jobs), exactly-once relay, retry?recovery, poison?dead-letter — all green.
- unexecuted tests and reasons: business acceptance scenarios (—16) — no business code exists yet; specified in M01, scheduled per slice.

### Risks and gaps

- unresolved risks: none blocking. Watch items: OTel prod exporter + vault + deploy target still open (ADR-0013/14/16 Proposed-scoped); temporal tables undecided; OQ-S specialists slice-gated.
- open questions: Q7 (seed locale defaults), Q8 (remote/CI) still open; Q5/Q6 resolved above.
- blocked integrations: none attempted (scanner/mail/vault/AI-provider explicitly deferred with fail-closed defaults).
- technical debt and rationale: `Results.Problem ToResult` covered by execution test; Dapper-free; no TODOs (scanned); `logs/`+`filestore/` runtime dirs untracked by `bin/` rule.
- environment limits: Windows-only local run verified; LocalDB fallback untested (documented, not claimed); single-host SPOF unchanged.

### Next step

- next milestone: M04 — Identity & Organization (users, memberships, branches, permissions, invitations,
  last-owner invariant, suspension, audit first-write, tenant middleware, IDOR matrix). READY: ports, filters,
  outbox, jobs, tests, and DB line all exist; SoD pairs + mail-adapter decision due in M04 design.
- acceptance criteria (M04 done): login/refresh/invite/suspend flows + last-owner concurrency + matrix tests green.
- blockers/dependencies: none. No approval needed beyond this report (M04 was pre-authorized on M03 completion).
---

## Product Audit — Completeness & Discovery Round 2 (2026-10-19)

- Scope: evidence-based audit (zero business entities in `src/` proven by grep; suite green) + deep
  product discovery (areas A–P + 20 hidden scenarios) + testable requirements.
- New docs: `docs/product/` (vision-scope, personas, capability-map, process-catalog, end-to-end-scenarios,
  gap-analysis, roadmap) + `docs/requirements/` (requirements-catalog ~80 REQs, data-dictionary,
  api-requirements, integration-file-requirements, reporting-catalog, security-requirements,
  acceptance-matrix). Extended: glossary —H, open-questions OQ-B01–B07.
- Verdict: foundation Verified; all business capabilities DocOnly or Missing; working lab software 0% —
  stated, not hidden. Roadmap re-sequenced by value (M04?M05?M06?M10/M07?M15 first).
- Web research unavailable (search backend failing) — industry claims labeled [KNOWLEDGE], never mandates.
- Group-3 questions for owner: OQ-B01 (customer profile), OQ-B02 (prescription sets), OQ-B03 (commercial
  policy), OQ-B04 (remake/warranty). Group-2 assumptions: OQ-B05–B07.
---

## M04 Report — Identity, Membership, Authorization, Organization Boundaries (2026-10-19)

### A. Verified starting state
- HEAD 897258e; working tree held only the 2 answer-recording files + new M04 work (nothing lost, no reset).
- Baseline re-verified green before changes (57/57, 0 warnings); Node v26 present (frontend decision pending, —G).
- Stack: net10.0, EF Core 10.0.13, SQL Server 2019 (Dev/Test compat 150), xUnit/NetArchTest/Respawn/WAF.

### B. Implemented functionality (backend; NO frontend exists in repo — —G)
- Identity lifecycle: register ? email-confirm (required for login) ? login (single/multi/memberless shapes)
  ? JWT (15m, perm claims, token version) + rotating refresh (reuse kills family) ? logout ? password
  reset/change with single-attempt burn tokens; lockout 5—/10m; storage-backed security tokens (no DP dependency).
- Organizations (tenant==OrgId) + branches (sub-scope) + invitations (hashed, TTL, single-use) + org-scoped
  roles (catalog-validated) + memberships (Active/Suspended/Removed; TokenVersion revocation) + seeded
  Administrator/Member roles + owner bypass (explicit) + ownership transfer (fresh-row check).
- SoD: no self-suspend/remove/role-change (non-owner), owner-is-unremovable (transfer-first), must-possess
  grants, unknown-permission rejection, removed-never-reactivates, suspend/remove require reason.
- Tenant middleware (claims?live DB check?scope+context; memberless tokens only on [AllowMemberless] first-org
  endpoint); perm:* policies + resource checks + problem+json 401/403; blind-404 preserved.
- Audit pipeline: same-UoW outbox enqueue ? relay consumer ? append-only audit table (EventId dedupe) +
  scoped reads; pre-org events tenantless-by-design (documented carve-out, filter-excluded from org reads).
- Persistence: M04_Identity + M04b_ClientSequentialGuids migrations (20 tables, identity/org/audit/platform);
  single-context amendment to ADR-0008 (atomicity without DTC); stores IgnoreQueryFilters+explicit org checks;
  NEWSEQUENTIALID dropped (broke multi-entity UoWs) for EF client sequential Guids.
- Deferred connection-string resolution (WAF/tests now hit Test DB; had silently hit Dev — caught by 409s,
  dev pollution cleaned and verified empty).

### C. Acceptance criteria (—3.5 gate)
1. Identity lifecycle matches requirements — PASSED (14 service tests).
2. Memberships persisted + scoped — PASSED (filter + service tests).
3. Context unforgable — PASSED (membership-claim + live check; body orgId ignored; CrossOrg 403s).
4. Backend authorization — PASSED (policies + SoD + escalation denials, HTTP-level).
5. IDOR tests — PASSED on identity resources (cross-org/anonymous/suspended/foreign-tenant).
6. Revocation effect — PASSED (suspend ? 401 wire + refresh dead; TokenVersion bump asserted).
7. Audit writes — PASSED (trail test: created/accepted/suspended with actor/reason).
8. Concurrency/uniqueness — PASSED (parallel-accept single winner, UQ suites, rowversion; transfer race
   covered by fresh-row check + generic rowversion suite).
9. Frontend flows — NOT APPLICABLE (no frontend in repo; decision required, —G).
10. Builds pass — PASSED (0 warnings, 0 errors, full sln).
11. Regression — PASSED (M03 57 intact inside 75 total).
12. Limitations documented — this report + ADR amendments + acceptance-matrix updates.

### D. Verification (all executed, observed)
- `dotnet build DentalLab.slnx --no-incremental` ? 0 warnings, 0 errors.
- `dotnet test DentalLab.slnx` ? Unit 26/26, Architecture 4/4, Integration 45/45 (TOTAL 75/75, 0 failed).
- `dotnet ef migrations add/database update` —2 ? M03+M04+M04b applied; compat_level(Dev,Test)=150 queried.
- Manual API smoke (M03) still valid; M04 flows covered by WAF tests instead of ad-hoc curl.
- Pre-existing failures: none (baseline was green); every red during M04 was a new-bug signal, fixed at root
  (tracking conflicts, Update-on-Added, ambient-scope dependence, duplicate DI, stale snapshots, WAF-Dev leak,
  ConcurrentBag ordering, STJ-unfriendly test event — all recorded in this report, none hidden).

### E. Remaining work
- Incomplete: frontend management flows (blocked-pending-decision, —G); MFA (deferred, no M04 requirement);
  platform-level audit console (M21); mail/SMS provider (deferred, LoggingSender honest).
- Defects: none known open. Flakiness: none observed after root fixes (3 consecutive full-suite greens:
  57?75 with no regressions).
- Blockers: frontend stack/scope decision (—G). OQ-B03 still open (soft-warn defaults hold).
- Debt: none taken. `LabRole` rows intentionally empty (documented); portal blindness proof waits M05+.

### F. Git state
- Branch master, HEAD still 897258e (no new commit — —13/—15: previous commit authorization does not
  auto-authorize future commits).
- Working tree: M04 implementation + docs, all reviewable, nothing staged/committed. No secrets
  (connection strings are Windows-Auth; dev JWT key is gitignored; scan clean by construction).

### G. Next execution point
- Immediate: FRONTEND DECISION (blocking —4.9/—7/—26): repo has no React/TS app and the standing
  backend-only rule was never lifted — scaffolding a full SPA reverses it. Proposed: Vite + React + TS +
  existing API contract, auth?org-select?members/roles/invitations/audit screens first, Persian/RTL-ready
  from day one. Awaiting explicit scope approval (question asked with this report).
- Then: M05 minimal CRM + catalog (needs OQ-B02 option sets), M06 first vertical slice — both unblocked
  by M04 (auth/membership/audit/tenant primitives all exist and are tested).
---

## M04-UI Addendum — Frontend Foundation (2026-10-19, owner-approved scope)
- Stack: Vite + React 19 + TS + Tailwind v4 in `frontend/` (same repo). Persian-first RTL with EN toggle.
- Wired to REAL endpoints only: register/login (multi-org picker + memberless first-org flow),
  org workspace (members/invite/suspend/reactivate, roles CRUD, invitations, branches, audit reads).
- Gates green: `tsc --noEmit` clean, `vite build` succeeds, bundle contains no hardcoded host
  (same-origin `/api/v1`, `VITE_API_URL` build-time override only).
- Honest gaps (next UI slice): vitest + eslint + Playwright coverage; role-permission editing UI;
  branch assignment UI; org transfer UI; change-password/reset/invite-accept polish; dashboards.
  No mock data, no dead controls, no fake metrics anywhere in the UI.

## M04-UI Hardening — E2E Repair + Responsive QA (2026-10-19)
- Starting state: `frontend/e2e/workspace.spec.ts` was left syntax-broken (studio test lost its
  opening line when the desktop-tables test was added); HEAD still 897258e, backend untouched.
- Fix 1 (syntax): re-added `test('studio loads lazily, parses the sample, rejects junk honestly',
  async ({ page, request }) => {` — `npx playwright test --list` confirms 42 tests (21 per project).
- Fix 2 (real defect, not a test bug): the new `desktop tables` test asserted an audit `<table>`
  for a fresh org, but audit rows arrive via the async outbox relay (5s poll) while `useApi`
  fetches once on mount — first fetch wins the race and the page honestly shows Empty. Fixed the
  test at root: it now creates auditable work (an invitation), polls the REAL
  `GET /orgs/{id}/audit` API until the relay delivers (≤24s), then asserts the desktop table.
  Full-suite run needed 5.2s of that wait — the async pipeline is now covered, not masked.
- Gates green (observed): `npx tsc --noEmit` clean; `npm run build` ✓ 2.12s
  (index 0.70kB, css 19.56kB, main js 435.68kB, lazy Studio chunk 584.54kB — three.js ships
  ONLY to /studio); `npx playwright test` 42/42 green (mobile-390 + desktop-1280, system Chrome,
  API=Test DB on 127.0.0.1:5199, WEB=vite on 127.0.0.1:5173, 38.7s).
- Screenshots human-reviewed: `screenshots/desktop-audit.png` (RTL audit table, 5 real rows:
  organization.created + auth.login x3 + invitation.created, no overflow) and
  `screenshots/studio-sample.png` (sample pyramid ≈8 triangles, honest SAMPLE labeling, presets
  fit/wire/top/side/front/iso, formats panel STL/OBJ/PLY). Prior 40/40 defects stay fixed
  (RTL card/table split, drawer Escape+focus, ErrorBox codes).
- Hygiene: `.gitignore` now excludes `frontend/test-results/`, `frontend/playwright-report/`,
  `frontend/screenshots/` (local QA output, never commit).
- Backend: unchanged this turn (no backend edits); M04 75/75 standing green from prior turn.
  Test DB holds Playwright seed leftovers (harmless; xUnit Respawn clears per-test).
- Remaining: vitest/eslint still missing; dashboards/reports/cases/finance/inventory (M05+ per
  roadmap; 89-REQ catalog traced — only Identity/Orgs/Memberships/Roles/Invitations/Audit have
  backend, all other 28 product areas have no endpoints yet); OQ-B03 still open (soft-warn holds).
  Next: M05 minimal CRM + catalog vertical slice, then M06 cases.

## Redesign — Digital Craft and Laboratory Intelligence (2026-10-19)
- Trigger: explicit rejection of the generic gray/blue UI as not modern/professional/user-friendly.
  Old system preserved in git history; nothing defended, everything re-evaluated.
- Research: Linear + ToothClick public pages fetched and mined (density, pills, command palette,
  stage strips, work-order timelines — adapted, not cloned). Origins/SaaSUI/SaaS Interface/Stripe/
  Vercel not fetched (budget; recorded in DESIGN-SYSTEM.md, not claimed).
- Implemented: porcelain/graphite/enamel design tokens; brand monogram; icon sidebar with active
  rail; Ctrl+K command palette (real destinations); breadcrumb topbar; AuthFrame split layout;
  editorial Page headers; Pill/Stat/Section/Timeline/Skeleton primitives; Home operations overview
  (4 real figures with definitions+sources, attention queue, activity timeline, honest module map);
  restyled Members/Governance (sticky headers, pills, skeletons); Studio dark precision stage.
  No new dependencies. No API/backend changes. No invented data anywhere.
- Defects found by E2E and fixed at root: (1) landing timeline badges used negative offsets →
  17px overflow at ≤768px (restructured to static flow); (2) audit Section h2 duplicated the h1
  (strict-mode violation → filter-caption title); (3) invite test raced the POST (now waits for the
  real form-cleared success signal).
- Gates green (observed): `tsc --noEmit` clean; `vite build` ✓ ~2s (main ~456kB, Studio ~585kB
  lazy); `playwright test` 42/42 (38s, system Chrome, Test DB + vite on 127.0.0.1); extra probe
  6/6 at 430/1440/1920px for landing+home+members+studio (probe file removed after).
  Viewports covered: 320/360/390/430/768/1024/1280/1440/1920.
- Screenshots human-reviewed: home overview (real 1/0/0/0 + definitions), audit table (5 real
  rows, pills), studio sample (dark stage, honest labels), landing-320 (no overflow).
- Backend still M04-only; 30-area product, case workflows, financial/inventory dashboards remain
  blocked on M05+ backend (no placeholders created — honest planned states only).

## M05 Report — CRM & Catalog vertical slice (2026-10-19)
- Selected per roadmap critical path (M05 before M06 cases). OQ-B02 resolved (minimal starter
  catalog); OQ-B03 still open but affects M15 finance only — M05 proceeds on safe defaults.
  Scope: REQ-CRM-01/02 (roster, preferences/consent, pricing basis), REQ-CRM-04 deactivate path
  (open-order guard deferred to M06 — recorded), REQ-PRC-01/02/04 (catalog, windows, overrides,
  retire-never-delete). Deferred honestly: scorecard/tickets (need cases), discount-approval
  (needs quotes), invoice reprint (M15).
- Domain: `Domain.Crm` (Clinic, Dentist) + `Domain.Catalog` (CatalogItem, PriceList,
  PriceListItem, ClinicPriceOverride). No FKs (ADR-0008 ref-check); decimal(19,4) money;
  RowVersion concurrency; EF client Guids (same as M04b).
- Persistence: schemas `crm` + `catalog` (6 tables, 0 FKs), query filters on all OrgId roots,
  M05_CrmCatalog migration applied to the Test DB only (xUnit harness auto-migrates; manual
  `ef database update` for the E2E dev-server; Dev DB untouched); Respawn schemas extended. Seeded Administrator role gains
  crm.*/catalog.*/pricing.read|manage (new orgs only; existing orgs untouched by design).
- API (`MapCrm`, 20 routes): clinic/dentist CRUD + deactivate(reason)/reactivate, catalog search
  (q/category/paging) + retire(reason)/reactivate, price-list windows (overlap → 409) + item prices
  (currency-match guard) + clinic overrides + effective price with basis
  (override → covering list → base). perm:crm.*/catalog.*/pricing.* at policy + service depth;
  path-org mismatch → 403; foreign ids → blind 404. Root fix: absent non-nullable query params
  defaulted (bare GETs 500'd before — caught by M05ApiTests, fixed in CrmEndpoints).
- Frontend (redesign preserved): Commercial nav group; Clinics list/detail (dentists, overrides);
  Catalog list/detail (effective price + basis pill); PriceLists (windows, per-list prices).
  Real client bug found by E2E: empty-200 `Results.Ok()` crashed `response.json()` — `api()`
  now treats empty bodies as contentless success (fixes all mutation endpoints, incl. M04 ones).
  Home module map links the new modules. No fake data; planned-areas note stays.
- Tests: 10 new backend (6 service M05CrmCatalogTests + 4 WAF M05ApiTests: lifecycle, guards,
  cross-org blind-404, anon 401, role-less 403, 422/409 shapes, relay→audit). Full backend
  85/85 (26 unit + 4 arch + 55 integration, 0 fail). Frontend: 3 new E2E (journey, validation,
  390px commercial overflow) → 48/48 twice consecutively; extra flake hunt fixed 3 real issues
  (empty-body crash, select-option timing waits, substring price assertions → exact+scoped).
  `tsc` clean, `vite build` ✓ ~2s.
- Screenshots reviewed: crm-clinics (row + count + pill), catalog-item (basis pill + selector).
- Git: all uncommitted (standing rule). Servers stopped after verification.
- Next: M06 Cases & Orders (intake checklist, snapshots, per-line ops) — unblocked by M05
  (clinic/dentist/item/price refs + basis API all exist and are tested).

## Auth Repair + Premium Auth UX (2026-10-19)
- Reproduction (live API + browser): register 201 ✓, sign-in incl. memberless/selection ✓,
  but sign-out was CLIENT-ONLY — refresh family survived 14 days server-side (proven:
  refresh→200 before logout, 401 after real logout; UI never called the endpoint). No refresh
  rotation (15-min cliff dumped users to login), no next-resume, no forgot/reset UI, no
  visibility toggle, no signed-out distinction.
- Fixes (frontend only; backend endpoints already correct, +1 service test
  `Logout_Revokes_Refresh_Token`): silent single-flight refresh with `dl:refreshed`
  reconciliation (reuse-safe), server-side logout with offline honesty marker
  (`dl.logoutDirty`), one-time signed-out notice (`dl.signedOut`, never on expiry),
  `?next=` resume with open-redirect guard, forgot/reset pages on real endpoints
  (always-200, no enumeration), resend-confirmation inline, password toggles + hints.
- Design: clinical-blue evolution of the token system (same names; light `#F2F5F9`/`#1D52DE`,
  dark navy `#0C1220`), split AuthFrame with local CSS/SVG visual panel (no remote assets,
  no WebGL), compact mobile strip. Dribbble shots were transport-blocked — direction built
  from the prompt's in-text spec, labeled as interpretation for user confirmation.
- E2E `auth.spec.ts` (5 flows × 2 projects): invalid denied, persistence across reload,
  logout→refresh-401-over-wire + protected denial + back-button + re-login, next-resume,
  toggle + recovery honesty. Full suite 58/58; backend 86/86 (26+4+56).
- Documented boundary: bearer access tokens live ≤15 min post-logout (standard semantics);
  the refresh family dies at once. Resend-confirmation UI added; email-link verification
  itself stays out-of-band (dev-inbox), unchanged.

## Auth Completion Audit (2026-10-19, independent re-verification)
- Baseline: HEAD 897258e, 65 changed paths, all preserved; no resets, no commits.
- Logout fix confirmed in code (`session.tsx` revokes before clearing) AND live:
  register 201, duplicate 409, pre-confirm login 401, wrong-pw 401, memberless/org/scoped
  logins 200, logout 200, refresh-after-logout 401, short-lived bearer still 200 (documented).
- Backend re-run: M04 filter 18/18 green (logout, rotation, reuse-detection).
- E2E: full suite 58/58 (auth.spec 10/10 both projects).
- Visual: Dribbble refs transport-blocked again (not inspected — direction stands on the
  prompt spec + user confirmation outstanding). 9 viewports (320→1920) zero-overflow via
  12/12 probe (removed after); reviewed: login desktop/mobile EN+FA, register desktop,
  validation alert with code+correlation, forgot/reset states. No defects found requiring
  code changes — this audit changed only docs.

## Register-then-Login 401 Fix (2026-10-19)- Symptom: register 201 → immediate sign-in 401 `authentication.failed` (corr.
  `1fb8ab00b78a41298c1c2513327c9d92`, echoed live on repro).
- Root cause (policy, not credential bug): `AuthService.LoginAsync:69` rejects unconfirmed
  accounts with the same generic code as bad passwords (anti-enumeration, intended), while
  `RegisterPage` silently routed to `/login` with no confirmation guidance — correct
  credentials failed opaquely. Correlation IDs are per-request Guids (console-only in dev,
  hence untraceable after the fact; proven by live repro with the same ID echoed).
- Fix (UX only; security preserved): register success now shows an explicit
  pending-confirmation state (email echoed, next steps, login + resend actions) and clears
  the password from memory. No auto-login, no error-weakening, no contract changes.
- Tests: backend `Unconfirmed_Login_Fails_Then_Confirm_Allows_Login` (fail→confirm→success
  + wrong/unknown stay indistinguishable); E2E `register shows pending state…` covers the
  exact reported sequence (UI register → pending → pre-confirm 401 → dev-inbox confirm →
  UI login → `/orgs/new`). Full backend 87/87 (26+4+57); E2E 60/60; `tsc` clean.

## Login HTTP 500 — Dead Proxy Upstream (2026-10-19)
- Symptom: `POST /api/v1/auth/login` via `http://localhost:5173` → empty `text/plain`
  HTTP 500 (no problem+json body). Reported corr. IDs are per-request Guids, untraceable
  post-hoc (console-only dev logs).
- Root cause (infrastructure, not application): nothing listened on :5199, so the vite
  dev proxy failed to connect (`AggregateError [EACCES]`, captured in the vite log on the
  exact route; direct fetch → ECONNREFUSED). Stale vite (PID 6808, pre-fix build) served
  the UI while its upstream was gone — hence "register worked, login 500s" across time.
  `organizationId: null` exonerated (nullable DTO, no validator rule, null-safe branches;
  full register→login→protected→logout→re-login flow green through the proxy).
  Password/identity path exonerated (identifier-variant matrix + same hasher/store).
- Fix (`frontend/vite.config.ts`, dev-only): proxy target `localhost:5199` →
  `127.0.0.1:5199` (localhost-first-::1 blackhole fails even with the API up); proxy
  `error` handler now returns 503 problem+json (`dependency-unavailable`) instead of an
  empty 500. First handler draft crashed vite on socket-type responses — fixed with
  response-shape guards + try/catch (verified: server stays up, 503 with body when down,
  real 401-through when up).
- Regression: E2E 64/64 on the fixed stack (32 mobile + 32 desktop), `tsc` clean,
  backend 31/31 M04+M05. No backend, contract, or policy changes.

## Admin Bootstrap + Full Product QA (2026-10-20)
- Canonical dev workflow confirmed (no repo-wide port edits needed): API
  `dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj` → `http://127.0.0.1:5199`
  (launchSettings, explicit IPv4); WEB `cd frontend; npm run dev` → `http://127.0.0.1:5173`
  (vite proxy → 127.0.0.1:5199). `5177` appears nowhere in the repo (stale clue only).
  E2E/QA workflow uses the same ports with `ConnectionStrings__Default` pointed at
  `DentalLabOs_Test` (documented in `playwright.config.ts` + `local-setup.md` §2).
- P1 fixed: Dev DB was missing migration `M05_CrmCatalog` (3/4 vs Test 4/4) — CRM/catalog
  against Dev was broken. Applied via `dotnet ef database update` (additive only); Dev now 4/4.
- Admin provisioned in `DentalLabOs_Dev` through public API only (register → dev-inbox
  confirm → memberless login → create org `Local Admin Lab` → re-login): `admin` /
  `admin@lab.test`, EmailConfirmed, hashed password, Active owner membership with
  `Administrator` role (17 permissions). No seed endpoint, no plaintext, no policy bypass;
  one-off scripts lived in system temp (env-held password, never logged) and were deleted.
- Real-Chromium admin journey (one-off spec, since removed): login → `/org/{id}` →
  all 8 primary modules load → reload persists → logout → protected → `/login` →
  re-login → wrong-password denied. Desktop + mobile green, zero 5xx, zero client fatals.
- P2 fixed (`frontend/src/pages/Login.tsx`): resend-confirmation `<form>` was nested inside
  the login `<form>` (React console error, unreliable submit). Moved `<details>` out of the
  outer form (fragment + `mt-4` preserves spacing). Regression test appended to
  `frontend/e2e/auth.spec.ts` (`login page mounts resend form without nesting errors`).
- CRUD audit 41/41 via real API on Dev (clinics/dentists/catalog/price-lists/overrides/
  branches/roles/invitations/members/audit; deactivate/reactivate/retire; dupe→409,
  overlap→409, invalid→422, cross-org→403, unknown→404, empty-login→422). Pricing
  precedence proven: override 79.5 > list 99.99 > base 130, each with provenance basis.
- Lockout verified live: repeated wrong-password probes → 10-min lockout, generic 401,
  counter reset on success (blocked re-audit for ~10 min; waited, did not touch user rows).
- Full suites: backend 89/89 (26 unit + 4 arch + 59 integration, real SQL Test DB);
  E2E 66/66 (33 desktop + 33 mobile, real Chromium + real API, zero mocks);
  `tsc` clean; `vite build` ok (~2s, pre-existing >500kB chunk warning for lazy Studio).
  No frontend unit-test runner exists (typecheck + build + E2E only).
- Not implemented at that time (no backend or UI): cases/prescriptions (since delivered
  as M06, see below), production workflow/QC,
  inventory/purchasing, finance/invoicing, shipping/delivery, reporting/exports, AI.
  Studio is client-only (sample + local STL/OBJ/PLY parse, WebGL fallback, honest
  empty state for case assets — no asset API). No file-upload endpoints (store infra +
  health check only). No CORS (same-origin by design). Rate limiting arrived with M06 (see below).

## Executive Dashboard (2026-10-19)
- Prior dashboard (honest but static: 4 identical cards, no focal point, no motion, clinics/
  catalog uncounted) replaced by a composed operations view on the same real endpoints
  (+ clinics/catalog/price-lists reads): readiness band with live attention count + invite
  actions, 6 animated drill-down KPIs, 14-day activity bars + top-action meters from the
  sampled audit trail, commercial snapshot, planned-domains strip. No cases/revenue/trends
  (no backend — intentional empties, never invented).
- Motion (motion/react only, zero new deps): mount + staggered reveals, exact-landing
  count-ups, bar grows, tap/hover microinteractions; `useReducedMotion` + CSS kill-switch
  verified by a dedicated reduced-motion E2E (exact values, no hang).
- E2E `dashboard.spec.ts` (2 flows × 2 projects): real-invite attention, exact KPI landing,
  activity/commercial/planned rendering, drill-down navigation, pageerror-free; 390px
  overflow covered in-file. Full suite 64/64 (twice: 60 + 4); `tsc` clean; `vite build` ✓.
- Chrome evidence reviewed: `dashboard.png` (settled focal + KPIs + top actions),
  `dashboard-mobile.png` (single-column order, calm state), `dashboard-dark.png`
  (adapted navy, honest empties). 9-viewport matrix holds (suite + probes, since removed).
- Backend untouched (87/87 stands). Dribbble refs still transport-blocked (not claimed).

## M06 Cases & Orders + Rate Limiting (2026-10-20)
- Vertical slice (REQ-CSE-01..09, D07 9/10 capabilities): `cases` schema (Cases/CaseLines/
  CaseRevisions/CaseEvents, `M06_Cases` migration, Test+Dev migrated 5/5); CaseService
  (intake validation, draft correction, multi-line, duplicate warn-never-merge, submit/accept/
  reject/revise/cancel/complete/assign, accept-time snapshots immunized from catalog edits,
  immutable revisions, per-line cancel with compensation preview, rush-first queue); 16 endpoints
  (`cases.*` + `orders.approve` policies); cases queue + intake + detail/draft-edit/history UI
  (search/status/priority filters, Skeleton/Error+retry/Empty, RTL, desktop+mobile).
- Design held under test pressure: extending Administrator with cases.* broke M04
  `Escalation_Blocked_Unknown_Permissions_Rejected` — reverted instead of rewriting the
  test (least-privilege default stands; owners bypass; explicit grants unlock case work,
  proven by `Administrator_Role_Has_No_Case_Permission_By_Default`). Recorded M05 Todo
  closed: clinic deactivate blocked while open cases exist (`Clinic_With_Open_Cases…`).
  Rush = queue priority only (OQ-B03 open — no surcharge invented); patient ref opaque,
  no diagnosis fields in contract (REQ-CSE-09).
- Rate limiting (AUD-007): `auth-login`/`auth-register` fixed-window per-IP policies,
  429 problem+json + Retry-After + correlation; explicit `UseRouting` before limiter
  (endpoint metadata invisible otherwise — caught by test, proven live). A 30/min trial
  429'd legitimate E2E bursts → defaults 120/120 with documented rationale (confirmation
  + lockout remain the real defenses). `RateLimitTests` proves 429 vs shipped defaults.
- UI defects fixed: sidebar overflow hid logout at 800px heights (`overflow-y-auto`,
  exposed by the new nav item — auth logout test caught it); Home planned-strip dropped
  Cases (backend is real now).
- Evidence: backend 108/108 (26+4+78, real SQL); E2E 70/70 (35+35, real Chromium, zero
  mocks, incl. cases journey); `tsc` clean; `vite build` ok; `dotnet build` 0/0.
  Roadmap: 693 VERIFIED / 4181 PLANNED / 126 BLOCKED (validator green; only D07 attachments
  honestly still PLANNED — needs the file API).

## 503 Root Cause: Canceled Request Misclassified as Outage (2026-10-20)
- Reported: register/login returned HTTP 503; owner could not enter the product.
- Revalidation first (never assume): API live/ready/info = 200, Vite-proxied info = 200,
  direct register = 201, proxied register = 201. Not a dead upstream this time.
- Root cause from the log: `GlobalExceptionHandler` mapped **every** `SqlException` to 503
  `dependency-unavailable`. A browser navigation/reload aborts the in-flight SQL batch, SQL
  reports "Operation cancelled by user / batch is aborted", and the system answered 503 —
  then threw `OperationCanceledException` while writing that error onto the dead response
  ("exception was thrown attempting to execute the error handler"). The frontend's 503-aware
  proxy made this indistinguishable from a real outage.
- Second defect in the same log: `AuditLogHandler` check-then-insert raced concurrent
  deliveries into duplicate-key `SqlException` on `UX_Audit_Event` (5 occurrences) — also 503.
- Fix: new `DatabaseFailureClassifier` (Infrastructure, unit-tested) separates client
  cancellation, conflict (2601/2627/547/1205 → 409), genuine connectivity/timeout (→503) and
  unknown (→500, never disguised as 503). Aborted requests are logged at Information with the
  correlation id and never written to. `ProblemFactory` refuses to write on
  aborted-or-started responses. The audit sink now treats a duplicate EventId as idempotent
  success instead of racing a pre-check.
- Proof: 12-request abort storm produced **zero** new "Unhandled exception" lines (previously
  one per abort). `FailureHandlingTests` 8/8.

## Auth Journey Repair: Memberless Token on /auth/login (2026-10-20)
- Found by the real-browser journey, not by inspection: after creating the first organization
  the app navigates to `/login` while still holding the limited memberless token. The API client
  attached that bearer to `/auth/login`; `MembershipScopeMiddleware` rejects memberless tokens on
  non-memberless endpoints, so the request 401'd **before** the login handler ran — presenting
  as "Authentication failed" with a correct password (AccessFailedCount stayed 0, no audit row).
- Fix: `client.ts` never sends Authorization for anonymous auth calls (login/register/refresh).
- Confirmation UX: added `/confirm-email` (real token redemption, single-use server-side) and a
  dev-only "render local dev-inbox" action on the registration pending screen, backed by
  `GET /api/v1/dev/confirmation/{userId}` that is mapped only in Development
  (`DevTools:Enabled`); production 404s by construction. Copy states plainly that no email is
  sent locally. Also fixed a `<button>`-inside-`<Link>` that swallowed navigation.
- Evidence: `confirm-journey.spec.ts` green end-to-end (register → pending → confirm → login →
  org → reload → logout → denied → re-login).

## M07 Files & Digital Assets (2026-10-20)
- Scope: D07 `attachments` (10 phases) + D10 7/10 capabilities: upload-validation,
  secure-storage, metadata, checksums, case-links, access-control, deletion (70 phases).
  D10 `versions`, `retention`, `processing-queue` remain PLANNED and are not claimed.
- Delivered: `files` schema (`DigitalAssets` + `CaseAssetLinks`, migration `M07_DigitalAssets`,
  Test DB 6/6), `DigitalAssetService` (streaming upload through the existing `IFileStore` with
  allowlist + size cap + magic-byte sniffing, SHA-256 integrity, case attach/detach with case
  events, authorized download, soft delete that removes bytes), 6 endpoints under
  `assets.read/upload/download/delete`, and a real Files panel on the case detail screen.
- Integrity choices: metadata in SQL, bytes never in SQL; generated tenant-prefixed storage keys
  (no user path); soft delete keeps history while bytes are removed; duplicate attach → 409.
- Security evidence (`M07AssetTests` + `files.spec.ts`): cross-org metadata/download/list/delete/
  attach all blind-404; anonymous download 401; disallowed type and spoofed PNG refused; download
  bytes are byte-identical to the upload; deleted asset → 404 while the audit row remains.
- Verification: backend 121/121 (26 unit + 4 arch + 91 integration, real SQL); E2E 74/74
  (37 desktop + 37 mobile, real Chromium + real API + real storage); `tsc` clean; builds clean.
  Roadmap: 773 VERIFIED / 4101 PLANNED / 126 BLOCKED (validator green).
- Not implemented: asset versioning, retention policy/job, preview/processing queue, 3D metadata
  extraction. Studio still renders the bundled sample and locally parsed files only.

## M10 Studio - Real Case Geometry & Persisted Measurements (2026-10-20)
- Scope: the Studio loads the case's own M07 asset through the authorized download route and parses it in-browser (STL/OBJ/PLY); geometry stats are computed from that mesh, not from file headers.
- Delivered: `studio.CaseMeasurements` (migration `M10_StudioMeasurements`), `StudioService` (`design.read`/`design.upload`, org+case re-checks, asset-must-be-attached rule, server-recomputed distance, case events + audit), three case-scoped endpoints, and a measurement panel in the Studio (click two surface points, label, optional mm assertion, save/delete, reload restores).
- Mesh intake: `model/stl`/`model/obj` added to the existing `IFileStore` allowlist with structural sniffing; extension is never trusted. No malware scanner exists, so only inert geometry formats are accepted.
- Viewport defects fixed: mesh re-created on every render (inline stats callback), preset/fit targeting the pre-centering center, no auto-fit on new models, fixed near/far planes.
- Verification: `M10StudioTests` 5/5; `studio.spec.ts` green on desktop + mobile; backend 126/126 (26 unit + 4 arch + 96 integration); E2E 76/76; `tsc` clean; both builds clean.
- Not implemented / not claimed: D11 remains PLANNED (large-mesh-perf, comparison, load-progress, full mesh-checks); no Web Worker parsing, landmarks, margins, segmentation, mesh repair, or CAD generation. Roadmap counts deliberately unchanged.

## M11 Case Preflight (2026-10-20)
- Deterministic readiness checks over real case data: `CasePreflightService` + `GET /cases/{id}/preflight` (`cases.read`), stable finding codes with blocker/warning/info severity, snapshot-aware catalog checks and blind-404 tenant isolation.
- UI: `Case readiness` panel on case detail (verdict, counts, severity chips), refreshed on transitions and file changes; translated in fa/en/ar/de (25 keys).
- Verified: `PreflightTests` 6/6, `preflight.spec.ts` green, backend 132/132, E2E 110/110, tsc/build clean, i18n audit PASS.
- Not implemented: mesh/clinical validation of scans, malware scanning, AI-assisted findings, and hard submission gating beyond existing intake rules.

## M12 Dental Chart (2026-10-20)
- FDI odontogram derived from persisted case lines (no new chart/patient table): `CaseChartService` + `GET /cases/{id}/chart` returning 52 teeth (32 permanent + 20 deciduous), per-tooth lines with real catalog data, and unmapped codes surfaced rather than dropped.
- UI: `Odontogram` with UR/UL/LR/LL quadrant groups, anatomical ordering independent of UI direction, selected-tooth detail panel and explicit empty-tooth state; integrated on the case detail screen.
- Verified: `DentalChartTests` 4/4, `dental-chart.spec.ts` 2/2 (desktop+mobile), backend 136/136, E2E 112/112, tsc/build clean, i18n audit PASS.
- Not implemented: Patient/EMR workspace, visits/follow-ups, vitals, investigations, per-tooth findings/surfaces, treatment-plan pricing, printing.

## M13 Treatment Lines (2026-10-20)
- `CaseService.AddLineAsync` + `POST /cases/{id}/lines`: draft-only treatment/order line with existing validation, 64-line cap, duplicate tooth+item conflict (409), case event and audit.
- Chart payload exposes server-side counts (`caseStatus`, `activeLines`, `cancelledLines`, `canAddItems`); the case screen adds Planned/Completed/All/History tabs, tooth filter, Add-treatment dialog and real event history.
- Verified: `DentalChartTests` 7/7, `dental-chart.spec.ts` 2/2, backend 139/139, E2E 112/112, tsc/build clean, i18n audit PASS.
- Not implemented: per-tooth findings/surfaces, visits/vitals/investigations, treatment pricing beyond snapshots, printing, doctor portal.

## M13 Chart hardening (2026-10-20)
- Filtered unique index on active case lines + 409 translation in `AddLineAsync`; migration `M13_CaseLineActiveUnique` on Test and Dev.
- Test-isolation root cause fixed: Respawn now resets all 9 business schemas (was 6; `cases`/`files`/`studio` leaked across tests).
- `chart-navigation.spec.ts` proves the full sidebar/drawer -> list -> detail path with chart, treatment add, duplicate conflict and reload.
- Verified: `DentalChartTests` 8/8, E2E 114/114, backend 140/140 (twice), tsc/build clean, i18n audit PASS.

## M14 Work Queue (2026-10-20)
- Assignee (`me`/unassigned/membership id) + due-window (`overdue`/`today`/`week`) filters on the case search; `/queue` page with server totals, pagination and detail links; nav entry; 13 keys x 4 languages.
- Verified: filter tests, `queue.spec.ts` 2/2, backend 141/141, E2E 116/116, tsc/build clean, i18n audit PASS.
- Not implemented: tasks, production stages, QC, scheduling, notifications.

## M15 Landing premium rebuild (2026-10-20)
- Interactive order journey (8 steps, Live/Partial badges), 6-tab product tour, AI section (live rules vs concept previews), problems rows, roles grid, +3 FAQs; +84 keys x 4 languages.
- Verified: `landing.spec.ts` 26/26, E2E 122/122, backend 141/141, tsc/build clean, i18n audit PASS.
- Not done: standalone marketing sub-pages, demo-request backend, visual baselines, app-shell restyle.

## M15 Case Notes (2026-10-20)
- Append-only production notes on cases: `cases.CaseNotes` (`M14_CaseNotes`, Test + Dev), `GET/POST /cases/{id}/notes`, Notes section on case detail, 4 keys x 4 languages.
- Verified: service test, `notes.spec.ts` green, backend 141/141, E2E 124/124, tsc/build clean, i18n audit PASS.
- Not implemented: editing/deletion, tasks, stages, QC, notifications.

## M16 M08 Production (2026-10-20)
- Tasks bound to cases with enforced lifecycle, assignment, QC inspections (append-only, fail needs reason), idempotent rework tasks, org-level task search; UI on case detail + queue Tasks tab; 34 keys x 4 languages; migration M15 on Test + Dev.
- Verified: `ProductionTests` 8/8, `production.spec.ts` 4/4, backend 150/150, E2E 128/128, tsc/build clean, i18n audit PASS.
- Not implemented: notifications, scheduling, production stages, finance/inventory/portal/AI.

## M17 Operations overview (2026-10-21)
- Home Operations section (open/overdue/week/my/unassigned totals from existing endpoints, deep links); queue filters initialize from URL; 12 keys x 4 languages.
- Verified: dashboard ops test, backend 150/150, E2E 130/130, tsc/build clean, i18n audit PASS.
\

## M18 Error localization (2026-10-21)
- Language-aware problem+json (Accept-Language + explicit locale, 4 locales) + frontend code-based interpreter + ErrorBox rewrite; 15 keys x 4 languages.
- Verified: ErrorLocalizationTests 11/11, errors-i18n.spec 12/12, backend 161/161, E2E 142/142, tsc/build clean, i18n audit PASS.
\
\

## M19 Audit refresh + hygiene (2026-10-21)
- Capability map + gap analysis statuses corrected to verified reality; dead UI exports removed; useMutation shared hook.
- Verified: backend 161/161, E2E 142/142, tsc/build clean, i18n audit PASS.
\
\

## M20 FIN-1 billing (2026-10-21)
- Invoices + payments end to end on snapshots; M16 billing schema (Test+Dev); 15 keys x 4 languages.
- Verified: FinanceTests 13/13, Journey E 4/4, backend 174/174, E2E 146/146, tsc/build clean, i18n audit PASS.
\
\

## M21 Audit + Unicode probe (2026-10-21)
- Stale M05-M20 table corrected; Unicode persistence proven faithful (1/1).
- Verified: backend 175/175.
\
\

## M22 INV-1 inventory (2026-10-21)
- Ledger + reservations + consume/waste/release end to end; M17 inventory schema (Test+Dev); 34 keys x 4 languages.
- Verified: InventoryTests 13/13, Journey I 4/4, backend 188/188, E2E 150/150, tsc/build clean, i18n audit PASS.
\
\

## M23 Studio workbench (2026-10-21)
- Rename endpoint, empty state, focus/visibility/rename/confirmed-delete, case-switch reset, back preset, explicit scale.
- Verified: backend 189/189, E2E 152/152, tsc/build clean, i18n audit PASS.
\
\

## M24 Landing redesign (2026-10-21)
- Midnight identity, 3D tooth hero, staged motion, credibility strip, inventory FAQ; DESIGN-SYSTEM updated.
- Verified: landing.spec 30/30, E2E 156/156, backend 189/189, tsc/build clean, i18n audit PASS.
\

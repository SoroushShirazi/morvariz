# Morvariz — 50 Premium & Enterprise Features Implementation Audit

**Audit date:** 2026-11-08  
**Scope:** full repository, working trees, source, database schema, tests, runtime UI, documentation, deployment assets  
**Mode:** independent read-only audit. No product source, configuration, schema, package, or UI was changed. Only files under `docs/audits/` were created, plus runtime evidence screenshots under `docs/audits/evidence/`.

---

## 0. Executive Summary

**Verdict:** Morvariz is a substantial dental-laboratory vertical product, not a CRUD demo. Its core case, production, quality, inventory, finance, portal, file/3D, measurement, comparison, review and analytics workflows are real and tested. However, the product state is fragmented and not release-ready:

1. **Two divergent product states.** The main checkout (master, commit 0488c56, plus untracked Twin/M97) and the feature worktree (proud-wolf, commit acf5eea, plus 126 dirty files, MP23-MP26/M98-M101) contain different feature sets. The installed app (1.0.0+acf5eea) and Dev DB (M101) are built from the feature worktree. The main checkout has neither the AI suite nor the installed schema.
2. **No single build contains all 50 features.** master has Twin but lacks Copilot/Intake/Document/Forecast/Quality Intelligence; the feature worktree has those but no Twin. Eight features (19-26) exist only in the unmerged feature worktree; one (18) exists only as an untracked change in the main tree.
3. **Strict feature status (best available implementation):** 0 Fully Implemented, 28 Mostly Implemented, 18 Partially Implemented, 1 Foundation Only, 3 Not Implemented. If only master is counted, eight major AI/3D features are absent or unmerged.
4. **Most "AI" is deterministic software, not AI.** Copilot is a deterministic intent router with typed tools; Intake parses only text/plain key/value lines; Document Intelligence uses PdfPig for PDF text but has no OCR/LLM/embeddings; Forecasting uses weekday medians and empirical intervals, not a trained model; Quality Intelligence uses Wilson/Katz/p-chart statistics, not a classifier. Automation Builder, Visual Workflow Builder and Scheduling do not exist.
5. **Strong engineering core, weak release engineering.** Clean-ish Architecture, tenant query filters, server permissions, blind 404s, JWT/refresh rotation, outbox/jobs and 593 endpoint mappings exist in B. But there is no CI, no staging, the A integration suite failed 108/614, the B full suite crashed after 408 tests, the main checkout's frontend build fails, the installer is unsigned, and the migration histories collide.
6. **Premium UI on selected surfaces, inconsistent end-to-end.** Case Detail, Review Room, Design Workspace, Analytics, Quality Intelligence, Portal and CAD/CAM feel like a real specialist product. Cases still has a permanently open wizard and duplicate search labels; the sidebar duplicates destinations; Twin returns 500 in A; localization, currency and accessibility have gaps.
7. **Commercial and enterprise layers are incomplete.** Clinic Portal and Prescription are good; tracking is not realtime; clinic collaboration is notes/files only; branding is absent; SaaS is manual metadata with almost no entitlement enforcement; observability and release remain at script/document level.

**Overall score (best available, 50 features): 66.2/100.** Enterprise readiness ~40/100; release integrity ~25/100.

**Next priorities:** merge/normalize branches and migrations; clean/commit worktrees; fix test isolation and CI; restore the frontend build gate; seed AI permissions and decide whether real AI is in scope; then staging, backup/restore, monitoring and MFA/SSO.

---

## 1. Audit Method, Baselines and Evidence Rules

### 1.1 Two product baselines (critical)

| Baseline | Location | Revision | State | What it contains |
|---|---|---|---|---|
| **A — main checkout** | `C:\Users\sydev01\source\repos\Dental Lab Management` | `0488c56` (`master`) | Dirty: 9 modified, 11 untracked (Twin/M97 + audit docs) at audit time | Features 1–18, 27–50 minus AI Suite; no Copilot/Intake/Document/Forecast/Quality Intelligence; Twin untracked |
| **B — feature worktree** | `C:\Users\sydev01\.local\share\opencode\worktree\897258\proud-wolf` | `acf5eea` (`feature/product-suite-mp01-mp17`) | Very dirty: **126** changes (70 modified, 56 untracked), including MP23–MP26 and M98–M101 | Features 1–17, 19–27, 29–50; no Twin; AI Suite present; installed app source |
| **Installed application** | `C:\Users\sydev01\AppData\Local\Programs\DentalLabOS\app` | `1.0.0+acf5eea` | Running on `:5199`, Development, Dev DB | B’s UI/API build |

**Database evidence:** `DentalLabOs_Dev` and `DentalLabOs_Test` both have 78/84 migration history entries and end at `20261108161343_M101_QualityIntelligence`. The main checkout’s latest migration is `20261107115627_M97_LabDigitalTwin`; its `twin` schema is **absent** in Dev and present in Test only because the A integration run added it. `DentalLabOs_Dev` has 9,302 users / 8,732 orgs / 5,809 cases (synthetic E2E residue). Demo DB has 2 users / 1 org / 8 cases.

**Consequence:** a claim such as “feature 24 exists” is true in B and in the installed app, but false in A. Every feature section below therefore states its **source** (`A`, `B`, or `A+B`). Scores are for the **best implementation available anywhere in the repository**, with release-integrity gaps reflected in Integration/Production dimensions. They are **not** a claim that the main checkout can run the feature today.

### 1.2 Evidence hierarchy used

1. Source code and DI wiring (authoritative).
2. Executed build/test results and runtime browser/network evidence (authoritative for what ran).
3. Database schema/migration state (authoritative for persistence).
4. Existing product docs/screenshots only as corroboration, never as sole proof.
5. For behavior not executable in this environment, the limitation is stated as **Not Verified**, not assumed.

### 1.3 Commands actually executed

| Command | Where | Result |
|---|---|---|
| `dotnet build DentalLab.slnx` | A | **Success, 0 warnings, 0 errors** (exit 0) |
| `dotnet test DentalLab.UnitTests` | A | **357/357 passed** (exit 0) |
| `dotnet test DentalLab.ArchitectureTests` | A | **10/10 passed** (exit 0) |
| `dotnet test DentalLab.IntegrationTests` | A | **506 passed / 108 failed / 614 total**, 6m18s, exit 1 |
| `npm run check:i18n` | A | **3,171 keys × 4 locales, 0 problems** (exit 0) |
| `npm run build` | A | **Failed** — 8 test files cannot resolve `vitest`; tsc exits 2 |
| `npm run test:unit` | A | **Failed** — `vitest` binary missing in this checkout’s node_modules |
| `dotnet build DentalLab.slnx` | B | **Success, 0 warnings, 0 errors** (exit 0) |
| `dotnet test DentalLab.UnitTests` | B | **378/378 passed** (exit 0) |
| `dotnet test DentalLab.ArchitectureTests` | B | **10/10 passed** (exit 0) |
| Targeted AI/3D integration tests (8 classes) | B | **62/62 passed** in 15s (exit 0) |
| Full integration suite | B | **408 passed**, then **test host crashed / run aborted**; exit 1 — not a green full suite |
| `npm run build` | B | **Success**; Vite warns index chunk 2,225.22 kB (gzip 594.04 kB) |
| `npm run typecheck` | B | **Pass** (exit 0) |
| `npm run check:i18n` | B | **4,329 keys × 4 locales, 0 problems** |
| `npm run test:unit` | B | **27/27 passed** (`vitest run src/studio`) |
| Browser runtime | A/B | 19 A screenshots + 8 B screenshots; console/network captured; 401 race and Twin 500 observed |

### 1.4 Final quality-control statement

- Every one of the 50 features appears exactly once in the matrix (Chapter 20).
- No feature is called complete because a table/endpoint/page exists.
- Mock/UI-only and “deterministic but named AI” are called out explicitly.
- No source code was modified; only `docs/audits/**` was written.
- The report distinguishes **implemented**, **available in installed build**, **merged to main**, and **production-ready**.

---

## 2. Repository Inventory

### 2.1 Solution and projects

`DentalLab.slnx` contains 7 projects:

| Project | Type | Role |
|---|---|---|
| `src/DentalLab.Domain` | Class library | Entities, value objects, domain rules, numbering, concurrency/errors |
| `src/DentalLab.Application` | Class library | Use cases, ports, DTO/read models, validators, AI/tool contracts |
| `src/DentalLab.Infrastructure` | Class library | EF Core/SQL Server, stores, file store, identity, outbox/jobs, PDF/mesh, AI provider stub |
| `src/DentalLab.Api` | ASP.NET Core Web API | Minimal API slices, auth middleware, problem+json, health, OpenAPI (dev) |
| `tests/DentalLab.UnitTests` | xUnit | Domain/algorithm tests |
| `tests/DentalLab.ArchitectureTests` | xUnit | Dependency/file-storage/token guardrails |
| `tests/DentalLab.IntegrationTests` | xUnit + WebApplicationFactory | Real SQL, real services, endpoint/tenant/authz tests |

An eighth project, `tests/DentalLab.DrillTests`, exists on disk but is **not in the solution** (drill/rehearsal tests). B keeps the same solution structure.

### 2.2 Quantitative inventory

| Metric | A (master) | B (feature worktree) |
|---|---:|---:|
| Backend `.cs` source files (excl. bin/obj) | **512** | **592** |
| Backend source lines | **239,255** | **278,538** |
| API endpoint mappings (`MapGet/Post/Put/Patch/Delete`) | **548** | **593** |
| Migrations (excl. Designer/Snapshot) | **63** | **67** |
| EF-configured tables (`ToTable`) | **132** | **148** |
| Schemas | **24** | **24** |
| Frontend pages | **58** | **65** |
| Frontend TS/TSX/CSS files | **108** | **117** |
| Frontend source lines | **64,087** | **74,918** |
| Playwright E2E spec files | **87** | **94** |
| Mock E2E spec files | **45** | 45+ |
| Integration test source files | **113** | **121** |
| Unit test source files | **15** | **19** |
| Docs files | **2,022** (1,602 md, 415 png, 70.1 MB) | **2,127** (510 png) |
| Locales / keys | **4 / 3,171** | **4 / 4,329** |

### 2.3 Modules actually present

Domain/application modules: Analytics, Audit, Cases (including production, design, handoff, support, measurements), Catalog/Pricing, CRM/Clinics/Dentists, Dispatch/Shipments, Equipment/Maintenance/Workcells, Feedback, Files/DigitalAssets/Mesh, Finance/Invoices/Payments, Governance/Privacy/Retention/Risk, Identity/Membership/OTP/Skills/Leave, Import, Integration/Partner/Webhooks, Inventory/Lots/Reservations, Knowledge/TechDocs, Notifications, Ops/Health, Outbox/Jobs, Portal, Procurement/Supply, Quality/NCR/CAPA/Templates, Queue, Reviews, SaaS, Studio, Twin (A), Workbench, Workforce/Academy, AI, Intake/Documents/Workflows/Forecasting/QualityIntelligence (B only), Exceptions, Tenancy.

### 2.4 Branches, worktrees and release state

```
master                         0488c56  (current checkout; Twin untracked)
feature/product-suite-mp01-mp17 acf5eea  (proud-wolf worktree; installed app source)
master-complete
backup/master-local-pre-feature
calm-wolf worktree (detached, 19f5ad3)
```

B has **70 modified + 56 untracked** files. The most consequential untracked items are:

- MP23 Workflow Intelligence: `src/DentalLab.Application/Workflows/`, M98 migration, `WorkflowIntelligence.tsx`, tests.
- MP24 Document Intelligence: `src/DentalLab.Application/Documents/`, `Infrastructure/Documents/`, M99, `DocumentIntelligence.tsx`, tests, `PdfPig` package.
- MP25 Production Forecasting: `src/DentalLab.Application/Forecasting/`, M100, `ProductionForecasting.tsx`, tests.
- MP26 Quality Pattern Detection: `src/DentalLab.Application/QualityIntelligence/`, M101, `QualityIntelligence.tsx`, tests.
- Wiring changes in `DependencyInjection.cs`, `OperationsDbContext.cs`, `Program.cs`, `App.tsx`, `Directory.Packages.props`.

A’s `M97_LabDigitalTwin` is also untracked. Both worktrees therefore claim an `M97` migration with different timestamps, names, and snapshots. That is a **release-blocking divergence**, not a cosmetic Git issue.

### 2.5 Configuration, build and deployment assets

- `Directory.Build.props` (net10.0, nullable, implicit usings), `Directory.Packages.props` (central package versions), `global.json` (.NET SDK pin).
- `appsettings.json`, `appsettings.Development.json`, example dev secrets; JWT key and OTP pepper required at startup (fail-fast).
- `deploy/windows/`: `Publish.ps1`, `Install.ps1`, `Uninstall.ps1`, `Write-VersionManifest.ps1`, `Verify-Installation.ps1`, `Backup-Database.ps1`, `Restore-Verify.ps1`.
- `scripts/`: DB setup, E2E stack, roadmap generator/validator, gate verifier; `scripts/demo/` for the synthetic Demo tenant.
- **No `.github/`**. No CI workflow, no pipeline, no container build, no staging manifest.

---

## 3. Architecture Assessment

### 3.1 What the architecture actually is

A **modular monolith** with a clean-ish dependency direction:

```
Domain          ← no project dependencies
Application     ← Domain (ports + use cases + read models)
Infrastructure  ← Application (EF stores, file store, identity, outbox/jobs)
Api             ← Application + Infrastructure (minimal API slices)
Tests           ← all
```

There is no microservice split, no message broker, no distributed cache, and no separate worker process. Background work is an in-process `OutboxRelay` + `JobRunner` hosted service; at-most-once semantics rely on SQL rows and row version/claim logic.

### 3.2 Strengths

1. **Domain boundaries are real.** Case/production/quality/inventory/finance/design/review entities are separated by schema and module namespace; each business operation has one owning application service (e.g., receipts in `ReceivingService`, subscriptions in `SaasSubscriptionService`, mesh analysis in `MeshAnalysisService`).
2. **Ports and stores are explicit.** Application defines store interfaces; Infrastructure implements them with EF Core. This makes integration tests able to use real services and SQL.
3. **Tenant isolation is fail-closed at the data layer for most tenant roots.** `OperationsDbContext` applies `HasQueryFilter` to cases, clinics, catalog, inventory, quality, files, reviews, notifications, etc.; `MembershipScopeMiddleware` opens an AsyncLocal tenant scope only after re-checking membership status, token version, org status, and portal scope. Cross-org reads use blind 404s in services.
4. **Authorization is permission-based and server-enforced.** 77 distinct endpoint policy strings; service-level `.Has(...)` checks; portal ceiling (`portal.read`, `portal.orders.create` only); owner bypass explicit and audited. Hidden UI is not treated as security.
5. **Transactional consistency is considered.** Business writes add audit/outbox/notification rows in the same unit of work; audit failure fails the operation; dedupe keys/row versions/idempotency keys are used in notifications, jobs, invoices, mesh analysis, compare, etc.
6. **Error contract is uniform.** Problem+json with stable `code`, localized `title`, `correlationId`, optional field errors. Server-side localization via `ApiLocales`/`ErrorTitles`.
7. **Domain algorithms are real where claimed.** FDI/Universal/Palmer numbering, STL/OBJ/ASCII-PLY parsing, mesh topology, BVH nearest-surface comparison, Dijkstra surface paths, Wilson/Katz statistics, PDF/DOCX extraction (B), and deterministic tool routing (B) are real code, not mock.

### 3.3 Structural weaknesses

1. **God services and god pages.** Examples: `TwinService` 1,152 lines, `ReviewService` 1,142 lines, `WorkflowIntelligenceService` 51 KB, `DocumentIntelligenceService` 51 KB, `CaseDetail.tsx` 213.8 KB, `Studio.tsx` 202.7 KB, `layout.tsx` 98.8 KB, `Home.tsx` 89 KB, `strings.ts` 672.8 KB. This raises change risk, makes review difficult, and produces inconsistent UX.
2. **API slice files are large and mixed.** `CaseEndpoints.cs` contains cases, tasks, tickets, inspections, handoffs, comments, operations, views, and quality summary. There is no per-use-case module boundary inside the API.
3. **No workflow/automation domain.** `Case.WorkflowVersion` is an integer snapshot stamp, not a workflow definition. `workflow.*` and `automation.*` permissions exist with no enforcing domain. This is the root cause of features 28/30/35 being absent.
4. **No AI runtime.** `IAiProvider` exists but is registered and **never called**. B’s Copilot is a deterministic intent router over typed tools; there is no external model, local inference runtime, embeddings, or vector store. The abstraction is dead wiring.
5. **Branch context is not a security boundary.** `Membership.BranchId` and JWT `branch` exist, but no store or endpoint filters reads/writes by the caller’s branch. Branch is a routing/reporting dimension only. Feature 43 must not be sold as branch-level isolation.
6. **Two product states / migration divergence.** A has `M97_LabDigitalTwin`; B has `M97_CaseIntake`…`M101_QualityIntelligence`. The installed app and Dev DB are B; the main checkout is A. `OperationsDbContextModelSnapshot` differs. A future `--migrate` from the wrong branch can create an incompatible schema or silently omit tables.
7. **No platform-admin boundary.** `platform.admin` exists but is unused by endpoints/services. Any org Administrator can manage its own SaaS subscription/overrides; there is no vendor control plane separation.
8. **Some “permissions” are decorative.** `workflow.read/manage/publish`, `automation.*`, `reports.schedule`, `reports.export`, `pricing.approve`, `shipping.claim-manage`, `downtime.record`, `finance.credit/refund`, `portal.approve` and others are in the catalog but have no enforcing route/service. This creates false confidence in authorization coverage.

### 3.4 Architecture maturity verdict

**Backend architecture:** mature modular monolith; strong domain isolation and authorization discipline; not yet enterprise-operable because of branch/migration drift and missing operational tooling.  
**Frontend architecture:** feature-rich but page-monolithic; a shared shell/design system exists, yet navigation, tables, tabs and personalization are duplicated across modules.  
**Overall:** **Functional Application → early Mature Vertical SaaS** (see Chapter 26), not an Enterprise-Ready Platform.

---

## 4. Backend Assessment

### 4.1 Layer health

| Layer | What is real | Gaps |
|---|---|---|
| Domain | 30+ modules, entities, invariants, state machines (case, task, NCR, CAPA, review, subscription), value objects/errors | Some free-text fields where structured IDs would be safer (observation item, NCR category, operation type); no workflow definition model |
| Application | 200+ services/use cases, ports, read models, validators; deterministic AI tools (B) and statistical analytics (B) | God services; duplicated composition; some endpoints only thin wrappers; AI provider unused |
| Infrastructure | EF Core/SQL Server, 132/148 tables, 24 schemas, file store with sniffing, JWT/Identity, outbox/jobs, PdfPig (B) | No migration governance across branches; no retention/archival job; no external provider adapters |
| API | 548/593 mappings, problem+json, permission policies, rate limiting on auth, health, OpenAPI dev | Large slices; several endpoints lack explicit policy but rely on service checks; no public API docs; no business rate limits |
| Tests | 357/378 unit, 10 architecture, 614/600+ integration tests, 87/94 Playwright specs | A full suite not green (108 failures); B full suite crashes after 408; E2E not re-run in this audit; no load/fault/restore proof |

### 4.2 Service usage and dead code

- **Real call chains** exist for cases, production, quality, inventory, finance, dispatch, procurement, design, reviews, notifications, portal, SaaS, partner, analytics.
- **Dead/unused seams** found:
  - `IAiProvider` / `LocalDeterministicAiProvider`: registered, not called by either copilot or legacy AI endpoints.
  - `workflow.*`, `automation.*`, `reports.schedule`, `reports.export`, `pricing.approve`, `shipping.claim-manage`, `downtime.record`, `portal.approve`: catalog-only, no route/service enforcement.
  - `operations/metrics` endpoint: exists in A, not called by frontend.
  - `acknowledgment-required` notification event: declared, no producer.
  - `Case.WorkflowVersion`: persisted integer, not tied to a definition.
- **No TODO/FIXME/HACK/NotImplementedException** in source (0 matches) — but absence of TODO does not mean completeness; missing product capabilities are simply absent.

### 4.3 API surface

- Versioned prefix `/api/v1`; groups are resource-oriented (`/orgs/{orgId}/...`, `/portal/...`, `/partner/v1/...`).
- Pagination/filtering/sorting exist for cases, tasks, invoices, inventory, equipment, suppliers, shipments, documents (B), etc.
- Error/status behavior is problem+json; 401/403/404/409/422 are distinguished; concurrency conflicts map to 409.
- File download is authorized and streamed; assets are tenant-keyed; MIME sniffing includes STL/OBJ/PLY/GLB.
- **No** global search endpoint; command center fans out to 12 list endpoints client-side.
- **No** public OpenAPI in Production; `MapOpenApi` only in Development.
- **No** OAuth/OIDC for partners; partner credentials are hashed API keys with scopes; webhooks are simulated.

### 4.4 Backend completion estimate

| Question | Answer |
|---|---|
| Features with a complete backend use case | ~24 of 50 (cases/production/quality/inventory/finance/portal/files/design/review/analytics/equipment/procurement/shipment/partner/governance/security core) |
| Features with backend but incomplete business logic | ~15 (SaaS, partner webhooks, AI, forecasting, document, workflow, Twin, branding-adjacent, notifications) |
| Features with only data model/foundation | 2 (automation advisor, approval records without engine) |
| Features with no backend at all | 3 (scheduler, visual workflow builder, branding) |
| Biggest backend risks | branch/migration divergence; test-suite isolation; missing provider adapters; nested god services |

---

## 5. Frontend Assessment

### 5.1 Structure

- React 19 + Vite 7 + React Router 7; Tailwind 4 with a large custom token layer in `index.css`; Three.js lazy-loaded only on 3D routes.
- 52 nested org routes + auth/public/portal routes; 12 lazy-loaded heavy workspaces (Studio, Design, Mesh, Precision, Comparison, Review).
- API client: memory-only access token, HttpOnly refresh cookie, CSRF bootstrap, single-flight refresh, problem+json code localization, language header.
- State: React hooks and per-page state; no global store. Persistence is device-local (`localStorage`) for layout/nav/academy/dashboard/views plus server `MemberHomeLayout` for shortcuts and `task-views` for queue views.
- No frontend error boundary per page; errors are inline `ErrorBox`/`Section`-level. Page-level failure can leave a blank shell (observed during session restore).

### 5.2 Real vs mock

- All production pages call real APIs; no hardcoded operational datasets were found in the audited pages.
- Mock specs exist only under `frontend/e2e-mock` and use Playwright route interception; they are test fixtures, not shipped mock data.
- Some content is **authored static content**: Academy lessons/tour text, landing marketing copy, event templates (client-side), and sample geometry in Studio (`Load sample`) labeled as illustrative.
- Some pages are **composed but empty** because the synthetic org lacks data; that is not evidence of missing APIs.

### 5.3 Frontend completion estimate

| Question | Answer |
|---|---|
| Features with real pages and real API calls | ~40 of 50 |
| Features with real component but missing workflow | ~7 |
| Features with no UI | 3 (scheduler, visual workflow builder, branding controls) |
| Features UI-only | 0 |
| Most complete UX | Review Room, Design Workspace, Case Detail, Precision Measurement, Mesh Intelligence, Clinic Portal, Analytics, Copilot, Quality Intelligence, CAD/CAM |
| Weakest UX | Cases (permanent wizard + duplicated filters), Navigation (duplicate entries, 40+ destinations), Twin (500 in A, no spatial view), Job Pack (no operations/PDF), Clinic collaboration |

### 5.4 Build and typecheck

- **A:** `npm run build` fails. `tsc --noEmit` includes `*.test.ts` files but this checkout’s `node_modules` lacks `vitest`; 8 TS2307 errors. `npm run test:unit` fails with “vitest is not recognized”. This is an environment/install completeness defect, but it means the canonical frontend gate does not pass in the audited checkout.
- **B:** `npm run typecheck` passes; `npm run build` passes (Vite warns about 2,225 kB index chunk); `npm run test:unit` 27/27 passes.

---

## 6. UI/UX Assessment (summary; details in companion file)

### 6.1 What looks genuinely premium

- **Case Detail:** dense but professional; status lifecycle, operations overview, blockers/next actions, tabs, timeline, evidence links.
- **Review Room:** real 3D model, surface anchors, participants/presence, threaded comments, assignment, close/reopen; visually coherent and domain-specific.
- **Design Workspace:** overview + design brief + teeth + revisions/review/handoff; a real workflow surface, not a generic form.
- **Precision Measurement / Mesh Intelligence / Model Comparison:** technical data density handled with cards, tabs, provenance, limitations; strong “expert tool” feel.
- **Analytics / Quality Intelligence / Forecasting:** explicit metric definitions, intervals, data-as-of, limitations; unusually honest for a SaaS dashboard.
- **Clinic Portal:** clean, responsive, RTL-aware, real order wizard and case tracking.

### 6.2 What still looks CRUD/templated or inconsistent

- **Cases page:** “New case” wizard is permanently expanded above the list; two “Search” labels; duplicate “Cases” heading; saved-view controls feel bolted on. The primary task (find/open a case) is below the fold.
- **Navigation:** 40+ destinations in one long sidebar; duplicate entries across Recent/Pinned/groups (e.g., Copilot appears in Recent, Workspace and grouped nav; Home appears twice; Intake appears twice in B). No skip link. At 900px height the nav is longer than the viewport.
- **Dashboard default order:** Needs Attention → onboarding hint → Mobile sign-in → setup → shortcuts → KPIs; a first-time executive sees onboarding and OTP before KPIs. “Mobile sign-in” is a setup task, not an executive widget.
- **Twin:** in A the page is a 500 error against the installed DB; even in code it is a physical membership tree, not a spatial twin.
- **Tables/pagers/tabs:** 13 hand-rolled tablists and 10+ hand-rolled pagers; only Notifications uses the shared `Pager`; 3 pages use `.table-scroll`, so table adaptation is inconsistent.
- **Density/touch:** 214 occurrences of `min-h-[36px]` vs 238 `min-h-[44px]`; dense Studio/admin controls are below the 44px touch target floor.
- **Localization:** Persian/German/Arabic strings are broad, but Studio/Finance/Governance still contain untranslated literals and forced `en-US` formatting; currency is raw amount + code; backend validation/email/PDF bodies remain English.
- **Accessibility:** global focus ring, semantic headings, dialog roles, Escape/focus return; gaps: no skip link, dialog/drawer do not fully trap Tab, command palette lacks combobox/aria-activedescendant, some icon buttons lack labels.

### 6.3 Visual verdict

The product is **not** a generic admin template. It has a distinct dental-lab identity (dark rail, precise typography, clinical data density, 3D workbenches, review/measurement surfaces). However, it is **not yet visually consistent end-to-end**: the newest AI/analytics pages are calmer and better structured than some older operational pages, and navigation/personalization still feel assembled rather than designed as one system.

---

## 7. Database Assessment

### 7.1 Schema footprint

- **A:** 132 EF-configured tables across 24 schemas; 63 migrations. **B:** 148 tables across 24 schemas; 67 migrations. Schemas: `analytics, audit, billing, cases, catalog, crm, dispatch, documents (B), equipment, files, governance, identity, import, integration, inventory, knowledge, notifications, org, platform, procurement, quality, reviews, saas, studio, twin (A)`.
- Every tenant root has `OrgId`; most have global query filters. `RowVersion` is used for optimistic concurrency on mutable aggregates; notifications/dedupe and forecast/mesh/comparison have unique indexes.
- Audit is append-only at application level (`AuditEvents` unique `EventId`); no hash chain/DB trigger/WORM.
- Files: metadata in SQL, bytes in local file store; soft delete metadata + byte removal once unlinked; SHA-256/version chain.
- Inventory: append-only stock ledger; derived balances; lot/expiry as fields on movements/reservations, not a separate lot master.
- No temporal tables, no partitioning, no archival/retention job, no full-text index (document search is SQL `Contains`, B adds extracted text blocks).

### 7.2 Data integrity findings

- Cross-schema references are often Guid + service re-check rather than DB FKs (ADR-0008). This is intentional for module decoupling but increases orphan risk; tests assert some, not all.
- `Organization` is a tenant root; `Branch` is not enforced as a row-level security boundary.
- `Case.CaseLines` snapshots preserve price/shade/material at transaction time; revisions preserve prior header/lines. Good.
- Notifications use `RecipientUserId` (user, not membership); membership re-check hides inbox after removal. Good.
- `QualityHold` enforcement is limited: it blocks export packages, but not production task start, inspection, shipment, or portal operations. This is a significant real-world gap.
- Migration chain is divergent across branches (M97 collision), making schema provenance ambiguous. This is the #1 database risk.

### 7.3 Query/performance

- Most stores page and filter server-side; indexes exist for common filters. Analytics caps rows; mesh/compare cap samples. Good.
- No measured query plans/load tests in this audit; the 15 GB Test DB and large E2E residue make full drills impractical.
- Heavy pages fan out many requests (Home 28 hooks; Command Center 12 parallel searches); no aggregation endpoint. At scale this will need BFF/read models.

---

## 8. API & Integration Assessment

### 8.1 API quality

- **Strong:** stable `/api/v1`, typed DTOs, FluentValidation, problem+json, 401/403/404/409/422 semantics, tenant IDOR tests, correlation IDs, rate limits on auth, security headers.
- **Weak:** no unified search; no API docs for consumers; no deprecation policy; no business rate limits; no idempotency contract documented per endpoint; no pagination envelope standard across all lists; large endpoint slices.
- Partner API is versioned (`/api/v1/partner/v1`), scoped credentials, SHA-256 key hashes, constant-time compare, webhook history/retry bookkeeping. Webhooks are **simulated** (`DeliveredSimulated`), no HMAC signing, no automatic retry worker (manual `ProcessDeliveries`), no OAuth/mTLS.
- External integrations: only `FileBased` and simulated `TestAdapter`; CAD/CAM, DICOM, carrier, email/SMS, billing providers absent.

### 8.2 Frontend ↔ backend integration

- Real API calls were traced for every major page; no mock fallback in production.
- Observed runtime defect: on hard navigation/reload, `effective-permissions` is called before the silent refresh completes and returns **401**; the page then recovers. In the captures, **36/36 A failures and 9/9 B failures were this 401** (roughly one to two per hard navigation). It is a transient auth-bootstrap race, not a permanent data leak, but it creates console/network noise and can surface widget-level errors.
- Observed runtime defect: A’s `/twin` endpoints return **500** against the installed Dev DB because the `twin` schema is absent and the DB is on B’s M101 chain. This is migration drift, not a UI bug.
- Deep links generally work; the app uses `?caseId=`/`?section=`/`?draft=` patterns; selected filters are URL-backed on Cases/Queue.

---

## 9. Testing Assessment

### 9.1 Executed evidence (summary)

| Suite | Count | Result | Interpretation |
|---|---:|---|---|
| A Unit | 357 | **Pass 357** | Domain/algorithm health is good |
| A Architecture | 10 | **Pass 10** | Dependency/file/token guardrails hold |
| A Integration | 614 | **Pass 506 / Fail 108** | Not green; failures cluster across modules |
| B Unit | 378 | **Pass 378** | AI/forecast/quality math tests pass |
| B Architecture | 10 | **Pass 10** | Same guardrails |
| B targeted AI/3D | 62 | **Pass 62** | Copilot, Intake, Workflow, Documents, Forecast, Quality, Presentation, CAD/CAM tests pass in isolation |
| B full Integration | 600+ | **408 pass then host crash** | Not a completed run |
| A Frontend unit | 1 file / 8 test files | **Blocked** | vitest missing in checkout |
| B Frontend unit | 27 | **Pass 27** | Studio geometry tests |
| A i18n | 3,171×4 | **Pass** | Parity clean |
| B i18n | 4,329×4 | **Pass** | Parity clean |

### 9.2 Why A’s 108 failures are not simply “product bugs”

Representative failures:

- `WorkforceAcademyTests.Course_Revisions_Are_Immutable_And_Enrollments_Pin` — “organization … was not found” after creating it.
- `ModelComparisonTests.Workspace_exposes_structured_revision_fields_and_review_context` — same `[not-found] organization`.
- `M04IdentityTests.Parallel_Accept_Race_Yields_Single_Membership` — “Sequence contains more than one element” while creating a user with a duplicate email.
- `WorkbenchTests`, `TaskPriorityTests`, `TaskCommentTests`, `SupplyChainTests`, `ShipmentTests`, `SaasPlatformTests` — cluster around fixture org/membership not found or duplicate rows.

Two representative failing tests (`WorkforceAcademyTests.Course_Revisions...` and `WorkbenchTests.Overview_Reflects_Own_Assignments_Only`) **passed when run alone**. This is strong evidence of **cross-test database reset/ordering contamination**, not necessarily 108 independent product regressions. It is still a real release-blocking test-infrastructure defect: the suite cannot be trusted as a gate until fixed.

### 9.3 What is missing from testing

- Full Playwright gate was **not** re-run in this audit; 94/87 specs exist and historical docs claim green runs, but that is not fresh proof.
- No load/soak test, no fault injection, no multi-instance concurrency proof, no real backup/restore on production-size data, no restore of file store, no MFA/SSO tests, no browser accessibility pass on all routes.
- AI tests validate deterministic tools/statistics, **not** model quality (no model exists).
- No test for share-link expiry/branding/billing because those features do not exist.
- Test DBs contain large synthetic residue (Test_E2E 1,025 users / 933 orgs; Dev 9,302 users), which makes isolation/reset harder and increases flakiness.

---

## 10. Security Assessment

### 10.1 Verified controls

- ASP.NET Identity password policy: 10+ chars, upper/lower/digit, confirmed email, unique email; lockout 5 failures/10 min.
- JWT HS256, 15-minute access token, in-memory only on client; refresh token 32 random bytes, hashed at rest, 14 days, HttpOnly/Secure/SameSite=Strict cookie scoped to `/api/v1/auth`; rotation + reuse-family revocation; CSRF on refresh/logout; single-flight refresh.
- TokenVersion revocation on suspend/remove/role change; password reset revokes all refresh tokens; suspended org writes blocked.
- Permission policies at endpoints + service-level re-checks; portal ceiling; blind 404; explicit OrgId checks; tenant query filters; IDOR tests.
- File upload allowlist, magic-byte/structural sniffing, 200 MB limit, tenant-prefixed keys, authorized streaming, sanitized names.
- Security headers, no-store, CSP (dev includes `unsafe-eval` for tooling), rate limiting on auth, correlation IDs, audit redaction.
- Audit append-only app-level; outbox audit failure fails the business operation; export capped 2,000 rows with `audit.export`.

### 10.2 Gaps

- **No MFA/TOTP/WebAuthn, no SSO/SAML/OIDC, no SCIM, no password history/expiry, no device/session list or per-session revoke, no asymmetric JWT/key rotation, no secret vault.** These are Enterprise requirements and are absent, not “blocked by code”.
- `ai.read`/`ai.execute` are **not** in seeded Administrator permissions; only the owner bypass (or a custom role) can use AI. Non-owner admins see AI pages as unavailable.
- `platform.admin` is unused; no vendor/control-plane separation.
- Branch is not an authorization boundary; a member assigned to Branch A can read Branch B with org permissions.
- `QualityHold` does not block production/inspection/shipment; holds are advisory except export.
- No tamper-evident audit (no hash chain/signature/WORM), no retention enforcement, no legal-hold enforcement, no audit purge.
- No external penetration test, no vulnerability scan, no dependency audit evidence in this run.
- **Not Verified:** MFA/SSO/pen-test/backup encryption because they do not exist or were not run.

---

## 11. Production Readiness Assessment

| Area | State | Evidence |
|---|---|---|
| Build | A 0/0; B 0/0 | `dotnet build` both |
| Release artifacts | Windows publish/install/uninstall/verify scripts | `deploy/windows/*` |
| Installer | Un signed; no upgrade path (Install refuses existing install) | `Install.ps1` header/comments |
| CI/CD | **None** | no `.github/`, no pipeline |
| Environments | Dev/Test/Demo/Test_E2E local SQL only; **no staging/production** | DB list, docs |
| Migrations | Explicit `--migrate`; additive only; branch divergence | `Program.cs`, migration folders |
| Rollback | Forward-fix only; no automated DB rollback | docs/scripts |
| Backups | Scripts with CHECKSUM/COMPRESSION/VERIFYONLY + restore verification on scratch DB | `Backup-Database.ps1`, `Restore-Verify.ps1`, batch-99 docs |
| Restore proof | Scratch small DB only; no 15 GB/real-data or file-store consistency proof | batch-99/batch-109 docs |
| Monitoring | Serilog console/file + correlation + OTel console in Dev; no OTLP/Prometheus/dashboards/alerting | `Program.cs`, `Diagnostics.cs` |
| Health | `/health/live`, `/health/ready` (SQL, filestore write, outbox lag); no pending-migration check | `Program.cs` |
| Incident/support | Docs/checklists; no named owner or on-call | batch-99/109 |
| Customer readiness | Pilot/UAT docs; **CONDITIONAL NO-GO** | batch-99 go/no-go |
| Reproducibility | **Broken** — installed app built from dirty B tree; M98–M101 untracked; A/B migration IDs collide | git status + DB history |

**Verdict:** technically deployable to a single trusted Windows lab; **not** production-ready for customer data or multi-tenant SaaS. This is consistent with the project’s own `CONDITIONAL NO-GO`.

---

## 12. Detailed Feature Audit 01–10

> Notation: **A** = main checkout, **B** = feature worktree/installed build, **A+B** = same implementation in both. Scores are 0–100 per dimension; overall uses the weights in Chapter 20. “Source” in each heading indicates where the feature is actually available.

### Feature 01 — Enterprise Experience Redesign

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 76.5 · **Confidence:** High

**A. Actual implementation.** Shared application shell, typographic scale, page headers, cards/sections, status pills, skeletons/errors, responsive rail/bottom nav, and a consistent dental-lab visual language. 48 of 58 pages in A use the shared `Page` component; B adds more AI/analytics pages. The redesign is real but incremental: the implementation inventory describes a narrow wave of page eyebrows plus shared CSS/title/table changes, not a wholesale restyle.

**B. Backend.** No feature-specific backend. Supporting auth/membership/org endpoints and `MemberHomeLayout` power the shell. No new tables for design.

**C. Frontend.** `components/ui.tsx` (`Page`, `Section`, `Pill`, `StatusText`, `Empty`, `ErrorBox`, `Timeline`, dialogs, pager), `components/layout.tsx` (shell/nav/drawer/command palette), `index.css` (tokens, typography, tables, focus), `App.tsx` (routes). Pages use real APIs; no mock data.

**D. UI/UX.** Strong typography, spacing and clinical density on the best pages; consistent light/dark and accent tokens. Gaps: 10 pages bypass `Page`; no breadcrumb system; sidebar/nav duplication; Cases page still dominated by a permanent wizard; pages vary from premium to CRUD-like.

**E. Actual workflow.** Login → org shell → navigate grouped modules → use real pages → responsive mobile/tablet shell. The shell itself is operational.

**F. Testing.** Indirect E2E: `app-shell.spec.ts` (5), `shell.spec.ts` (4), `accessibility.spec.ts` (2), `batch107.spec.ts` (4). No dedicated MP01 spec remains; visual evidence in `docs/product/enterprise-experience-redesign/evidence`. Fresh browser screenshots: `docs/audits/evidence/current-home-1440.png`, `current-cases-1440.png`, etc.

**G. Problems.** Duplicate search inputs in the sidebar (module filter + command trigger) create visual ambiguity; nav duplicates Recent/grouped items; no skip link; some pages are >200 KB monoliths; design migration is uneven.

**H. Remaining work.** Enforce one page-template system across all routes; dedupe navigation/search; add breadcrumbs/skip link; reduce page monoliths; complete dark/RTL visual regression.

**I. Evidence.** `frontend/src/components/ui.tsx`, `layout.tsx`, `index.css`, `App.tsx`; `docs/product/enterprise-experience-redesign/*`.

**J. Final assessment.** Backend 80 · Frontend 80 · UI/UX 70 · DB 80 · Integration 80 · Tests 60 · Security 100 · Production 70. Genuine redesign, not a template; still incremental and inconsistent.

---

### Feature 02 — Adaptive Navigation & Workspace

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 74.0 · **Confidence:** High

**A. Actual implementation.** One `NAV_GROUPS` registry drives sidebar, icon rail, mobile drawer and search; 8 groups and ~40 destinations; role/permission filtering for many destinations; landing preference; pins (max 6), recents (8 per org, 24 stored), favorites (cases/clinics, max 12), quick actions; collapse state; mobile drawer with focus return; keyboard shortcut Ctrl/Cmd+K.

**B. Backend.** `MemberHomeLayout` entity + `HomeLayoutService` + `GET/PUT /memberships/{id}/home` for server-persisted shortcut IDs; effective permissions endpoint. Navigation itself has no server preference store.

**C. Frontend.** `layout.tsx`, `navMeta.ts`, `Account.tsx`, `Home.tsx`, `auth/gate.tsx`; keys `dl.navLanding`, `dl.navRecent`, `dl.navFavorites`, `dl.navPins`, `dl.navCollapsed`, `dl.dashboard`.

**D. UI/UX.** Excellent responsive breakpoints (<768 bottom nav, 768–1280 rail, ≥1280 sidebar), RTL-aware drawer, 44px targets, `aria-current`, `aria-expanded`, focus return. Gaps: duplicated items across Recent/Pinned/groups; no workspace presets; no server sync; only ~14 destinations are explicitly permission-gated in the shell, the rest rely on server 403; drawer does not fully trap Tab.

**E. Actual workflow.** Login → land on preferred module → pin/favorite → recent history → quick actions → mobile bottom nav/drawer. Real and usable.

**F. Testing.** `mp02.spec.ts` (4), `batch107.spec.ts` (4), `navMeta.test.ts`, `HomeLayoutTests`; E2E nav scope. Fresh screenshots show sidebar duplication.

**G. Problems.** “Adaptive” is role/device-adaptive, not workspace-adaptive; no branch/context switcher (deliberate); no server sync; duplicated nav labels in B; long unscrollable-looking rail at 900px height.

**H. Remaining work.** Dedupe destinations; add workspace presets and server preference sync if product wants true workspaces; improve focus trap/skip link; add branch context only if branch becomes a security boundary.

**I. Evidence.** `frontend/src/components/layout.tsx:220-300`, `navMeta.ts`, `Account.tsx`; `docs/product/adaptive-navigation-workspace/*`.

**J. Final assessment.** 80 · 80 · 60 · 80 · 70 · 70 · 90 · 70.

---

### Feature 03 — Global Command Center

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 77.5 · **Confidence:** High

**A. Actual implementation.** Real Ctrl/Cmd+K palette with 12 entity providers (cases, clinics, catalog, tickets, invoices, assets, equipment, inventory, suppliers, partners, knowledge docs, courses), 250 ms debounce, cancellation, scope chips, exact-identifier priority, recent/pinned/favorite suggestions, 6 navigation quick commands, partial-source warning, wide mobile bottom sheet.

**B. Backend.** No unified search endpoint; each provider calls existing permission-guarded list/search endpoints (`/cases`, `/clinics`, `/catalog/items`, ...). No server index/ranking.

**C. Frontend.** `layout.tsx` `CommandPalette` (~700 lines); real `api()` fan-out; `navMeta` suggestions. No mock.

**D. UI/UX.** Fast, keyboard navigable (Arrow/Home/End/Enter), 44px targets, scope chips, mobile sheet. Gaps: no combobox/`aria-activedescendant`, background not fully inert, no mutating commands, no permission preview before fan-out; 12 requests per query can be expensive.

**E. Actual workflow.** Ctrl/Cmd+K → type ≥2 chars → results by entity → exact identifier jump → open record/module. Real.

**F. Testing.** `command-search.spec.ts` (6), `mp03.spec.ts` (5), `navMeta.test.ts`; E2E. No server search performance test.

**G. Problems.** Client fan-out, not a true search index; limited user roles may trigger several 403s; no natural-language/AI layer (by design); results are capped at 5 per source.

**H. Remaining work.** Server-side unified search if data volume grows; permission-aware provider prefilter; command registry with parameterized/mutating commands + confirmation/audit; combobox semantics.

**I. Evidence.** `frontend/src/components/layout.tsx` CommandPalette; `docs/product/global-command-center/*`.

**J. Final assessment.** 70 · 90 · 80 · 70 · 80 · 80 · 80 · 70.

---

### Feature 04 — Personalized Executive Dashboard

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 73.5 · **Confidence:** High

**A. Actual implementation.** Home dashboard registry of 15 widgets (`dashboardWidgets.ts`), full vs restricted defaults (15 vs 10), local layout persistence (`dl.dashboard`, versioned, unknown IDs dropped), customize mode with add/remove/up-down reorder, save/cancel/reset, “As of” timestamp, per-widget error isolation, 28 data hooks/26 endpoints.

**B. Backend.** All metrics come from real authorized list/summary endpoints; `MemberHomeLayout` stores shortcut IDs. No dashboard layout entity/endpoint.

**C. Frontend.** `Home.tsx` (~89 KB), `dashboardWidgets.ts`, `ui.tsx`; real API. No mock.

**D. UI/UX.** Keyboard-accessible reorder (no drag-only), widget library, empty/error states, responsive stacking. Gaps: default order puts onboarding/OTP/setup before KPIs; “restricted” is inferred from a 403 heuristic, not roles; most widgets lack a `need` permission gate; no drag, no multiple saved dashboards, no server sync; heavy request fan-out.

**E. Actual workflow.** Login → Home → see attention/KPIs → customize → hide/reorder widgets → save → reload restores layout. Real.

**F. Testing.** `mp04.spec.ts` (2), `dashboardWidgets.test.ts` (6), `dashboard.spec.ts` (12), panel/blocked specs. No per-widget permission matrix test.

**G. Problems.** Not truly role-specific; users can see a widget that then 403s; executive hierarchy is weak; no financial KPIs on Home by design; no server persistence.

**H. Remaining work.** Server role/widget contract; per-widget permission declarations; better default order (KPIs/attention first); drag and multiple views if needed; reduce fan-out/lazy-load.

**I. Evidence.** `frontend/src/components/dashboardWidgets.ts`, `pages/Home.tsx`; `docs/product/personalized-executive-dashboard/*`; screenshot `current-home-1440.png`.

**J. Final assessment.** 80 · 80 · 60 · 80 · 70 · 70 · 80 · 70.

---

### Feature 05 — Intelligent Onboarding Academy

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 68.0 · **Confidence:** High

**A. Actual implementation.** 18 lessons in 6 journeys (start, cases, production, quality, inventory, equipment), permission-gated journeys, lesson reader, visit-based exercises validated against the shell route journal, multiple-choice knowledge checks with explanations, one 3-stop tour that survives navigation/reload, first-run Home hint, contextual Learn links, progress/versioning/dismissal. Formal workforce Academy (courses/requirements/assessments/equipment authorizations/acknowledgments) is separate and server-backed.

**B. Backend.** Product learning progress has no server entity; device-local `dl.academy`. Workforce backend: `TrainingCourse/CourseRevision/Enrollment/Assessment/EquipmentAuthorization/ProcedureAcknowledgment/TrainingRequirement`.

**C. Frontend.** `components/academyLearn.ts`, `academyTour.tsx`, `pages/Academy.tsx`, `LearnLink.tsx`; real APIs for formal workforce tabs. Lesson bodies/tour text are authored English strings.

**D. UI/UX.** Clear learning path, resume, locked journeys, accessible exercises/status. Gaps: hand-rolled tablist, English-only lesson bodies (titles/objectives localized), no geometric spotlight, no assignment workflow, progress not cross-device.

**E. Actual workflow.** Open Academy → choose journey → read lesson → complete a real navigation exercise/check → progress saved locally → formal courses/assessments separately. Real.

**F. Testing.** `mp05.spec.ts` (6), `academyLearn.test.ts` (10), `WorkforceAcademyTests`; E2E. No server progress test.

**G. Problems.** “Academy” is two products glued: local learning content and server workforce compliance; no assignment, no localized bodies, no cross-device progress.

**H. Remaining work.** Server-side learning records, localized lesson bodies, assignment/admin, richer tour, link lessons to formal requirements.

**I. Evidence.** `frontend/src/components/academyLearn.ts`, `academyTour.tsx`, `pages/Academy.tsx`; `docs/product/intelligent-onboarding-academy/*`.

**J. Final assessment.** 60 · 80 · 70 · 60 · 70 · 70 · 80 · 60.

---

### Feature 06 — Global Multilingual Experience

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 76.0 · **Confidence:** High

**A. Actual implementation.** Four locales (`fa`, `en`, `ar`, `de`), type-enforced parity, RTL for fa/ar, locale registry, Jalali dates for fa (Gregorian for others), localized counts/dates/times, terminology dictionary, backend problem+json titles localized from stable codes, language switcher, full RTL layout.

**B. Backend.** `ApiLocales` (query → X-Locale → Accept-Language → en), `ErrorTitles`, `ProblemFactory` adds `locale`. No `.resx`/RequestLocalization; backend validation text/email/SMS/PDF labels remain English by design.

**C. Frontend.** `i18n/strings.ts` (A 3,171 keys ×4; B 4,329 ×4), `lang.tsx`, `format.ts`, `errors.ts`, CSS logical properties, fonts Vazirmatn/Noto/Inter/Manrope. `check-i18n` passes 0 problems.

**D. UI/UX.** Strong RTL and Persian typography, localized nav/forms/errors, German overflow tested. Gaps: pre-paint language/direction not applied (Persian/RTL flash for en/de/ar); API client reads unscoped `dl.lang` while app writes user-scoped key; currency is raw amount+code; some forced `en-US`/`toLocaleString()` and untranslated literals in Studio/Finance/Governance/Precision; lesson bodies English; backend bodies English.

**E. Actual workflow.** Switch language → UI direction/typography/labels change → dates/counts localized → backend errors localized by code → reload keeps language (with flash). Real.

**F. Testing.** `locale.spec.ts`, `errors-i18n.spec.ts`, `locale.test.ts` (10), i18n gate. Ar/de browser content beyond key parity is not fully verified.

**G. Problems.** Pre-paint flash and locale-key inconsistency are correctness/UX defects; content (lessons, backend, currency) is not fully localized.

**H. Remaining work.** Pre-paint lang/dir; unify locale storage; translate lesson/backend bodies; Intl currency or documented raw-amount policy; scan/fix hardcoded strings.

**I. Evidence.** `frontend/src/i18n/*`, `src/DentalLab.Api/Localization/*`; `docs/product/global-multilingual-experience/*`.

**J. Final assessment.** 70 · 90 · 70 · 70 · 80 · 80 · 80 · 70.

---

### Feature 07 — Advanced Data Workspace

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 65.0 · **Confidence:** High

**A. Actual implementation.** Column registry with visibility/reorder/reset/mandatory columns for Cases and Queue; URL-backed filters; server paging; saved task views (server) and local FilterViews (Cases/Desk/Finance/Equipment/Notifications); task bulk actions with per-record results; filtered CSV exports with caps (cases 1,000; tasks 200; ledger paged); quick inspector panel; detail links.

**B. Backend.** `TaskSavedView` CRUD; `/tasks/bulk`; typed list filters/sorts for cases/tasks/invoices/inventory/equipment. No generic filter AST, export job, cross-module saved views, or grouping.

**C. Frontend.** `components/dataWorkspace.ts`, `dataWorkspaceUI.tsx`, `FilterViews.tsx`, `Cases.tsx`, `Queue.tsx`; real APIs.

**D. UI/UX.** Works well for Cases/Queue; keyboard-operable inspector/columns; mobile cards. Gaps: no grouping/multi-sort/aggregates, no column resize/pin/inline edit, no generic grid; 36px controls; only two modules.

**E. Actual workflow.** Open Cases/Queue → filter/sort → show/hide/reorder columns → save view/default → inspect → bulk task actions → export CSV. Real.

**F. Testing.** `mp07.spec.ts` (9), `dataWorkspace.test.ts` (7), `TaskSavedViewTests`, `TaskBulkTests`, `queue.spec.ts`.

**G. Problems.** “Advanced” applies to two modules only; local/server saved-view split is confusing; caps are synchronous; no grouping.

**H. Remaining work.** Generic workspace contract; grouping/multi-sort; server saved views for all modules; background exports; inline editing/detail panel parity.

**I. Evidence.** `frontend/src/components/dataWorkspace*`, `Cases.tsx`, `Queue.tsx`; `docs/product/advanced-data-workspace/limitations.md`.

**J. Final assessment.** 60 · 70 · 70 · 70 · 60 · 60 · 80 · 60.

---

### Feature 08 — Intelligent Notification Experience

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 75.5 · **Confidence:** High

**A. Actual implementation.** Persisted per-recipient inbox with 19 event types/6 categories, unread/read lifecycle, mark one/all/bulk, category/date/unread filters, day grouping, saved views, deep links to cases after authorized revalidation, bell with unread badge and last 5, mobile bell, dedupe key + unique index, recipient-scoped blind 404, suspended-org write block. Producers exist for case/task/QC/rework/review/ticket/workforce events.

**B. Backend.** `notifications.Notification` entity, `NotificationService` (Create/List/CountUnread/SetRead/MarkAllRead), endpoints `GET /notifications`, `/unread-count`, `PATCH /{id}/read`, `POST /read-all`, `perm:notifications.read`. No preference/mute/digest entity, no email/SMS/push provider, no archive/delete, no realtime.

**C. Frontend.** `pages/Notifications.tsx`, `notifications.ts`, `layout.tsx` bell; real API; event copy client-side localized.

**D. UI/UX.** Clear inbox, filters, bulk outcomes, actionable pill, responsive/RTL. Gaps: no preferences/channel controls, no realtime/polling, no archive/delete, no aggregation beyond day, 36px controls, one declared event has no producer.

**E. Actual workflow.** Business event → row written in same UoW → user opens inbox → filters/reads/marks all → deep link to case. Real for in-app only.

**F. Testing.** `mp08.spec.ts` (4), `notifications.test.ts` (4), `NotificationCenterTests`, `NotificationHardeningTests`, `NotificationParallelDedupTests`.

**G. Problems.** “Intelligent” is limited to event templates/filters; no delivery channels or fatigue controls; no realtime; no server preferences.

**H. Remaining work.** Preferences/mute/digest, archive/delete, push/email adapters if provider approved, SSE/WebSocket or polling, notification rules.

**I. Evidence.** `src/DentalLab.Application/Notifications/NotificationService.cs`, `Api/Endpoints/NotificationEndpoints.cs`, `frontend/src/pages/Notifications.tsx`; `docs/product/intelligent-notification-center/limitations.md`.

**J. Final assessment.** 80 · 80 · 70 · 80 · 80 · 70 · 80 · 60.

---

### Feature 09 — Enterprise Design System 2.0

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 78.5 · **Confidence:** High

**A. Actual implementation.** Central token layer (~185 tokens, ~86 semantic colors), light/dark/system, 3 accents, 3 densities, 3 font scales, script-aware fonts/leading, radius/shadow/elevation/z-index/motion tokens, focus ring, `Page`/`Section`/buttons/inputs/fields/pills/status/timeline/skeleton/empty/error/dialog/popover/confirm/reason/segmented/pager/file preview/language select. Reduced-motion support and 3D render-once behavior.

**B. Backend.** None required. Pre-paint theme/accent script in `index.html`.

**C. Frontend.** `index.css` (single owner), `components/ui.tsx`, `theme/*`, `i18n`; variants are class/tone overrides, not a formal variant API.

**D. UI/UX.** Coherent core identity, strong focus/empty/error/skeleton states, dark mode, motion. Gaps: 13 hand-rolled tablists, 10+ hand-rolled pagers, 214 36px controls, only 3 `.table-scroll` pages, hardcoded Studio/marketing colors, no icon tokens, partial migration.

**E. Actual workflow.** Theme/accent/density/font switch → persists → all pages adopt tokens; component reuse across modules. Real.

**F. Testing.** `appearance.spec.ts` (3), `typography.spec.ts` (2), `display.spec.ts`, `accessibility.spec.ts` (2), `pager.test.ts` (5); no mp09 spec.

**G. Problems.** Design system is a strong foundation but not enforced; duplication undermines consistency; pre-paint theme uses unscoped keys (same flash issue).

**H. Remaining work.** Migrate all tabs/pagers/tables to primitives; tokenize icons/colors; component docs/storybook or catalog; enforce lint/visual regression.

**I. Evidence.** `frontend/src/index.css`, `components/ui.tsx`, `theme/*`; `docs/product/design-system-2.0/*`.

**J. Final assessment.** 90 · 70 · 70 · 100 · 70 · 70 · 100 · 70.

---

### Feature 10 — Premium Responsive Experience

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 75.0 · **Confidence:** High

**A. Actual implementation.** Responsive shell with mobile topbar (<1024), bottom nav (<768), drawer, tablet rail, desktop sidebar; safe-area insets; responsive `Page`/`Section`/`Dialog`/`Popover`; card-based Cases/Queue; table-to-card swaps on Inventory/Members/Governance; 3D viewport `ResizeObserver`, DPR cap, touch/pinch, reduced motion, context-loss overlay.

**B. Backend.** None required; real data endpoints.

**C. Frontend.** `layout.tsx`, `ui.tsx`, `index.css`, `ModelViewport.tsx`, `Cases.tsx`, `Queue.tsx`, `Inventory.tsx`, `Production.tsx`; screenshots at 1440/390.

**D. UI/UX.** Strong shell/3D adaptation, no horizontal overflow in tested routes, touch targets mostly. Gaps: mobile authoring limited (Studio/Design/Production), only 3 true table swaps, 36px controls, mp10 doesn’t test all 52 routes/Studio/Design/Production, no device-specific tablet layouts.

**E. Actual workflow.** Desktop → tablet rail → mobile bottom nav/drawer; cards; 3D touch orbit/pinch; forms/dialogs fit. Real.

**F. Testing.** `mp10.spec.ts` (4), `equipment-responsive.spec.ts`, `responsive76.spec.ts`, `studio.spec.ts`, `app-shell.spec.ts` (5). Fresh 390 screenshots `current-home-390.png`, `current-cases-390.png`, `current-studio-390.png`.

**G. Problems.** Mobile is not feature-parity for authoring; dense controls; table adaptation inconsistent; bottom nav has only 4 destinations.

**H. Remaining work.** Mobile-specific workflows for Studio/Design/Production; 44px floor; systematic table/card pattern; viewport matrix for all key routes.

**I. Evidence.** `frontend/src/components/layout.tsx`, `ModelViewport.tsx`, `index.css`; `docs/product/premium-responsive-experience/*`.

**J. Final assessment.** 80 · 80 · 70 · 80 · 70 · 70 · 80 · 70.

---

## 13. Detailed Feature Audit 11–20

### Feature 11 — Digital Dental Workbench

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 80.5 · **Confidence:** High

**A. Actual implementation.** A real browser-based 3D studio: upload/attach STL/OBJ/ASCII-PLY/GLB models, load authorized bytes, orbit/pan/zoom/fit/presets, wireframe/points/normals/density, clipping/section, grid/axes/bounding box, opacity, screenshot, fullscreen, multi-model scene/collections, inspect case metadata, add notes, run handoff preflight, create/cancel design handoff. Server persists case measurements; scene edits/viewpoints/transforms are browser-local and never alter stored bytes.

**B. Backend.** `DigitalAsset`/`CaseAssetLink`; `DigitalAssetService` upload/attach/download/delete/version; `StudioService` measurement CRUD; asset content endpoints with `assets.*`; `StudioEndpoints` measurement CRUD with `design.read/upload`. File store: 200 MB, allowlist, magic-byte/structural sniffing, SHA-256, supersede chain.

**C. Frontend.** `pages/Studio.tsx` (~4,242 lines), `studio/ModelViewport.tsx` (~68 KB), `studio/modelParser.ts`, `formats.ts`, `alignment.ts`; route `/org/:orgId/studio`; real API. Sample geometry is illustrative and labeled.

**D. UI/UX.** Strong expert-tool feel; clear empty state and source panel; responsive 3D viewport; honest “local only” labels. Gaps: no persisted scene state, no server thumbnails, no mesh editing/CAD kernel, mobile authoring limited, very large page.

**E. Actual workflow.** Case → Files → open Studio → load model → inspect/transform → measure by surface clicks → save measurement → export PNG/JSON/CSV → add note/handoff. Real.

**F. Testing.** `M10StudioTests` (round-trip, server-computed distance, link/non-finite/history/sniffing), `StudioEndpointsTests` (401/cross-org/suspended), `studio.spec.ts`, `mp11.spec.ts`.

**G. Problems.** Workbench is a viewer/measurement workspace, not a CAD authoring bench; local scene state is lost on device change; large component; no per-tooth asset mapping.

**H. Remaining work.** Persisted scene/viewpoints if collaboration needs them; server thumbnails; mesh editing/CAD integration (separate product decision); split god page.

**I. Evidence.** `src/DentalLab.Application/Studio/StudioService.cs`, `Files/DigitalAssetService.cs`, `frontend/src/pages/Studio.tsx`, `studio/*`; `docs/product/digital-dental-workbench/*`.

**J. Final assessment.** 80 · 90 · 80 · 80 · 80 · 80 · 80 · 70.

---

### Feature 12 — Dental Anatomy Intelligence

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 70.0 · **Confidence:** High

**A. Actual implementation.** FDI canonical tooth identity, Universal/Palmer derivation, 52-position permanent/deciduous chart, odontogram, tooth detail panel, tooth table, chart legend/toolbar, add/cancel case line for a tooth (Draft + `cases.update`), per-tooth notes/files, case-level chart API. No tooth surfaces, 3D segmentation, 2D→3D mapping, or per-tooth 3D asset link.

**B. Backend.** `ToothNumbering` (52 positions, conversions), `CaseChartService` (chart, lines, assets, unmapped lines), `GET /cases/{id}/chart`, line add/cancel routes; `cases.CaseLines.Tooth/NumberingSystem`. No MP12 table/migration.

**C. Frontend.** `pages/Odontogram.tsx`, `ToothDetail.tsx`, `Cases.tsx`/`CaseDetail.tsx` chart route; real API; notation preference device-local.

**D. UI/UX.** Anatomical LTR layout, roving focus, permanent/deciduous toggle, FDI/Universal/Palmer display, clear inspector. Gaps: no surfaces/regions, no 3D, chart is informational not a clinical diagnostic; not all notations editable.

**E. Actual workflow.** Open case → chart → select tooth → see lines/notes/files → add line with tooth/shade/material/restoration → save → chart updates. Real.

**F. Testing.** `ToothNumberingTests` (52 catalog/round-trips/invalid), `DentalChartTests` (all FDI, deciduous/unmapped, metadata/assets, duplicate/non-draft/race, foreign 404), `dental-chart.spec.ts`, `mp12-evidence.spec.ts`.

**G. Problems.** “Anatomy intelligence” is numbering + odontogram, not a dental anatomy model; no clinical decision support (correctly not claimed); no surface/region persistence.

**H. Remaining work.** Surface/region model, tooth-scoped 3D asset mapping, FDI/Universal UX validation with clinicians, chart revision/history integration.

**I. Evidence.** `src/DentalLab.Domain/Cases/ToothNumbering.cs`, `Application/Cases/CaseChartService.cs`, `frontend/src/pages/Odontogram.tsx`, `ToothDetail.tsx`; `docs/product/dental-anatomy/*`.

**J. Final assessment.** 70 · 80 · 70 · 60 · 70 · 70 · 80 · 60.

---

### Feature 13 — Restoration Design Workspace

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 72.5 · **Confidence:** High

**A. Actual implementation.** Case-linked design workspace with overview, design canvas (viewer + mesh analysis), specifications, anatomy/chart, tooth-scoped observations, revisions, review/approvals, handoff. Brief fields, revision snapshots, source asset/version pin, approve/reject, revision requests, handoff to production task. This is a **design coordination/records** workspace, not CAD authoring.

**B. Backend.** `RestorationDesign` + immutable `RestorationDesignRevision`; `RestorationDesignService` (workspace/get/save brief/create revision), existing `DesignApprovalService`, `DesignRevisionService`, `DesignHandoffService`; routes `/cases/{id}/design-workspace`, `PUT /design`, `POST /design/revisions`, approvals/revisions/handoffs; `design.upload`, `cases.read/update`. Migration M90; tables `cases.RestorationDesigns/Revisions`.

**C. Frontend.** `pages/Design.tsx` (~1,204 lines), route `/org/:orgId/design/:caseId`; tabs overview/canvas/specs/anatomy/observations/revisions/review/handoff; real APIs; 3D via `ModelViewport`.

**D. UI/UX.** Strong overview/brief/teeth layout; clear next action; responsive tablet/mobile; honest empty canvas. Gaps: no margin/occlusion tools, no parametric CAD, no mesh version diff of design intent; very large page.

**E. Actual workflow.** Accepted case → Design Workspace → review prescription/assets/chart → save brief → pin source version → add observations → create text/spec revision → approve/reject → create handoff. Real.

**F. Testing.** `RestorationDesignTests` (composition/persistence/concurrency/observations/foreign/suspended), `DesignApprovalTests`, `DesignRevisionTests`, `HandoffEndpointsTests`, `design-workspace.spec.ts`, `mp13`.

**G. Problems.** Design revisions are text/spec snapshots, not mesh revisions; no CAD file authoring; observations are text, not spatial anchors; no clinical/manufacturing suitability validation.

**H. Remaining work.** Mesh revision/version association, spatial annotations, design tool integration (external CAD), material/indication checks, split page.

**I. Evidence.** `src/DentalLab.Domain/Cases/RestorationDesign.cs`, `Application/Cases/RestorationDesignService.cs`, `frontend/src/pages/Design.tsx`; `docs/product/restoration-design/*`.

**J. Final assessment.** 70 · 80 · 80 · 70 · 70 · 70 · 80 · 60.

---

### Feature 14 — Advanced Mesh Intelligence

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 78.0 · **Confidence:** High

**A. Actual implementation.** Real server-side parsing of binary/ASCII STL, OBJ, ASCII PLY; topology inspection (vertex welding, duplicate/degenerate faces, boundary/non-manifold/winding edges, connected components, bounds, double-precision area); findings with human review; derived asset (drop degenerate triangles) as a new file version; history/reuse by exact version+analyzer+hash; stale successor detection. GLB/ZIP/3MF detected but unsupported; volume/self-intersection explicitly unsupported.

**B. Backend.** `MeshFormatParser`, `MeshInspector`, `MeshDerivedOperations`, `MeshAnalysisService`, endpoints `/assets/{id}/mesh-analysis`, findings review, derived; entities `MeshAnalysis`, `MeshAnalysisFinding`, `MeshDerivedAsset`; M91/M92; `assets.read/upload`, `design.upload`.

**C. Frontend.** `pages/MeshIntelligence.tsx` (~699 lines), route `/assets/:assetId/intelligence`; tabs overview/geometry/findings/metadata/versions; real bytes; run/review/derive. No mock.

**D. UI/UX.** Excellent technical summary/provenance/limits; clear findings/versions; responsive. Gaps: units never inferred; no volume/self-intersection; no repair beyond degenerate removal; no thumbnail/heatmap.

**E. Actual workflow.** Asset → Intelligence → analyze → inspect counts/checks → acknowledge/dismiss finding with note → derive cleaned STL as a new version. Real.

**F. Testing.** `MeshAnalysisTests` (binary/ASCII, closed tetra, components, area, duplicate/degenerate, non-manifold, invalid index, GLB/unsupported, derived round-trip), `MeshIntelligenceTests` (persistence/reuse/review/stale/cross-org/suspended), `mesh-intelligence.spec.ts`, `mp14`.

**G. Problems.** “Advanced” stops at topology; no volumetric/boolean/smoothing; no clinical quality claim; units/format coverage limited.

**H. Remaining work.** GLB/3MF analysis if needed; volume/self-intersection; repair operations; unit declaration; large-mesh performance proof.

**I. Evidence.** `src/DentalLab.Application/Mesh/*`, `frontend/src/pages/MeshIntelligence.tsx`; `docs/product/mesh-intelligence/*`.

**J. Final assessment.** 90 · 70 · 70 · 80 · 80 · 80 · 80 · 70.

---

### Feature 15 — Precision Measurement & Analysis

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 78.0 · **Confidence:** High

**A. Actual implementation.** Real server-computed distance, 3-point angle, local AABB bounds, plane section, mesh-edge Dijkstra surface path, unit declaration per exact asset version/hash, measurement provenance, compare by feature key, rename/archive, export. Measurement anchors are validated finite/bounded but **not re-verified on-surface** server-side (unlike Review anchors); sections are computed but not persisted.

**B. Backend.** `CaseMeasurement`, `MeasurementCatalog`, `MeasurementUnitDeclaration`, `PrecisionMeasurementService`, `MeasurementGeometry`; endpoints `/cases/{id}/precision-measurements` CRUD/archive/compare/section/section-axis/surface-path/unit-declaration; `design.read/upload`; M93/M94.

**C. Frontend.** `pages/PrecisionMeasurement.tsx` (~1,099 lines), route `/cases/:caseId/measure/:assetId`; real model/surface picking; save/compare/section/path/unit. No mock.

**D. UI/UX.** Strong live measure/provenance/limits; responsive; clear units/version context. Gaps: surface anchor only guaranteed by UI raycast; sections not persisted; no continuous geodesic/volume/curvature.

**E. Actual workflow.** Case + asset → pick points → distance/angle/bounds → save → declare units → compare/section/path → archive/export. Real.

**F. Testing.** `PrecisionMeasurementTests` (math/geometry), `PrecisionMeasurementIntegrationTests` (provenance/invalid/compare/section/unit/path/stale), endpoints security, `precision-measurement.spec.ts`, `mp15`.

**G. Problems.** A malicious client could save an off-surface anchor; no server surface validation for MP15; sections ephemeral; unit assertion is operator-declared, not physical.

**H. Remaining work.** Server anchor re-validation, persisted sections, continuous geodesic/volume, clinical tolerance policy.

**I. Evidence.** `src/DentalLab.Application/Studio/PrecisionMeasurementService.cs`, `MeasurementGeometry.cs`, `frontend/src/pages/PrecisionMeasurement.tsx`; `docs/product/precision-measurement/*`.

**J. Final assessment.** 90 · 70 · 70 · 80 · 80 · 80 · 80 · 70.

---

### Feature 16 — Model Comparison & Revision Intelligence

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 76.0 · **Confidence:** High

**A. Actual implementation.** Compares exact asset versions in one chain: file/hash/size/format, topology/metrics diff, metadata diff, sampled nearest-surface geometry with BVH and heatmap, linked design revisions and review context, persisted comparison history/reuse by configuration hash. It is an **approximate sampled** comparison, not exact Hausdorff; no registration/scale normalization; geometry withheld on unit-context mismatch.

**B. Backend.** `MeshComparison`, `ModelComparisonService`, `ModelComparisonGeometry`, endpoints `/assets/{id}/mesh-comparisons`; M95; `assets.read`, `design.upload`; `MaxSamplesPerDirection=1200`, heatmap 4000.

**C. Frontend.** `pages/ModelComparison.tsx` (~819 lines), route `/assets/:assetId/compare`; dual viewport/heatmap/reference; tabs overview/geometry/structure/metadata/revisions/history; real API.

**D. UI/UX.** Strong dual-view/heatmap and provenance; clear limits. Gaps: approximate/unsigned distances, no registration, heatmap sampled target vertices, no clinical tolerance claims.

**E. Actual workflow.** Asset → Compare → select other version → run → inspect file/structure/geometry/metadata/revisions/history → retain snapshot. Real.

**F. Testing.** Unit (`ModelComparisonTests`) exact binary/identical/plane offset/unit mismatch/determinism/degenerate/non-finite/budgets; integration (exact sources/reuse/revisions/units/unsupported/chain/tenant); endpoints security; `mp16`.

**G. Problems.** No alignment/registration; sampled approximation can miss small defects; no unit normalization; no shareable comparison report.

**H. Remaining work.** Registration/ICP, exact or adaptive Hausdorff, signed distance, unit handling, tolerance policy, export.

**I. Evidence.** `src/DentalLab.Application/Comparison/*`, `frontend/src/pages/ModelComparison.tsx`; `docs/product/model-comparison/*`.

**J. Final assessment.** 80 · 80 · 70 · 80 · 70 · 80 · 80 · 70.

---

### Feature 17 — Collaborative 3D Review

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 79.5 · **Confidence:** High

**A. Actual implementation.** Real multi-user review sessions pinned to an exact asset version + SHA; participants; spatial items anchored to mesh surface with server re-validation; threaded comments; assignments; statuses; close/reopen; presence heartbeat/polling; newer-version warning; notifications; audit. Org-member only; no guest/share link; no WebSocket/SSE.

**B. Backend.** `ReviewSession/Participant/Item/Comment/Assignment/Activity/Presence`; `ReviewService` (~1,142 lines); anchor validation reopens bytes/hash/parses mesh and checks distance; evidence links validate pinned measurement/analysis/comparison; close blocked while items open; resolve/dismiss require note; `design.review` service gate + `cases.read` route; M96; schema `reviews`.

**C. Frontend.** `pages/ReviewRoom.tsx` (~934 lines), routes `/reviews/new`, `/reviews/:sessionId`; real ModelViewport/face-select markers/threads/presence; real API.

**D. UI/UX.** Excellent domain-specific review room; annotations/comments/participants/status; FA/RTL mobile evidence. Gaps: polling presence, no live cursors/laser, no external guests, no email/push.

**E. Actual workflow.** Create session pinned to asset → invite members → join → click surface to create item → comment/assign/resolve → close/reopen → see newer version warning. Real.

**F. Testing.** `CollaborativeReviewTests` (lifecycle/persistence/suspended/evidence/off-surface/wrong version/non-participant/cross-org/presence), endpoints (two clients), `mp17-evidence.spec.ts` (two clients, FA mobile).

**G. Problems.** No realtime transport; no guest/clinic participation; review resolution is not design approval/release (correctly separated); presence is coarse.

**H. Remaining work.** SSE/WebSocket, guest/clinic participants with scoped identity, live cursors, notification delivery, export/minutes.

**I. Evidence.** `src/DentalLab.Application/Reviews/ReviewService.cs`, `Domain/Reviews/CollaborativeReview.cs`, `frontend/src/pages/ReviewRoom.tsx`; `docs/product/collaborative-review/*`.

**J. Final assessment.** 90 · 80 · 70 · 90 · 70 · 80 · 90 · 70.

---

### Feature 18 — Laboratory Digital Twin

**Source:** A only (untracked) · **Status:** Partially Implemented · **Overall:** 61.5 · **Confidence:** Medium

**A. Actual implementation.** Physical lab hierarchy `Site → Area → Room → Station` per branch, placements of existing Workcells/Equipment, move history, gap queue of unplaced resources, branch/location/workcell/equipment context, search, audited writes, tenant filters. **No coordinates, floor plan, 3D visualization, capacity model, live telemetry, or CAD/CAM link.** It is a physical-membership tree, not a spatial digital twin.

**B. Backend.** `LabLocation`, `TwinPlacement`, `LabLocationKinds`, `TwinResourceTypes`; `TwinService` (~1,152 lines); endpoints `/orgs/{orgId}/twin/*`; `equipment.read/manage`; migration `20261107115627_M97_LabDigitalTwin`. Untracked files plus modified `Program.cs`, DI, DbContext, snapshot, tests.

**C. Frontend.** `pages/Twin.tsx` (~1,380 lines), route `/org/:orgId/twin`; real API; create/edit/move/place; explicit “no spatial model/coordinates” copy.

**D. UI/UX.** Clear tree/context/gaps/provenance; honest limits. Runtime in A against the installed Dev DB returned **500** for `/twin/overview` and `/twin/gaps` because the `twin` schema is absent (migration drift). Screenshot `current-twin-1440.png` shows the error state.

**E. Actual workflow.** Create branch locations, move nodes, place/end workcell/equipment, inspect context/gaps/search. Real only after master M97 is applied; not part of the installed B app.

**F. Testing.** `TwinDigitalTwinTests` (9: kind/root/cycle rules, move history, branch projection/gaps, same-branch placement, cross-org blind, permission/suspended, search/gaps, workcell context). No Twin frontend E2E.

**G. Problems.** Not present in installed product; untracked; migration collides with B’s M97; no spatial/3D/telemetry; no production/equipment live link beyond read projections.

**H. Remaining work.** Merge/renumber migration; spatial coordinates/floor plan; real-time equipment/workcell status; production/inventory binding; 3D view; E2E and browser proof.

**I. Evidence.** `src/DentalLab.Domain/Twin/LabTwin.cs`, `Application/Twin/TwinService.cs`, `frontend/src/pages/Twin.tsx`, `Migrations/20261107115627_M97_LabDigitalTwin.cs`; runtime 500 evidence.

**J. Final assessment.** 60 · 70 · 70 · 70 · 50 · 60 · 80 · 40.

---

### Feature 19 — CAD/CAM Production Visualization

**Source:** B only · **Status:** Partially Implemented · **Overall:** 64.5 · **Confidence:** High

**A. Actual implementation.** A read-only production visualization over real tasks, cases/lines, design handoffs/pins, operations, assets, workcells/equipment, material movements, inspections/holds and case events. Job list/detail, blocker derivation, timeline, visible-page workcell strip, 3D file preview. **No CAM job/output/toolpath/G-code/machine program/telemetry.**

**B. Backend.** `ProductionVisualizationService/Store`; endpoints `GET /orgs/{orgId}/production/visualization` and `/jobs/{taskId}`; `tasks.read` route plus section permissions; no new tables/migration; no CAM entity.

**C. Frontend.** `pages/CadCam.tsx`, route `/org/:orgId/cadcam`; `studio/CadCamPreview.tsx`; real API/asset bytes. Screenshot `feature-cadcam-1440.png`.

**D. UI/UX.** Clean, honest “no live telemetry” labels; job filters/summary/detail; responsive. Gaps: empty-state only in synthetic org; no machine output; “CAD/CAM” is a traceability viewer.

**E. Actual workflow.** Production → CAD/CAM → filter jobs → open job → inspect source revision/operations/files/equipment/materials/quality/timeline; no writes. Real read-only.

**F. Testing.** `ProductionVisualizationTests` (4: real composition, permission-scoped sections, filters/tenant, newer version/out-of-service), no Playwright mp19. Targeted suite passed in B.

**G. Problems.** Feature name overpromises; no CAM execution/integration; no machine telemetry; no artifact export; not in main checkout.

**H. Remaining work.** CAM job/output entity, machine/connector integration, toolpath/artifact metadata, material-lot→output traceability, unmerged-branch merge.

**I. Evidence.** `Application/Cases/ProductionVisualization.cs`, `Infrastructure/Cases/Stores/ProductionVisualizationStore.cs`, `frontend/src/pages/CadCam.tsx`; `docs/architecture/CAD_CAM_PRODUCTION_VISUALIZATION.md`.

**J. Final assessment.** 60 · 70 · 80 · 60 · 60 · 60 · 80 · 50.

---

### Feature 20 — Interactive Dental Case Presentation

**Source:** B only · **Status:** Partially Implemented · **Overall:** 71.5 · **Confidence:** High

**A. Actual implementation.** Authenticated internal and clinic presentation views composing case/chart/restorations/assets/design/production/quality/materials/shipments/timeline; clinic view omits internal sections, notes, hashes/version metadata; 3D model preview; browser print; clinic comment posts to portal notes. **No share link/token/expiry, no public/patient recipient, no saved snapshot, no presentation-specific audit, no PDF export.**

**B. Backend.** `CasePresentationService` (`GetInternalAsync`, `GetClinicAsync`), endpoints `GET /orgs/{orgId}/cases/{id}/presentation` (`cases.read`) and `GET /portal/cases/{id}/presentation` (`portal.read`); read-only composition, no tables.

**C. Frontend.** `pages/CasePresentation.tsx`, routes internal `/cases/:caseId/presentation` and portal `/portal/cases/:caseId/presentation`; real API; `CadCamPreview`; print. Screenshot `feature-presentation-1440.png`.

**D. UI/UX.** Strong, clean presentation with audience badge, sections, 3D/media, live-data footer; mobile/RTL evidence. Gaps: no secure external sharing, no snapshot, no annotation, print only.

**E. Actual workflow.** Staff or clinic member opens a case → presentation → reviews sections/media/models/design/production (staff) → prints or discusses. Real authenticated workflow; no external recipient.

**F. Testing.** `CasePresentationTests` (4: internal composition, clinic omission/asset delivery, denial/wrong clinic/cross-org, permission-scoped sections), `mp20-evidence.spec.ts` (18 screenshots). Targeted suite passed.

**G. Problems.** Title implies shareable public presentation; it is internal/portal only. No expiry/audit/download watermark. Not in main checkout.

**H. Remaining work.** Expiring share tokens/recipient identity/consent if product approves; immutable snapshot; PDF/print layout; presentation audit; annotations.

**I. Evidence.** `Application/Cases/CasePresentation.cs`, `Api/Endpoints/CasePresentationEndpoints.cs`, `frontend/src/pages/CasePresentation.tsx`; `docs/architecture/INTERACTIVE_CASE_PRESENTATION.md`.

**J. Final assessment.** 70 · 80 · 80 · 60 · 70 · 80 · 80 · 50.

---

## 14. Detailed Feature Audit 21–28

> **AI reality check (applies to 21–28):** no external LLM/AI provider, no local inference runtime, no embeddings/vector store, no OCR. B’s “AI Suite” is deterministic code: intent routing, typed tools, rule extraction, PdfPig text extraction, statistics and template answers. The UI labels this honestly. Do not sell these as generative AI.

### Feature 21 — AI Laboratory Copilot

**Source:** B only · **Status:** Partially Implemented · **Overall:** 67.5 · **Confidence:** High

**A. Actual implementation.** A real chat-style UI and a real backend assistant: 15 deterministic intents → one allowlisted tool, permission-aware retrieval, grounded facts/sources, localized answer templates, feedback, audit, read-only. Context (`caseId`/`jobId`) is verified server-side. **No LLM/provider call, no conversation persistence, no multi-step agent loop, no write/action execution/human confirmation, no embeddings.**

**B. Backend.** `CopilotService.AskAsync/GetCapabilities/RecordFeedbackAsync`, `CopilotToolRegistry`, `CopilotIntent`, tools (case/production/quality/assets/materials/equipment/attention/navigation/workflow/documents/forecast), `CopilotText` (44 KB localizations), `AiOutputValidator`, `AiRedaction`; `POST /copilot/ask`, `GET /copilot/capabilities`, `POST /copilot/feedback`, `perm:ai.read`; no conversation table. `IAiProvider` exists but is not called.

**C. Frontend.** `pages/Copilot.tsx`, route `/org/:orgId/copilot`; real API; message thread in React state only; source/fact panels; suggestions/feedback; entry from case/CAD/CAM. Screenshot `feature-copilot-1440.png`.

**D. UI/UX.** Professional, explicit “local deterministic / no external model / session-only” labels; permission-aware capability list. Gaps: no persisted history, no action proposals, no streaming (honest), no AI provider, capabilities can be unavailable to non-owner admins because `ai.read` is not seeded.

**E. Actual workflow.** Open Copilot → ask a known operational question (case summary, blocked jobs, quality, assets, lots, equipment, workflow, documents, forecast, attention) → receive facts/sources → click source → feedback. Real for supported intents; unknown questions get a capability answer, not hallucination.

**F. Testing.** `CopilotAskTests` (10: grounding, blockers, quality, assets/lots, tenant, missing permission, injection, capabilities/navigation/feedback, attention/equipment, localization), targeted run **passed**. Frontend `mp21-evidence.spec.ts` (real seeded data, mobile/RTL). No HTTP contract test in A; B has integration.

**G. Problems.** Not generative AI; no conversation memory/export; no actions; provider seam dead; `ai.read` not seeded; not in main checkout; branch unmerged.

**H. Remaining work.** Decide whether a real provider is required; if yes, add provider adapter, secrets, cost/timeout controls, eval; add conversation persistence/actions with explicit confirmation/audit; seed permissions; merge.

**I. Evidence.** `src/DentalLab.Application/AI/CopilotService.cs`, `CopilotTools.cs`, `Api/Endpoints/CopilotEndpoints.cs`, `frontend/src/pages/Copilot.tsx`; `docs/architecture/AI_LABORATORY_COPILOT.md`.

**J. Final assessment.** 60 · 80 · 80 · 60 · 60 · 70 · 90 · 50.

---

### Feature 22 — AI Case Intake Assistant

**Source:** B only · **Status:** Partially Implemented · **Overall:** 70.0 · **Confidence:** High

**A. Actual implementation.** A real review workflow over existing Draft→Submitted→Accepted cases: documents registered, text/plain `key: value` extraction (patient ref/priority/due/notes), candidates with source/original/normalized values, conflict detection, findings, human confirm/correct/reject/unknown, apply to case (immutable revision), clarifications exchanged with clinic, accept/reject. **No OCR, no PDF text extraction, no image understanding, no tooth/restoration extraction, no confidence score, no LLM.**

**B. Backend.** `CaseIntakeReview/Document/Candidate/Clarification`; `IntakeExtractionService` (txt only; PDF stored/no method; images unsupported; 40k chars/200 lines); `IntakeReviewService` (list/get/analyze/review/apply/clarify/resolve/accept/reject), `PortalIntakeService`; endpoints `/orgs/{orgId}/intake...` and `/portal/cases/{id}/intake...`; `cases.read/update`, `orders.approve`, `portal.read`; M97_CaseIntake.

**C. Frontend.** `pages/Intake.tsx`, routes `/org/:orgId/intake`, `/intake/:caseId`; real APIs; document/candidate/conflict/findings/clarification UI; portal response. Screenshot `feature-intake-1440.png`.

**D. UI/UX.** Clear queue/review/evidence/conflict/clarification; honest unsupported states. Gaps: no PDF/image extraction, no confidence, no automatic line extraction, no configurable forms/rules, no notification to clinic.

**E. Actual workflow.** Clinic submits case + text file → lab opens intake → analyze → review candidates/conflicts → clarify with clinic → apply corrections → accept/reject. Real for txt; PDFs/images are stored but explicitly unprocessed.

**F. Testing.** `CaseIntakeTests` (14: extraction/conflict/apply/revision, clinic clarification, unsupported PDF, tenant/permission, idempotency, accept gating, reject reason, ambiguity, direct header, reprocess preservation, unmapped, long text), targeted run **passed**. `mp22-evidence.spec.ts`.

**G. Problems.** No OCR/PDF extraction; narrow field set; no confidence; not in main checkout; `ai.*` not seeded (feature uses `cases.*`/`orders.approve`, so accessible). The name “AI” is not earned by an AI model.

**H. Remaining work.** PDF text extraction/OCR (PdfPig exists in B but not wired to intake), tooth/restoration extraction, confidence/scoring, configurable templates, notifications, merge.

**I. Evidence.** `src/DentalLab.Application/Intake/*`, `Api/Endpoints/IntakeEndpoints.cs`, `frontend/src/pages/Intake.tsx`; `docs/architecture/AI_CASE_INTAKE_ASSISTANT.md`.

**J. Final assessment.** 60 · 70 · 80 · 80 · 70 · 80 · 80 · 50.

---

### Feature 23 — AI Workflow Intelligence

**Source:** B only (uncommitted) · **Status:** Mostly Implemented · **Overall:** 72.5 · **Confidence:** High

**A. Actual implementation.** Read-only process analytics over real task/case/operation/inspection/handoff data: stage counts, median ages/lifetimes, cycle time, rework share, blocking dependencies, handoffs, workcell workload, inspections/holds, coverage/limits, insight rules (queue age vs P75, blocked work, dependency blockers, rework, unclaimed handoffs, quality failures, aging submitted cases), recommendations as localized links, human review (Reviewed/Investigating/Dismissed). **No LLM, root-cause inference, SLA claim, workflow definition/editor, or execution.**

**B. Backend.** `WorkflowIntelligenceService` (~51 KB), `WorkflowMath`, `WorkflowContracts`, `WorkflowInsightReview`; M98 (only review table); endpoints `/workflow-intelligence/overview`, `/instances`, `/insights/review`; service permissions `tasks.read`/`cases.read`/`quality.read`/`equipment.read`.

**C. Frontend.** `pages/WorkflowIntelligence.tsx`, route `/org/:orgId/workflow`; real APIs; map/metrics/insights/evidence/instances/review. Screenshot `feature-workflow-1440.png`.

**D. UI/UX.** Dense but understandable process view; explicit limitations; human review. Gaps: no persisted metric history/time series, blocked age unavailable, task transition counts aggregate, no SLA/confidence.

**E. Actual workflow.** Open Workflow → choose production/case → window → inspect stages/insights/evidence → review insight with note. Real analytics; no mutation.

**F. Testing.** `WorkflowIntelligenceTests` (6), `WorkflowMathTests` (5), `mp23-evidence.spec.ts`; targeted run passed. Uncommitted in B.

**G. Problems.** Not AI; no historical snapshots; no root cause/SLA; not committed; not in A.

**H. Remaining work.** Commit/merge; metric snapshots for trends; task-level transition history; SLA policy if business approves; confidence/explanation model.

**I. Evidence.** `src/DentalLab.Application/Workflows/*`, `Api/Endpoints/WorkflowIntelligenceEndpoints.cs`, `frontend/src/pages/WorkflowIntelligence.tsx`; `docs/architecture/AI_WORKFLOW_INTELLIGENCE.md`.

**J. Final assessment.** 70 · 80 · 80 · 70 · 70 · 80 · 80 · 50.

---

### Feature 24 — AI Document Intelligence

**Source:** B only (uncommitted) · **Status:** Mostly Implemented · **Overall:** 75.0 · **Confidence:** High

**A. Actual implementation.** Real document processing: PDF text extraction via **PdfPig**, DOCX via ZIP/XML, TXT; bounded blocks/pages; deterministic classification/metadata rules; provenance (page/block/section/snippet); keyword search (SQL); processing/verification queues; human field/relationship review; hash-pinned verification; revision compare; failure/unsupported states; retry via job queue; audit. **No OCR, no embeddings/semantic search, no LLM; images explicitly unsupported.**

**B. Backend.** `DocumentProfile/Run/TextBlock/MetadataCandidate/Relationship/Verification/ClassificationReview/QualityCheck`; `DocumentProcessingService`, `DocumentIntelligenceService`, `DocumentExtractionRules`, `CompositeDocumentParser` (PdfPig 0.1.16), `DocumentProcessingJobHandler`; M99; 8 tables in `documents`; endpoints upload/register/list/search/process/classify/field/relationship/verify/compare/text/stats/queues; `assets.*`, `knowledge.manage/verify`.

**C. Frontend.** `pages/DocumentIntelligence.tsx`, routes `/org/:orgId/documents`, `/documents/:id`; real APIs; stats/inventory/search/queues/processing status/provenance/verification/compare. Screenshot `feature-documents-1440.png`.

**D. UI/UX.** Strong provenance/limits/status UI; honest no-OCR. Gaps: no OCR, no semantic search, no bounding boxes, approximate tables, no malware scanner, no official latest-revision proof, large service.

**E. Actual workflow.** Upload PDF/DOCX/TXT → process → inspect text/blocks/candidates/classification → correct/verify field → search → compare revisions → queue verification. Real.

**F. Testing.** `DocumentIntelligenceTests` (11), `DocumentIntelligenceRulesTests` (7), `mp24-evidence.spec.ts`; targeted run passed. Uncommitted.

**G. Problems.** Not AI; no OCR/semantic; no XLSX/PPTX/TIFF; not committed/merged; no retention/legal claim.

**H. Remaining work.** OCR (separate provider/privacy decision), semantic index, page coordinates, more formats, malware scan, commit/merge.

**I. Evidence.** `src/DentalLab.Application/Documents/*`, `Infrastructure/Documents/*`, migration `20261108125901_M99_DocumentIntelligence`, `frontend/src/pages/DocumentIntelligence.tsx`; `docs/architecture/AI_DOCUMENT_INTELLIGENCE.md`.

**J. Final assessment.** 80 · 70 · 70 · 80 · 80 · 80 · 80 · 60.

---

### Feature 25 — AI Production Forecasting

**Source:** B only (uncommitted) · **Status:** Mostly Implemented · **Overall:** 76.5 · **Confidence:** High

**A. Actual implementation.** Deterministic statistical forecasting: weekday seasonal median over 28 days (14 fallback), empirical P20/P80, backtest MAE/WAPE/interval coverage vs rolling baseline, aggregate targets (completed operations/submitted/completed cases), individual remaining duration cohorts, workcell throughput, delay-risk observations, saved scenarios, monitoring/feedback/history. **No trained ML, no external provider, no calibrated probability, no capacity/shift/calendar model.**

**B. Backend.** `ForecastRun/Point/Scenario/Feedback`; `ForecastMath`, `VolumeForecastService`, `IndividualForecastService`, `WorkcellForecastService`, `DelayRiskForecastService`, `ScenarioForecastService`, `ForecastMonitoringService`, `ForecastReadinessService`; M100; endpoints `/forecasting/readiness|models|coverage|summary|monitoring|runs|candidates|individual|workcells|delay-risk|scenarios|feedback`; `tasks.read`/`cases.read`.

**C. Frontend.** `pages/ProductionForecasting.tsx`, route `/org/:orgId/forecasting`; real APIs; readiness/model/coverage/runs/individual/workcell/delay/scenario/monitoring tabs; explicit deterministic labels. Screenshot `feature-forecasting-1440.png`.

**D. UI/UX.** Excellent honesty/readiness/limits; distinguishes actual vs estimate; responsive. Gaps: no capacity/utilization, no model registry/calibration, no drift alerts, blocked tasks unavailable, empirical interval not a guarantee.

**E. Actual workflow.** Open Forecasting → readiness → generate run → view aggregate/individual/workcell/delay-risk/scenarios/monitoring; persist snapshots. Real statistical baseline.

**F. Testing.** `ProductionForecastingTests` (10), `ForecastMathTests` (5), `mp25-evidence.spec.ts`; targeted run passed. Uncommitted.

**G. Problems.** Not ML; no capacity; not committed/merged; no calibrated uncertainty; due dates are not SLA.

**H. Remaining work.** Capacity/shift model if product defines it; ML only if data volume justifies; calibration/drift; commit/merge; integrate with scheduling (which does not exist).

**I. Evidence.** `src/DentalLab.Application/Forecasting/*`, M100, `frontend/src/pages/ProductionForecasting.tsx`; `docs/architecture/AI_PRODUCTION_FORECASTING.md`.

**J. Final assessment.** 80 · 80 · 80 · 80 · 70 · 80 · 80 · 60.

---

### Feature 26 — AI Quality Pattern Detection

**Source:** B only (uncommitted) · **Status:** Mostly Implemented · **Overall:** 76.5 · **Confidence:** High

**A. Actual implementation.** Deterministic quality analytics with explicit denominators: failed-inspection proportion + Wilson 95%, observation-item recurrence by stamped template revision, NCR category recurrence, rework patterns, workcell/equipment/lot associations, template-revision comparison, weekly trend, 28-day vs prior-28 rate ratio + Katz interval, p-chart eligibility/3-sigma, Pareto, evidence-backed insights, human review (Reviewed/Investigating/Dismissed), linked NCR/action, audit. **No classifier/ML, no causal/clinical conclusion, no alerts/retraining.**

**B. Backend.** `QualityInsight`, `QualityPatternService` (~30 KB), `QualityStatistics` (Wilson/Katz), `QualityMetricCatalog` (14 metrics), `QualityInsightReviewService`; M101; endpoints `/quality-intelligence/metrics|report|insights/review`; `quality.read`, review requires `quality.inspect`.

**C. Frontend.** `pages/QualityIntelligence.tsx`, route `/org/:orgId/quality-intelligence`; real APIs; overview/patterns/inspections/NCR/rework/relationships/trends/investigation/data-quality. Screenshot `feature-quality-intel-1440.png`.

**D. UI/UX.** Strong statistical honesty/denominators/limits/evidence; clear no-data states. Gaps: free-text observation items/categories, no severity, no material exposure denominator, p-chart needs 8 weeks, no drift alerts.

**E. Actual workflow.** Open Quality Intelligence → choose 90-day window → inspect rates/patterns/evidence → review insight/link NCR. Real analytics; no quality state mutation.

**F. Testing.** `QualityIntelligenceTests` (3), `QualityStatisticsTests` (6), `mp26-evidence.spec.ts`; targeted run passed. Uncommitted.

**G. Problems.** Not AI; no causal claims (correct); free-text normalization weak; not committed/merged; no alerts.

**H. Remaining work.** Structured defect categories/criterion IDs, severity, exposure denominators, drift alerts, commit/merge.

**I. Evidence.** `src/DentalLab.Application/QualityIntelligence/*`, M101, `frontend/src/pages/QualityIntelligence.tsx`; `docs/architecture/AI_QUALITY_PATTERN_DETECTION.md`.

**J. Final assessment.** 80 · 80 · 80 · 80 · 70 · 80 · 80 · 60.

---

### Feature 27 — AI Knowledge Assistant

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 64.0 · **Confidence:** High

**A. Actual implementation.** Federated deterministic search over manufacturers/products/tech documents, contextual linked-doc retrieval for inventory/equipment/catalog/procedure targets, source refs (`knowledge-doc`, `knowledge-revision`, `link-target`), restricted-doc filtering, gap notes. **No LLM, no chat, no embeddings/vector search, no generated answer, no RAG.**

**B. Backend.** `KnowledgeAdvisor.SearchAsync/GetContextAsync`, `TechDocService`, `ManufacturerService`, `ProductService`; `GET /knowledge/search`, `/knowledge/context`, plus CRUD/lifecycle/verification; `knowledge.read/manage/verify/approve`; tables from M78; SQL `Contains` search on titles/names.

**C. Frontend.** `pages/Knowledge.tsx`, route `/org/:orgId/knowledge`; real APIs; directory/search/context/lifecycle/verification. No chat.

**D. UI/UX.** Clear directory and linked-doc panel with provenance/gaps; responsive. Gaps: title-only search, no content search, no answer synthesis, not conversational.

**E. Actual workflow.** Search knowledge → open manufacturer/product/doc → view linked docs on an inventory/equipment record → verify/supersede/approve. Real retrieval, not an assistant.

**F. Testing.** `KnowledgeTests` (tenant/bounded/restricted/context/lifecycle/link), `knowledge.spec.ts`, linked-doc E2E. No AI/RAG tests because absent.

**G. Problems.** Name overpromises; title-only search; no source-content Q&A; no embeddings; no version-aware answer confidence.

**H. Remaining work.** Content index/embeddings, RAG with citations and permissions, version awareness, no-source behavior, provider/privacy decision.

**I. Evidence.** `src/DentalLab.Application/Knowledge/KnowledgeAdvisor.cs`, `Api/Endpoints/KnowledgeEndpoints.cs`, `frontend/src/pages/Knowledge.tsx`; `docs/product/batch-85/deterministic-knowledge-assistant.md`.

**J. Final assessment.** 60 · 70 · 70 · 60 · 60 · 70 · 80 · 50.

---

### Feature 28 — AI Automation Builder

**Source:** A+B · **Status:** Foundation Only · **Overall:** 18.0 · **Confidence:** High

**A. Actual implementation.** Only an advisory endpoint: accepts a plain-language proposal and proposed trigger/conditions/actions, validates against empty catalogs, always returns `CanActivate=false`, explains that activation/simulation/approval do not exist. No rule store, trigger catalog, condition evaluator, action catalog, execution engine, dry run, versioning, or UI.

**B. Backend.** `AiAutomationAdvisor.AdviseAsync`, `POST /orgs/{orgId}/ai/automation-advice`, `perm:ai.execute`; audit `ai.automation-advised`. `ActualTriggers/Conditions/Actions = []`. No automation tables/entities.

**C. Frontend.** None (no page/route). Permission strings `automation.*` exist but unused.

**D. UI/UX.** N/A. The only user-facing value is a safe refusal; no builder exists.

**E. Actual workflow.** API caller submits a proposal → gets refusal/explanation; nothing created/activated. No product workflow.

**F. Testing.** `AiCopilotTests.Automation_Advise_Never_Activates_And_Requires_AiExecute`. No builder/execution tests.

**G. Problems.** Feature title unsupported; advisor is a guardrail, not a builder; no engine; not committed? (A+B both have advisor).

**H. Remaining work.** Rule definition model, trigger/condition/action catalogs, canvas, execution via JobQueue, approvals, retries/loop guards, dry-run, versioning, audit, permissions; product decision required before build.

**I. Evidence.** `src/DentalLab.Application/AI/AiAutomationAdvisor.cs`, `Api/Endpoints/AiEndpoints.cs`; `docs/ai/batch-47/ai-assisted-automation-design.md`.

**J. Final assessment.** 20 · 10 · 20 · 20 · 10 · 20 · 60 · 10.

---

## 15. Detailed Feature Audit 29–35

### Feature 29 — Production Control Tower

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 69.0 · **Confidence:** High

**A. Actual implementation.** Multiple real control surfaces rather than one tower: Production board (Open/In progress/Blocked/Completed), My Work, Deadlines, Workload; Home attention/KPIs/quality strip/case flow/stage distribution/team workload; Workbench team queues; Exceptions (13 rule groups); Enterprise overview; CAD/CAM visualization and Workflow/Forecast in B. No unified “control tower” page, no WebSocket/SSE, no capacity/forecast embedded in the board, no alarm subscriptions.

**B. Backend.** `CaseOperationsService` (stage/blockers/actions/metrics), `ProductionService` (task search/lifecycle), `WorkbenchService`, `ExceptionService`, `EnterpriseService`, `ProductionVisualizationService` (B); endpoints `/cases/{id}/operations/overview`, `/operations/metrics` (A; unused UI), `/exceptions`, `/workbench/*`, `/dashboard/case-flow`, `/enterprise/overview`, `/production/visualization` (B).

**C. Frontend.** `Production.tsx`, `Home.tsx`, `Workbench.tsx`, `Exceptions.tsx`, `EnterpriseCenter.tsx`, `CadCam.tsx` (B), `WorkflowIntelligence.tsx` (B). Real APIs; no mock.

**D. UI/UX.** Production board is clear but empty-state-heavy; Home has many panels; no single “what is on fire now” tower with live status. Cards are point-in-time and require manual refresh.

**E. Actual workflow.** Manager opens Production/Home/Exceptions → sees task/case counts, due buckets, blockers, exceptions → drills into filtered queues. Real but distributed/manual.

**F. Testing.** `OperationsOverviewTests` (composition/blockers/actions/metrics/suspended/limited member/workbench), `WorkbenchTests`, `EnterprisePlatformTests`, `operations.spec.ts`, `dashboard.spec.ts`. No realtime/capacity test.

**G. Problems.** No unified tower; no live updates; no capacity/forecast/actionable alarm workflow; `operations/metrics` unused by UI; no cross-branch ranking (by design).

**H. Remaining work.** Single tower IA with drilldowns; realtime/refresh; capacity/forecast; alarm subscriptions/escalation; integrate scheduling when it exists.

**I. Evidence.** `Application/Cases/CaseOperationsService.cs`, `ProductionService.cs`, `frontend/src/pages/Production.tsx`, `Home.tsx`; `docs/product/batch-78/production-execution-workspace.md`.

**J. Final assessment.** 70 · 80 · 80 · 70 · 60 · 60 · 80 · 50.

---

### Feature 30 — Intelligent Production Scheduling

**Source:** Neither (foundation primitives only) · **Status:** Not Implemented · **Overall:** 11.5 · **Confidence:** High

**A. Actual implementation.** No scheduler/optimizer/capacity model. Existing primitives: task due date, priority, required skill, assignee, dependencies, start/complete guards, due/priority sorting, workload view. No scheduled start/end, shift/calendar, finite capacity, operation sequencing, conflict detection, rescheduling, what-if, optimization, or schedule persistence.

**B. Backend.** No `Scheduler`, `CapacityPlan`, `Shift`, `ScheduleSlot`, or `Conflict` entity/service/endpoint. Search for scheduler/scheduling finds only maintenance scheduling and forecast `capacityAvailable=false`. Permissions `production.assign` exist; no scheduling API.

**C. Frontend.** No scheduling page/calendar/drag board. Production `Deadlines`/`Workload` are manual lists.

**D. UI/UX.** N/A. Users can only triage due dates manually.

**E. Actual workflow.** None. A manager manually assigns tasks by due/priority/skill; no automated or constraint-based schedule.

**F. Testing.** No scheduler tests. Existing `ProductionTests`, `TaskDependencyTests`, `TaskSkillGuardTests` cover guards only.

**G. Problems.** Feature absent; capacity/shift/stage model is an open product decision (documented); forecasting cannot supply capacity; implementing a fake schedule would be worse than none.

**H. Remaining work.** Define working time/stage/capacity policy; domain model; algorithm (constraint/heuristic); conflict detection; manual override; what-if; UI; tests. Complexity: High, product decision first.

**I. Evidence.** `ProductionService`/`Production.cs` only due/priority/skill/dependencies; `docs/product/batch-78/known-limitations-and-business-decisions.md` D3; `docs/execution/PHASE_STATUS.md` G11.

**J. Final assessment.** 10 · 10 · 10 · 0 · 10 · 10 · 60 · 10.

---

### Feature 31 — Digital Manufacturing Traveler

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 63.0 · **Confidence:** High

**A. Actual implementation.** Real per-task manufacturing operations: type (free text), equipment, operator, start/complete/skip, outcome, optional material movement; real Job Pack page composing case/tasks/pinned design/assets/reservations/movements/inspections/events with browser print; case timeline. **No unified traveler document, no operations on Job Pack, no PDF, no share/sign-off, no print stylesheet.**

**B. Backend.** `ProductionOperation`/`ManufacturingService` (list/create/start/complete/skip), endpoints under `/cases/{id}/tasks/{taskId}/operations`, `tasks.read/update`; Job Pack is frontend-only composition (no `/job-pack` backend); no traveler table. `ProductGenealogyService` links operations→materials→inspections→shipments for evidence.

**C. Frontend.** `CaseDetail.tsx` `TaskOperations`; `pages/JobPack.tsx`, route `/cases/:caseId/job-pack`; `window.print()`; no operations fetch, no `@media print`. Real API.

**D. UI/UX.** Operations panel is clear; Job Pack is a useful readiness/file/QC summary but not a traveler. Print output unstyled; mobile limited.

**E. Actual workflow.** Add operation to task → start/complete/skip with equipment/operator/outcome → open Job Pack → review readiness/files/QC/events → browser print. Real, fragmented.

**F. Testing.** `DentalOperationsTests` (operations auth/scope/lifecycle/material identity), `dental-operations.spec.ts`; no JobPack test.

**G. Problems.** No single immutable traveler; operations excluded from Job Pack; no PDF/sign-off/share; no step dependencies beyond task dependencies; no machine output.

**H. Remaining work.** Server traveler projection including operations/materials/QC/signatures; PDF renderer; print CSS; share/export; verify step dependencies and operator sign-off.

**I. Evidence.** `src/DentalLab.Domain/Cases/ProductionOperation.cs`, `Application/Cases/ManufacturingService.cs`, `frontend/src/pages/JobPack.tsx`, `CaseDetail.tsx` TaskOperations.

**J. Final assessment.** 60 · 70 · 70 · 60 · 60 · 60 · 80 · 50.

---

### Feature 32 — Equipment Intelligence Center

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 68.0 · **Confidence:** High

**A. Actual implementation.** Equipment registry, status (Active/OutOfService/Retired), status reason, serial/model/location, calibration record/due/note, maintenance orders (schedule/complete/cancel/overdue), asset links, workcells + equipment links, 30-day recorded operations context, enterprise counts. **No downtime history/analytics, no calibration enforcement, no preventive recurring schedule/calendar, no telemetry/OEE/MTBF/MTTR, no repair tickets/spare parts.**

**B. Backend.** `Equipment`, `MaintenanceOrder`, `EquipmentAssetLink`, `Workcell/WorkcellEquipmentLink`; `EquipmentService`, `WorkcellService`; endpoints `/orgs/{orgId}/equipment`, `/equipment/{id}`, `/maintenance/*`, `/enterprise/workcells/*`, Twin projections in A; `equipment.read/manage/retire`, `maintenance.execute`; calibration has no gate (test name `Calibration_Recorded_Without_Enforcement`).

**C. Frontend.** `pages/Equipment.tsx` (registry/search/overdue/maintenance/register/status/calibration/assets), `EnterpriseCenter.tsx` workcells, `Twin.tsx` context (A). Real APIs; screenshot.

**D. UI/UX.** Clear registry/maintenance/overdue; responsive. Gaps: no downtime timeline/utilization charts, calibration warning not enforced, no recurring schedules, no machine state.

**E. Actual workflow.** Register → take out/return/retire → record calibration → schedule/close/cancel maintenance → link docs → view overdue/operations. Real.

**F. Testing.** `EquipmentTests`, `Batch75EquipmentTests`, `DentalOperationsTests` (calibration/no enforcement), Twin tests; `equipment.spec.ts`. No telemetry/OEE test.

**G. Problems.** “Intelligence” is limited; calibration metadata does not stop production/inspection; no downtime analytics/alerts; no spare parts.

**H. Remaining work.** Downtime events, calibration gates, recurring preventive schedule/calendar, utilization/OEE, alerts, repair tickets, telemetry adapter.

**I. Evidence.** `src/DentalLab.Domain/Equipment/Equipment.cs`, `Application/Equipment/EquipmentService.cs`, `frontend/src/pages/Equipment.tsx`; `docs/product/batch-75/*`.

**J. Final assessment.** 60 · 80 · 70 · 70 · 70 · 70 · 80 · 50.

---

### Feature 33 — Smart Inventory & Material Traceability

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 81.5 · **Confidence:** High

**A. Actual implementation.** Real ledger inventory: items/SKU/unit/category/reorder threshold, locations/branches, receive/opening/adjust/transfer, reservations, consume/waste/release/direct consume, movement history, lot + expiry propagation, lot trace, case/task association, demand outlook, low-stock exception, product genealogy (case→movement→operation→inspection→shipment), lot/equipment impact, CSV export. **No lot master/recall workflow, no FEFO/expiry enforcement, no stock count/valuation, no auto-reorder, no supplier performance in inventory.**

**B. Backend.** `InventoryItem`, `StockLocation`, `StockMovement`, `Reservation`; `InventoryService` 23 methods; `DemandOutlookService`; `ProductGenealogyService`; endpoints `/inventory/items|locations|balances|movements|demand|receipts|opening|adjustments|transfers|reservations|consume|waste|release|lots/usage`; permissions `inventory.*`; append-only ledger, no negative stock.

**C. Frontend.** `pages/Inventory.tsx` (~73 KB), master/detail/balances/locations/receipts/reservations/movements/lot trace/demand/case materials; real API; responsive. Screenshot `current-inventory-1440.png`.

**D. UI/UX.** Dense but task-oriented; good “materials command center”; clear definitions/limits. Gaps: lot is free text, expiry not enforced, no stock count/valuation, mobile dense.

**E. Actual workflow.** Item/location → receive lot/expiry → reserve to case/task → consume/waste/release → transfer → trace lot → demand outlook. Real.

**F. Testing.** `InventoryTests` (13+ lifecycle/lot/reservation/concurrency/tenant), `Batch77InventoryTests`, `SupplyChainTests` (receipts/lots), `DemandOutlookTests`, `ProductGenealogyTests` (lot impact), `inventory.spec.ts`.

**G. Problems.** No lot entity/recall automation; no FEFO/expiry holds; no valuation/stock count; “smart” is deterministic outlook + low-stock rules.

**H. Remaining work.** Lot master, FEFO/expiry enforcement, recall workflow/notifications, stock count/variance, valuation, auto-reorder policy.

**I. Evidence.** `src/DentalLab.Domain/Inventory/Inventory.cs`, `Application/Inventory/InventoryService.cs`, `frontend/src/pages/Inventory.tsx`; `docs/product/batch-90/*`.

**J. Final assessment.** 80 · 90 · 80 · 90 · 80 · 80 · 80 · 70.

---

### Feature 34 — Quality Intelligence & CAPA

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 73.5 · **Confidence:** High

**A. Actual implementation.** Strong backend: inspections (pass/fail, reasons/history), NCR grounded in failed inspection, investigation (findings/cause status/close), corrective actions (complete/verify by a second person/close), quality templates/revisions, holds (case/task/asset/shipment), product genealogy, lot/equipment impact, metrics, audit, transitions/idempotency/concurrency. UI exposes NCR create/transition/rework/resolve, start investigation, templates/holds/metrics/impact/genealogy; **does not expose investigation edit/close, corrective action create/complete/verify/close, or CAPA lists**.

**B. Backend.** `Nonconformance`, `QualityInvestigation`, `CorrectiveAction`, `QualityHold`, `QualityTemplate/Revision`; services `NonconformanceService`, `InvestigationService`, `QualityHoldService`, `QualityTemplateService`, `QualityMetricsService`, `ProductGenealogyService`; endpoints `/orgs/{orgId}/quality/*`, `/cases/{id}/ncrs`, `/quality/ncrs/*`, `/quality/actions/*`; `quality.read/inspect/override`, `capa.manage`. M89/M101 etc.

**C. Frontend.** `pages/QualityCenter.tsx` (~35 KB) tabs genealogy/NCR/templates/holds/metrics/impact; `DataQuality.tsx`; real API. B adds `QualityIntelligence.tsx` (statistics) but not CAPA actions.

**D. UI/UX.** Quality center is clear and evidence-oriented; CAPA lifecycle is backend-only beyond investigation start, so the UI underrepresents the backend. Hold enforcement is advisory except export.

**E. Actual workflow.** Failed inspection → create NCR → transition → link rework → resolve; start investigation; manage templates/holds; view metrics/impact. CAPA actions require API. Real but UI-incomplete.

**F. Testing.** `NonconformanceTransitionTests`, `ProductGenealogyTests` (full lifecycle, grounding, investigation/action segregation, second-person verification, holds/export, lot/equipment impact, metrics, concurrency, auth/cross-org), `quality.spec.ts`. No CAPA UI E2E.

**G. Problems.** No preventive action type, no periodic effectiveness verification (one-time text), no CAPA approval/effectiveness monitoring, no complaint/risk linkage, no UI for actions, holds don’t block production/inspection/shipment.

**H. Remaining work.** CAPA UI, preventive actions, effectiveness plan/monitoring, approvals, holds enforcement, complaint/risk links, recurrence detection.

**I. Evidence.** `src/DentalLab.Domain/Quality/Nonconformance.cs`, `Application/Quality/*`, `frontend/src/pages/QualityCenter.tsx`; `docs/product/batch-86-87` quality docs.

**J. Final assessment.** 80 · 60 · 70 · 80 · 80 · 80 · 80 · 60.

---

### Feature 35 — Visual Workflow Builder

**Source:** Neither · **Status:** Not Implemented · **Overall:** 3.0 · **Confidence:** High

**A. Actual implementation.** **No workflow builder exists.** No definition/node/edge/version/publish/execution entity or table. B’s Workflow Intelligence is read-only analytics with hard-coded `production-v1`/`case-v1` definitions derived in code. `Case.WorkflowVersion` is just an integer stamp. No canvas library in `package.json`; no builder page/route; `workflow.*` permissions unused.

**B. Backend.** No `WorkflowDefinition`, `WorkflowNode`, `WorkflowEdge`, `WorkflowExecution`, or execution engine. M98 only adds `WorkflowInsightReviews`. No API to create/publish/execute.

**C. Frontend.** No workflow canvas/editor; `WorkflowIntelligence.tsx` shows a read-only map/table.

**D. UI/UX.** N/A.

**E. Actual workflow.** None. Workflow is hard-coded in services; changing it requires code deployment.

**F. Testing.** No builder/execution tests. `WorkflowIntelligenceTests` cover analytics only.

**G. Problems.** Feature absent; automation builder (28) also absent; a visual canvas without an execution engine would be fake and is correctly not built.

**H. Remaining work.** Definition/versioning/publish model, node types, conditions/branches/approvals/timers/notifications/assignments, execution engine with idempotency/retry, monitoring, permissions, tests, UI. Complexity: Very High; product decision required.

**I. Evidence.** `docs/execution/PHASE_STATUS.md` (G11/G20 deferred), `Application/Workflows/WorkflowIntelligenceService.cs` hard-coded definitions, `PermissionCatalog` workflow strings unused.

**J. Final assessment.** 0 · 0 · 0 · 0 · 0 · 0 · 60 · 0.

---

## 16. Detailed Feature Audit 36–41

### Feature 36 — Premium Clinic Portal

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 81.0 · **Confidence:** High

**A. Actual implementation.** Real clinic-scoped portal: login/invite/claim, portal-only membership ceiling (`portal.read`, `portal.orders.create`), dashboard, own cases, case detail, files upload/download/preview, notes threads, shipments, agreements, 4-step draft order wizard with server autosave/resume/file attach/submit. Every read forces server-side `PortalClinicId`; foreign clinic/org IDs are blind 404s; suspended/removed access dies immediately. No branding, invoices/prices, design approval, notifications, appointment, or multi-clinic switcher.

**B. Backend.** `PortalService` (cases/files/notes/shipments/orders), `PortalCommercialService`, `DentistPortalScope` store; endpoints `/portal/cases`, `/cases/{id}/files|notes|shipments`, `/portal/orders`, `/portal/catalog/items`, `/portal/commercial/agreements`; `portal.read`, `portal.orders.create`; portal ceiling enforced at invitation/role/permission edits; M41.

**C. Frontend.** `pages/Portal.tsx` (~30 KB), `PortalOrder.tsx`, routes `/portal`, `/portal/order`, `/portal/cases/:caseId`; real API; RTL/mobile. Screenshot `qa49-fa-portal-1280.png` (historical) and fresh feature presentation links.

**D. UI/UX.** Clean, focused, responsive, RTL-aware; real stepper/order wizard. Gaps: no branding, no prices/invoices, no design approval, no notifications, no realtime, no multi-clinic.

**E. Actual workflow.** Clinic invite → accept → portal login → list own cases → open case → comment/upload → track shipment → create/edit/submit draft order. Real.

**F. Testing.** `DentistPortalTests` (own/foreign/status/shipments/notes/files), `DentistPortalScopeTests` (invite/claim/ceiling/escalation/suspend/order), `ClinicIsolationTests`, `portal.spec.ts`, `portal-scope.spec.ts`.

**G. Problems.** Portal is “premium” in UX but not in commercial capability: no branding/pricing/approval/notifications; no per-clinic customization; clinic sees coarse statuses.

**H. Remaining work.** Branding (40), invoice/statement visibility policy, design approval (`portal.approve` unused), notifications, multi-clinic switcher, appointments if needed.

**I. Evidence.** `src/DentalLab.Application/Portal/PortalService.cs`, `Api/Endpoints/PortalEndpoints.cs`, `frontend/src/pages/Portal.tsx`, `PortalOrder.tsx`; `docs/engineering/batch-108/*`.

**J. Final assessment.** 80 · 90 · 80 · 80 · 80 · 80 · 90 · 70.

---

### Feature 37 — Interactive Case Tracking

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 63.0 · **Confidence:** High

**A. Actual implementation.** Staff case timeline from append-only `CaseEvents`; portal stepper derived from case status + shipment timestamps (submitted, accepted, ready/completed, shipped, delivered); status history/revisions; attachments/comments; estimated completion as due date only; clinic visibility limited to portal projection. **No realtime/WebSocket/SSE, no push/email notification, no carrier ETA/map, no granular production stages for clinics, no delay notification, no milestone subscription.**

**B. Backend.** `CaseEvent` append-only, `/cases/{id}/events|revisions|shipments`, portal projections; `CaseStatus` lifecycle guards; shipment statuses. No tracking-specific entity/endpoint; no websocket.

**C. Frontend.** `CaseDetail.tsx` timeline/stepper; `Portal.tsx` `PortalStepper`; `timeline.spec.ts`; real API. Manual refresh only.

**D. UI/UX.** Clear timeline/stepper; good for staff. Gaps: clinic sees only coarse status, no rework/on-hold, no ETA confidence, no live update.

**E. Actual workflow.** Case event/transition → timeline/stepper updates on next load; clinic opens portal → sees current status/shipment. Real but pull-based.

**F. Testing.** `CaseFlowTests`, `ShipmentTests`, `timeline.spec.ts`, `portal.spec.ts` (“tracking stepper”). No realtime/delay notification test.

**G. Problems.** “Interactive” is limited; no realtime; no delay alerts; no granular clinic-visible stages; no ETA model (forecasting exists in B but not wired to portal).

**H. Remaining work.** Clinic-visible milestone model, realtime/notification, delay detection/ETA, carrier integration if approved, status subscription.

**I. Evidence.** `Domain/Cases/Case.cs` `CaseEvent`, `frontend/src/pages/Portal.tsx` stepper, `CaseDetail.tsx` timeline; `docs/product/batch-83` etc.

**J. Final assessment.** 60 · 80 · 70 · 60 · 50 · 60 · 80 · 50.

---

### Feature 38 — Digital Prescription Experience

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 77.0 · **Confidence:** High

**A. Actual implementation.** Structured prescription fields on `CaseLine`: FDI tooth, shade, shade system, material, implant system/component ref, prosthesis group/unit role/quantity, numbering system; intake wizard; odontogram; portal order wizard; server validation; immutable revisions/handoff pins; Job Pack print. **No standalone prescription document, e-signature, clinical history/consent, tooth-level attachment link, shade-guide photo, lab prescription approval, separate prescription version.**

**B. Backend.** `CaseLine` fields, `Case.NumberingSystem`, validators, `CaseService` create/revise/update, `CaseChartService`, portal order endpoints; M77; `cases.create/update`, `portal.orders.create`.

**C. Frontend.** `Cases.tsx` wizard, `Odontogram.tsx`, `PortalOrder.tsx`, `JobPack.tsx`; real API; implant-aware fields. Screenshot `qa49-fa-order-1280.png`.

**D. UI/UX.** Strong structured intake/chart; clear tooth/shade/material/implant fields; RTL. Gaps: long forms, no prescription PDF/signature, no clinical decision support, no photo/attachment per tooth.

**E. Actual workflow.** Clinic/lab creates case → selects clinic/patient → adds lines with tooth/shade/material/implant → schedule/notes → submit → lab accepts → revisions/handoff. Real.

**F. Testing.** `DentalOperationsTests.PrescriptionFields_RoundTrip_And_Validated`, `NumberingSystem_Stored_Explicitly`, `Handoff_Pins_Prescription_Revision`; `cases.spec.ts`, `dental-chart.spec.ts`, `dental-operations.spec.ts`.

**G. Problems.** No signed/immutable prescription artifact outside case revisions; no clinical history/consent; no tooth-scoped files.

**H. Remaining work.** Prescription document/e-signature, clinical history/consent, shade-guide photo, lab approval, tooth-scoped attachments, print/PDF.

**I. Evidence.** `src/DentalLab.Domain/Cases/Case.cs`/`CaseLine`, `Api/Cases/Validators.cs`, `frontend/src/pages/PortalOrder.tsx`, `Cases.tsx`; M77.

**J. Final assessment.** 80 · 80 · 80 · 80 · 80 · 70 · 80 · 60.

---

### Feature 39 — Clinic Collaboration Workspace

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 58.0 · **Confidence:** High

**A. Actual implementation.** Portal Message-only notes with replies and file exchange; staff internal notes (not portal-readable); design approvals/revision requests are staff-only; collaborative 3D review is org-member-only; support tickets are internal. **No clinic-facing design approve/reject (`portal.approve` unused), no clinic-visible revision request, no guest identity, no realtime chat/presence, no mentions/tasks/shared checklist, no portal ticket creation, no comment attachments.**

**B. Backend.** `PortalService.ListMyNotesAsync/PostMyNoteAsync`, files; `CaseNote` kinds; `DesignApprovalService`/`DesignRevisionService` staff; `ReviewService` org members; `SupportDeskService` internal; portal ceiling.

**C. Frontend.** `Portal.tsx` messages/files; `CaseDetail.tsx` internal notes/design; `ReviewRoom.tsx` staff; no joint clinic workspace. Real API.

**D. UI/UX.** Basic messaging/file drop works; no context threads, approvals, or presence. It is not a collaboration workspace.

**E. Actual workflow.** Clinic posts note/upload file → staff sees internal/portal note; staff replies; design discussion remains internal. Partial.

**F. Testing.** `DentistPortalTests` notes/files; `notes.spec.ts`, `files.spec.ts`, `design.spec.ts`; collaboration review tests are internal only.

**G. Problems.** Asymmetric collaboration; clinic cannot approve design or see revision requests; no external guests; no realtime.

**H. Remaining work.** Clinic design approval/revision workflow, shared threads/mentions/tasks, attachment comments, guest identity/scopes if approved, realtime.

**I. Evidence.** `Application/Portal/PortalService.cs`, `Application/Cases/DesignApprovalService.cs`, `frontend/src/pages/Portal.tsx`; `docs/product/batch-89`.

**J. Final assessment.** 50 · 70 · 70 · 60 · 50 · 60 · 70 · 40.

---

### Feature 40 — Branded Customer Experience

**Source:** Neither · **Status:** Not Implemented · **Overall:** 12.5 · **Confidence:** High

**A. Actual implementation.** No branding entity, columns, settings, logo upload, palette, custom domain, email sender/template, portal title/footer, or white-label boundary. `Organization` has legal name/status/timezone only; `Clinic` has name/contact/preferences; portal shell shows clinic name and localized “Portal”; production email is a logging sender; tenant resolution is membership/OrgId, not hostname. No branding tests.

**B. Backend.** None. No `Branding` table/endpoint; no custom-domain resolution; no email template engine.

**C. Frontend.** `Portal.tsx` shell uses clinic name; no logo/theme injection. No admin branding page.

**D. UI/UX.** N/A. Current portal is generic DentalLab-branded, not clinic-branded.

**E. Actual workflow.** None beyond clinic name display.

**F. Testing.** None.

**G. Problems.** Feature absent; multi-tenant branding isolation/custom-domain security would be required; no email branding.

**H. Remaining work.** Branding model/permissions, logo/color assets, custom domain + TLS/tenant resolution, email templates/domain verification, portal theme, isolation tests, safe customization boundaries.

**I. Evidence.** `Organization`/`Clinic` entities, `Portal.tsx` shell, `LoggingSender`; no branding code.

**J. Final assessment.** 10 · 10 · 10 · 10 · 10 · 10 · 60 · 10.

---

### Feature 41 — Customer Success Intelligence

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 63.5 · **Confidence:** High

**A. Actual implementation.** Real descriptive clinic intelligence: case status counts, overdue cases, deliveries/on-time/failed/returned, feedback count/average/unhappy, balances per currency, open tickets, recent cases/feedback, warnings; customer metrics (active clinics, clinics with cases, repeat ordering, tickets, deliveries, invoices, feedback) with basis/window/exclusions; timeline; onboarding steps; reorder suggestions; statements. **No health score, churn/retention prediction, NPS/CSAT trend, success plans, playbooks/tasks, alerts, segmentation, renewal risk, account owner workflow.**

**B. Backend.** `ClinicRelationshipService.IntelligenceAsync`, `CustomerMetricsService`, `CustomerTimelineService`, `ClinicOnboardingService`, `ReorderService`, `FeedbackService`, `FinanceService` statements; endpoints `/clinics/{id}/intelligence|timeline|commercial|onboarding`, `/orgs/{orgId}/customer/metrics`, `/portal/commercial/agreements`; permissions.

**C. Frontend.** `ClinicDetail.tsx` intelligence/contacts/notes/timeline/commercial/onboarding; `Reports.tsx` statements; real API. No customer-success dashboard.

**D. UI/UX.** Useful clinic detail, but descriptive; no health/risk visuals or action queue.

**E. Actual workflow.** Open clinic → see intelligence/timeline/feedback/balances → act manually. Real.

**F. Testing.** `CustomerPlatformTests` (contacts/notes/timeline/commercial/reorder/isolation/metrics), `M05CrmCatalogTests.Clinic_Intelligence`, `intelligence.spec.ts`, `customer.spec.ts`.

**G. Problems.** No predictive/health scoring; no segmentation/retention; metrics are descriptive; no alerting/playbooks.

**H. Remaining work.** Define health score/segmentation; retention/churn model (if justified); CSAT/NPS trend; success plans/tasks; alerts; account ownership.

**I. Evidence.** `Application/Crm/ClinicRelationshipService.cs`, `CustomerMetricsService`, `frontend/src/pages/ClinicDetail.tsx`; `docs/product/batch-94`.

**J. Final assessment.** 70 · 70 · 60 · 60 · 60 · 60 · 80 · 50.

---

## 17. Detailed Feature Audit 42–47

### Feature 42 — Advanced Commercial Intelligence

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 64.0 · **Confidence:** High

**A. Actual implementation.** Service catalog, base price, effective-dated price lists, clinic-specific overrides, effective-price resolution with basis, overlap 409, currency matching, retire-never-delete, case/invoice price snapshots, clinic agreements (reference/validity/notes/active), commercial composition, clinic statements, supplier/branch/clinic analytics. **No quote entity, discount/approval routing, contract terms/tiers/volume pricing, rebates, credit terms, price-change approval, agreement documents/e-signature, margin analysis.**

**B. Backend.** `CatalogItem`, `PriceList/Item`, `ClinicPriceOverride`, `ClinicAgreement`; `PricingService`, `ClinicCommercialService`, `CatalogService`; endpoints catalog/price-lists/effective-price/overrides/agreements; `catalog.read/manage/retire`, `pricing.read/manage`; M05/M81. `pricing.approve` unused.

**C. Frontend.** `Catalog.tsx`, `CatalogItemDetail.tsx`, `Pricing.tsx`, `ClinicDetail.tsx` commercial, `Finance.tsx`; real API. No approval UI.

**D. UI/UX.** Clear effective-price basis/history; price lists/overrides. Gaps: no approval workflow, no contract terms, no quote, no discount engine.

**E. Actual workflow.** Define catalog → price list → override for clinic → case snapshots effective price → invoice. Real; no negotiated contract/quote lifecycle.

**F. Testing.** `M05CrmCatalogTests.Pricing_Windows_Overlap_And_Effective_Price_Basis`, `EnterprisePlatformTests.ClinicAgreement_Validity_Guard_And_Tenant_Isolation`, `CustomerPlatformTests.Commercial_...`, `customer.spec.ts`.

**G. Problems.** Overrides/prices are overwritten in place (no price history/revision beyond effective dating); no approval/discount/contract terms; `pricing.approve` decorative.

**H. Remaining work.** Quote lifecycle, contract terms/tiers, discount rules/approvals, price-change history, margin analytics, invoicing integration policy.

**I. Evidence.** `Application/Catalog/PricingService.cs`, `Crm/ClinicCommercialService.cs`, `frontend/src/pages/Pricing.tsx`, `CatalogItemDetail.tsx`; M05/M81.

**J. Final assessment.** 60 · 70 · 70 · 70 · 60 · 60 · 80 · 50.

---

### Feature 43 — Enterprise Multi-Branch Operations

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 74.0 · **Confidence:** High

**A. Actual implementation.** Branches with lifecycle, case branch assignment/transfer with reason/history/audit, workcells, equipment links, stock locations with branch, procurement request branch, inventory transfers, enterprise overview by branch/workcell/quality/shipment/procurement/equipment/finance per currency/network, branch analytics. **Branch is not a security boundary:** `Membership.BranchId`/JWT claim exist but no read/write filter by caller branch; a member in Branch A can read Branch B with org permissions. No transfer acceptance/receive, branch P&L targets, cross-branch capacity scheduling, branch-scoped roles/row security, consolidated multi-branch statements.

**B. Backend.** `Branch`, `CaseBranchTransfer`, `Workcell/WorkcellEquipmentLink`, `StockLocation.BranchId`, `PurchaseRequest` branch; `CaseBranchService`, `WorkcellService`, `EnterpriseService`, `BranchAnalyticsService`; endpoints branches/workcells/case transfer/inventory location; `branches.manage`, `organization.manage`; M81.

**C. Frontend.** `Governance.tsx` branches, `EnterpriseCenter.tsx` overview/branches/workcells, `Inventory.tsx`/`Procurement.tsx`; real API; `enterprise.spec.ts`.

**D. UI/UX.** Enterprise center is a useful distributed view; branch is a filter/context, not a security boundary. Gaps: no branch switcher, no consolidated P&L, no branch-scoped roles.

**E. Actual workflow.** Create branches → assign/transfer case with reason → place workcells/equipment → set stock locations → view enterprise rollups. Real.

**F. Testing.** `EnterprisePlatformTests` (8), `EnterpriseTenantIsolationTests` (org isolation, not branch), `enterprise.spec.ts`.

**G. Problems.** Branch isolation is absent; branch transfer has no accept/receive; no branch capacity/scheduling; no cross-branch consolidated statements.

**H. Remaining work.** Decide branch security boundary and enforce; branch-scoped roles/row filters; transfer acceptance; consolidated statements/P&L; cross-branch capacity.

**I. Evidence.** `Application/Enterprise/CaseBranchService.cs`, `WorkcellService`, `EnterpriseService`, `frontend/src/pages/EnterpriseCenter.tsx`; M81.

**J. Final assessment.** 80 · 80 · 70 · 80 · 70 · 70 · 80 · 60.

---

### Feature 44 — Advanced Business Intelligence

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 76.5 · **Confidence:** High

**A. Actual implementation.** `MetricCatalog` with 17 defined metrics; analytics endpoints for executive, production tasks/throughput/cycles, quality NCRs, materials/warehouses/consumption/traceability, finance summary per currency, clinics, suppliers, branches, saved reports (list/create/delete), data quality; per-section permission gates; currency separation; denominator/caps/limits; client CSV export with formula guard. **No report execution from saved definitions, no scheduled reports (`reports.schedule` unused), no server-side export (`reports.export` unused), no report sharing/publication, no BI/warehouse connector, no arbitrary query builder, no long-range history store.**

**B. Backend.** `MetricCatalog`, `ExecutiveService`, `ProductionAnalyticsService`, `QualityAnalyticsService`, `MaterialAnalyticsService`, `FinanceAnalyticsService`, `ClinicAnalyticsService`, `SupplyAnalyticsService`, `BranchAnalyticsService`, `ReportService`, `DataQualityService`, `SavedReport`; endpoints `/analytics/*`, `/reports` CRUD; `reports.view` etc.

**C. Frontend.** `pages/Analytics.tsx` (~17 KB) tabs Exec/Production/Quality/Material/Finance/Customers/Supply/Branches/Reports/Data quality; `Reports.tsx`; real API; screenshot `current-analytics-1440.png`.

**D. UI/UX.** Strong definitions/sources/currency honesty; metric catalog. Gaps: some “NoData” despite open cases in dashboard (semantics/readiness), saved reports are metadata-only, no scheduling/export/share, client-side CSV only.

**E. Actual workflow.** Analytics → metric catalog/executive → drill into production/quality/material/finance/etc. → save report definition → export CSV client-side. Real analytics; report execution is not a full BI job.

**F. Testing.** `AnalyticsTests` (7: units vs cases, elapsed cycle, currency separation, private reports/validated filters, data quality no repair, branch no ranking, cross-org), `analytics.spec.ts`, `reports.spec.ts`.

**G. Problems.** Saved reports cannot be executed/scheduled; no server export; no report sharing; no warehouse/history; metric catalog endpoint has no specific permission beyond auth; KPI semantics can confuse (Active cases NoData vs Open cases 30).

**H. Remaining work.** Execute/schedule reports; server export; sharing; long-range store/warehouse; metric consistency audit; scheduled alerting.

**I. Evidence.** `Application/Analytics/*`, `Api/Endpoints/AnalyticsEndpoints.cs`, `frontend/src/pages/Analytics.tsx`, `Reports.tsx`; `docs/product/batch-94/*`.

**J. Final assessment.** 80 · 80 · 70 · 80 · 80 · 80 · 80 · 60.

---

### Feature 45 — SaaS Subscription & Entitlements

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 60.0 · **Confidence:** High

**A. Actual implementation.** Manual admin metadata: plan catalog (starter/growth/enterprise) with features but no prices/intervals/trials; append-only subscription revisions; allowed transitions; entitlement override → latest plan → legacy grandfather; live usage meters (members/invitations/branches/storage/files) with no quota ledger; tenant provisioning/suspend/reactivate/offboarding export manifests; Saas UI. **No billing provider, payments, invoices, trials, grace period, proration, dunning, quota enforcement beyond partner API, plan-change approval, or platform-admin control plane.**

**B. Backend.** `TenantRegistry`, `SaasSubscription`, `TenantEntitlementOverride`, `ExportManifest`; `SaasTenantService`, `SaasSubscriptionService`, `SaasEntitlementService`, `SaasUsageService`, `SaasExportService`; `/orgs/{orgId}/saas/*`; `saas.read/manage`; M88. `EvaluateAsync` enforced only by `PartnerApiService` (`api.access`).

**C. Frontend.** `pages/Saas.tsx` (~8.6 KB) subscription/entitlements/usage/exports; real API; `saas.spec.ts`.

**D. UI/UX.** Clear manual admin surface, but no price/trial/billing UX; any org Administrator can manage its own plan because `saas.manage` is in the Administrator role; no vendor platform admin.

**E. Actual workflow.** Provision tenant → assign plan/override → view usage → suspend/reactivate → request/export/offboarding. Real metadata; no money changes hands.

**F. Testing.** `SaasPlatformTests` (7: idempotent provisioning, revision history, override beats plan/gates partner API, live usage, suspension, scoped export, cross-org), `saas.spec.ts`.

**G. Problems.** No billing/trials/grace; entitlement enforcement almost absent; no quotas; no platform-admin boundary; not a commercial subscription system.

**H. Remaining work.** Billing provider adapter/contracts, prices/trials/grace/proration/dunning, quota enforcement across features, platform-admin plane, plan-change approvals, revenue reporting.

**I. Evidence.** `Application/Saas/*`, `Api/Endpoints/SaasEndpoints.cs`, `frontend/src/pages/Saas.tsx`; `docs/product/batch-96/97`.

**J. Final assessment.** 60 · 70 · 70 · 60 · 50 · 60 · 70 · 40.

---

### Feature 46 — Partner API & Integration Hub

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 74.0 · **Confidence:** High

**A. Actual implementation.** Versioned partner API (`/api/v1/partner/v1`), partner registry/lifecycle (Draft→PendingReview→Approved/Suspended/Revoked), scoped credentials hashed SHA-256 with prefix/index/expiry/revocation/constant-time compare, v1 DTOs, case/order/handoff/shipment/catalog/invoice endpoints, inbound tracking callback with idempotency, webhook subscriptions with SSRF-validated URLs, delivery history, retry/backoff/dead-letter/replay bookkeeping, integration connectors (FileBased/TestAdapter), exchange packages/jobs/retry, Integrations/Partners UI. **Outbound webhooks are simulated (`DeliveredSimulated`), no HttpClient/live delivery, no HMAC signing, no automatic retry worker, no OAuth/mTLS, scopes only at partner level, no atomic key rotation, no public OpenAPI.**

**B. Backend.** `PartnerApplication`, `PartnerCredential`, `WebhookSubscription/Delivery`, `PartnerCallback`, `ExternalSystem`, `ExchangePackage`, `IntegrationJob`; `PartnerService`, `PartnerCredentialService`, `PartnerApiService`, `SubscriptionService`, `DeliveryService`, `CallbackService`, `IntegrationService`, `ExchangeService`; endpoints partner/admin/v1; `partners.*`, `webhooks.manage`, `integrations.*`; M86.

**C. Frontend.** `pages/Partners.tsx`, `Integrations.tsx`; real API; “simulated” labeled; screenshots/`partner.spec.ts`, `integration.spec.ts`.

**D. UI/UX.** Admin surfaces exist; developer experience limited (no docs portal, no live webhook tester); clear simulated labels.

**E. Actual workflow.** Register partner → review/approve → issue credential/scope → partner calls v1 API → admin creates webhook subscription → delivery rows/retry/replay (simulated) → integration packages/jobs. Real inbound; outbound simulated.

**F. Testing.** `PartnerPlatformTests` (8), `PartnerContractTests` (5), `partner.spec.ts`, `integration.spec.ts`.

**G. Problems.** Simulated outbound; no signing; no auto retry worker; no OAuth/mTLS/key rotation; no API docs; partner isolation is key/scope-based, not a full gateway.

**H. Remaining work.** Live HTTP webhook delivery + HMAC + retry worker; key rotation; OAuth/mTLS; API docs/portal; rate limits; integration logs.

**I. Evidence.** `Application/Integration/*`, `Api/Endpoints/PartnerEndpoints.cs`, `frontend/src/pages/Partners.tsx`, `Integrations.tsx`; M86.

**J. Final assessment.** 80 · 70 · 70 · 80 · 70 · 80 · 90 · 60.

---

### Feature 47 — Enterprise Governance & Audit

**Source:** A+B · **Status:** Mostly Implemented · **Overall:** 71.5 · **Confidence:** High

**A. Actual implementation.** Governance records: scope, regulatory sources, risks, changes (approval/verify/rollback plan), security controls, incidents, privacy inventory, retention policies, data requests, internal reviews, evidence dashboard; audit append-only app-level, unique event id, tenant-filtered reader, CSV export capped, redaction, outbox audit tied to business UoW; permissions and suspended-org write blocks; Records/Governance UI. **No hash chain/signature/WORM/DB trigger; retention policies are free text with no enforcement/archival/deletion job; no legal-hold enforcement; audit rows never pruned; no test of DB-level immutability.**

**B. Backend.** `GovernanceScope/RegulatorySource/RiskEntry/ChangeRecord/SecurityControl/SecurityIncident/PrivacyDataItem/RetentionPolicy/DataRequest/InternalReview`, `AuditEvent`; `GovernanceServices`, `AuditExportService`, `AuditReader`, `OutboxAuditWriter`, `AuditLogHandler`; endpoints `/orgs/{orgId}/governance/*`, `/records`, `/audit`; `audit.read/export`, `retention.manage`, `organization.manage`.

**C. Frontend.** `pages/Records.tsx`, `Governance.tsx` audit; real API; `governance-records.spec.ts`, `governance.spec.ts`.

**D. UI/UX.** Clear evidence/governance records; good provenance. Gaps: retention enforcement absent; audit tamper-resistance only app-level; not all sensitive operations audited (asset downloads not audited).

**E. Actual workflow.** Declare scope/regulatory sources → record risks/changes/controls/incidents/privacy/retention/data requests/reviews → inspect evidence; query/export audit. Real records; no enforcement.

**F. Testing.** `GovernanceRecordsTests` (8), `GovernanceHardeningTests` (4), `AuditExportIntegrationTests` (2), `AuditExportServiceTests` (4), `governance-records.spec.ts`.

**G. Problems.** Not tamper-evident; retention/legal hold not enforced; no scheduled purge/archive; audit coverage gaps; no administrative policy engine.

**H. Remaining work.** Tamper-evident audit (hash chain/WORM), retention/legal-hold jobs, audit coverage matrix, approval policies, risk scoring, governance reporting.

**I. Evidence.** `src/DentalLab.Domain/Governance/Governance.cs`, `Application/Governance/*`, `Infrastructure/Audit/*`, `frontend/src/pages/Records.tsx`, `Governance.tsx`; `docs/release/batch-50` governance closeout.

**J. Final assessment.** 80 · 70 · 70 · 80 · 70 · 70 · 80 · 50.

---

## 18. Detailed Feature Audit 48–50

### Feature 48 — Enterprise Security & Identity

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 70.5 · **Confidence:** High

**A. Actual implementation.** Strong authentication/session/tenancy foundation: ASP.NET Identity password policy (10+, upper/lower/digit, confirmed email, unique), 5-failure/10-min lockout, JWT HS256 15 min, refresh token 32 bytes hashed/14 days/HttpOnly+Secure+SameSite=Strict scoped to auth path, rotation + reuse-family revocation, CSRF on refresh/logout, access token memory-only, login/register rate limiting, anti-enumeration, token-version revocation on suspend/remove/role change, password reset revokes refresh tokens, portal ceiling, tenant query filters + explicit OrgId + blind 404, security headers/no-store, auth audit. **No MFA/TOTP/WebAuthn, SSO/SAML/OIDC/SCIM, password history/expiry, device/session list or per-session revoke, asymmetric keys/key rotation, IP/device risk, secret vault, external penetration test. No security tests for MFA/SSO because absent.**

**B. Backend.** `AuthService`, `MembershipService`, `RoleService`, `JwtIssuer`, refresh token store, `MembershipScopeMiddleware`, `PermissionAuthorization`, `SecurityHeadersMiddleware`, rate limiting; entities `RefreshToken`, `SecurityToken`, `OtpChallenge`; portal scope; migrations. AI permissions not seeded to Administrator.

**C. Frontend.** Login/OTP/register/password/confirm/invite; token bootstrap; CSRF; error localization; account/security UI; `localStorage` only for non-secret prefs; no token in storage. Real.

**D. UI/UX.** Clear login/OTP flows; RTL/mobile; good error states. Gaps: no MFA enrollment, no session/device management, no SSO discover/redirect, no security center.

**E. Actual workflow.** Register → confirm → login (password/OTP) → org workspace → refresh rotation → logout/change password. Real. No MFA/SSO/session list.

**F. Testing.** `M04IdentityTests` (lockout/suspend/refresh reuse/logout/reset/owner/escalation), `M36CookieSessionTests` (cookie-only/rotation/concurrent/CSRF/forged/expired/Secure), `M35OtpTests`, `M36Otp*`, `AuthMembershipScopeTests`, `SecurityAssuranceTests`, `EnterpriseTenantIsolationTests`, `ClinicIsolationTests`, `EffectivePermissionsTests`, `RoleAdminTests`.

**G. Problems.** MFA/SSO are mandatory enterprise gaps; no per-session revocation; HS256 shared key; no secret vault; no pen test; `ai.*` permissions not seeded; `platform.admin` unused.

**H. Remaining work.** MFA/WebAuthn, SSO/OIDC/SAML/SCIM, session/device management, password history, asymmetric keys/rotation, secret vault, pen test, security center.

**I. Evidence.** `src/DentalLab.Infrastructure/Identity/Jwt.cs`, `src/DentalLab.Api/Middleware/*`, `Application/Identity/*`, `docs/security/*`; `docs/security/TOKEN_LIFECYCLE.md`.

**J. Final assessment.** 80 · 60 · 60 · 80 · 80 · 70 · 90 · 50.

---

### Feature 49 — Operational Observability & Recovery

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 57.0 · **Confidence:** High

**A. Actual implementation.** Serilog console + daily rolling file with correlation ID; correlation middleware; OpenTelemetry `ActivitySource`/`Meter` with outbox/job counters; `/health/live` and `/health/ready` (SQL, file-store write probe, outbox lag); `/info`; Ops UI with live DB/migration/queue/storage/service/deployment/recent failures; backup/restore scripts (CHECKSUM/COMPRESSION/VERIFYONLY/SHA-256, scratch DB DBCC/migration compare) with recorded drills. **No OTLP/Prometheus/dashboards/alerting; OTel console exporter only in Development; no pending-migration readiness check; no scheduled backups/retention/encryption/offsite; no file-store backup; no production real-data restore; OpsService hard-codes backup unverified/none; no background job handlers beyond test/integration.**

**B. Backend.** `Diagnostics.cs`, `OutboxRelay`, `JobRunner`, `HealthChecks`, `OpsService`, `AuditReader`, `deploy/windows/Backup-Database.ps1`, `Restore-Verify.ps1`; endpoints `/health/*`, `/api/v1/info`, `/orgs/{orgId}/ops/*`.

**C. Frontend.** `pages/Ops.tsx`, `Release.tsx`; real API; `ops.spec.ts`, `release.spec.ts`.

**D. UI/UX.** Ops page is a real reliability surface; clear health/queue/storage/migration. Gaps: no charts/alerts/incident workflow; “backup unverified” even when scripts exist.

**E. Actual workflow.** Operator opens Ops → checks health/queues/storage/migrations → runs scripts manually → restore verification. No automated monitoring/alerting.

**F. Testing.** `OpsReliabilityTests` (7), `ApiContractTests`, `ops.spec.ts`; backup/restore proof on scratch DB, not real data.

**G. Problems.** No monitoring/alerting; no scheduled backup; restore not proven at scale; no file store backup; no incident management; OTel not exported; readiness can be green on old schema.

**H. Remaining work.** OTLP/Prometheus/dashboards/alerts, scheduled encrypted offsite backups + file store, real-size restore drill, pending-migration readiness, incident/SLO, retention.

**I. Evidence.** `src/DentalLab.Api/Program.cs` health/OTel, `Infrastructure/Diagnostics/Diagnostics.cs`, `deploy/windows/Backup-Database.ps1`, `Restore-Verify.ps1`, `frontend/src/pages/Ops.tsx`; `docs/product/batch-99/backup-and-restore-final-evidence.md`.

**J. Final assessment.** 60 · 50 · 60 · 60 · 60 · 60 · 70 · 40.

---

### Feature 50 — Enterprise Release & Customer Readiness

**Source:** A+B · **Status:** Partially Implemented · **Overall:** 45.5 · **Confidence:** High

**A. Actual implementation.** Windows publish/install/uninstall/verify/version-manifest scripts; self-contained win-x64 + frontend stage; install writes config/ACL/generated JWT key, runs `--migrate`, registers service, polls `/health/ready`; explicit migration command; `/info` version; Release page reads live version/applied/pending migrations; docs for deployment, migration governance, backup/restore, UAT, pilot training, support/incident handover; E2E release specs. **No CI/CD, staging/production, signed installer/code signing, upgrade path (install refuses existing), automated rollback, current release notes, named support owner, independent build reproduction; batch-99 decision is CONDITIONAL NO-GO; current tree dirty.**

**B. Backend.** `--migrate`, `EfDatabaseMigrator`, `/info`, Release page endpoints; no release orchestration service. Deployment scripts.

**C. Frontend.** `pages/Release.tsx`; docs/UAT; real API.

**D. UI/UX.** Release/support page is useful but internal; no customer onboarding portal/training center beyond docs.

**E. Actual workflow.** Publish → stage → install as admin → migrate → health check → register owner; manual update requires uninstall/reinstall. Not a commercial upgrade path.

**F. Testing.** `release.spec.ts` (4), `Drill58Tests` (migration rehearsal), docs/evidence; installer/service round-trip not executed in this audit.

**G. Problems.** No CI/staging/rollback/upgrade/signing; release notes stale (CHANGELOG stops 2026-10-21); no support owner/on-call; build not reproducible from a clean checkout; installed app built from dirty B tree; DB migration divergence.

**H. Remaining work.** CI/CD + artifacts, staging/prod, code signing, upgrade/rollback, release notes/versioning, support/on-call, clean reproducible build, real restore proof, customer acceptance.

**I. Evidence.** `deploy/windows/*`, `docs/release/batch-50/*`, `docs/release-readiness/batch-62/*`, `docs/product/batch-99/go-no-go-decision.md`, `frontend/src/pages/Release.tsx`.

**J. Final assessment.** 50 · 40 · 50 · 50 · 40 · 40 · 60 · 40.

---

## 19. Cross-Feature Dependency Map (summary; full file in companion)

### 19.1 Shared foundations

| Foundation | Consumers | Reality |
|---|---|---|
| Identity/membership/tenant/permission | all org features | Real, strong; branch not a boundary; AI perms not seeded |
| DigitalAsset/IFileStore | Studio, Design, Mesh, Measurement, Comparison, Review, Presentation, Documents, Portal | Real, versioned, authorized; no AV scan/retention purge |
| Case/ProductionTask/Operations | Case Detail, Production, Traveler, CAD/CAM, Workflow, Forecast, Quality, Portal, Copilot | Real; no scheduling/workflow engine |
| Audit/Outbox/Jobs | all writes, notifications, documents, exports | Real; no monitoring/alerting; no retention |
| Notifications | production/quality/review/workforce/portal | In-app only; no email/push; no preferences |
| Analytics read models | Home, Analytics, BI, Customer Success, Copilot | Real but bounded/capped; saved reports not executable |
| Tenant scope/OrgId | SaaS, partner, governance, files | Real; `platform.admin` unused; branch unscoped |
| AI tool registry (B) | Copilot, Workflow, Documents, Forecast, Quality | Real deterministic; no LLM; provider seam dead |
| Design system/shell | all UI | Real but not enforced; nav duplication |

### 19.2 Cross-feature integration findings

1. **Notification Center ↔ Production/Quality/Review/Workforce:** real producers and persisted inbox; **not** connected to portal/email/push; `acknowledgment-required` has no producer.
2. **Digital Studio ↔ Case ↔ Assets:** real; measurements persist per case+asset; scene/annotations local; no per-tooth asset mapping.
3. **Digital Twin ↔ Equipment/Production/Inventory:** in A, read-only projections of placements/workcells/maintenance/operations/stock/holds; **no live telemetry or 3D**; not in installed B.
4. **AI Copilot ↔ Knowledge/Document/Forecast/Quality/Workflow:** tools reuse the same services, good single-source-of-truth; no model; no writes.
5. **AI Automation ↔ Visual Workflow:** both absent; advisor is a refusal; workflow intelligence is analytics, not definitions.
6. **Inventory ↔ Traceability ↔ Traveler:** lot/expiry/movement/genealogy real; traveler lacks operations/PDF; no FEFO/recall.
7. **Quality ↔ CAPA ↔ Production:** backend lifecycle strong; UI CAPA partial; holds don’t block production/shipment.
8. **Clinic Portal ↔ Tracking ↔ Collaboration:** portal/tracking/notes/files real; no design approval, no shared workspace, no realtime.
9. **Commercial ↔ SaaS ↔ Multi-branch:** pricing/agreements/branch analytics real; no quotes/contracts/billing; entitlement enforcement only partner API.
10. **Audit ↔ Security ↔ Governance:** audit append-only app-level; no tamper evidence/retention; security controls real.
11. **Observability ↔ Background jobs ↔ Integrations:** health/outbox lag/tracing real; no alerting/OTLP; webhooks simulated.

### 19.3 Dependency-ordered execution

1. Merge branches + renumber/merge migrations + clean worktree (P0).
2. Stabilize test DB isolation + CI + clean reproducible build (P0).
3. Security/identity: seed AI perms, platform admin boundary, MFA/SSO decision, session management (P1).
4. Shared frontend primitives: nav dedupe, Cases page restructure, tables/tabs/pagers, pre-paint i18n (P1).
5. Core operational gaps: traveler/PDF, holds enforcement, notification preferences, tracking realtime (P1/P2).
6. Capability decisions/builds: scheduler, workflow builder, automation builder, branding, billing (P3 unless business approves).
7. Observability/staging/backup restore/release gates (P1).
8. AI provider decision: only if real LLM is required; otherwise rename/position as deterministic assistance (P1 product decision).

---

## 20. Implementation Score Matrix

**Scoring formula:** `Overall = Σ(weight_i × score_i) / 5`, where scores are 0–5 and weights are Backend 20%, Frontend 15%, UI/UX 15%, Database 10%, Integration 15%, Tests 10%, Security 5%, Production 10%. Dimension columns show 0–100 (`score × 20`). `Source` is A/B/A+B as defined in Chapter 1.

| ID | Feature | Source | Status | Overall | Backend | Frontend | UI/UX | DB | Integration | Tests | Security | Production | Confidence | Critical Missing Work |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---|
| 01 | Enterprise Experience Redesign | A+B | Mostly | 76.5 | 80 | 80 | 70 | 80 | 80 | 60 | 100 | 70 | High | Unify page templates; dedupe nav/search; breadcrumbs; split monoliths |
| 02 | Adaptive Navigation & Workspace | A+B | Mostly | 74.0 | 80 | 80 | 60 | 80 | 70 | 70 | 90 | 70 | High | Workspace presets; server sync; dedupe recent/grouped entries; focus trap |
| 03 | Global Command Center | A+B | Mostly | 77.5 | 70 | 90 | 80 | 70 | 80 | 80 | 80 | 70 | High | Server search/index; permission-aware prefilter; mutating commands |
| 04 | Personalized Executive Dashboard | A+B | Mostly | 73.5 | 80 | 80 | 60 | 80 | 70 | 70 | 80 | 70 | High | True role defaults; per-widget permissions; server layout; KPI-first order |
| 05 | Intelligent Onboarding Academy | A+B | Mostly | 68.0 | 60 | 80 | 70 | 60 | 70 | 70 | 80 | 60 | High | Server progress; localized lesson bodies; assignments/admin |
| 06 | Global Multilingual Experience | A+B | Mostly | 76.0 | 70 | 90 | 70 | 70 | 80 | 80 | 80 | 70 | High | Pre-paint lang/dir; unify locale key; translate backend/content; currency |
| 07 | Advanced Data Workspace | A+B | Partially | 65.0 | 60 | 70 | 70 | 70 | 60 | 60 | 80 | 60 | High | Generic grid; grouping/multi-sort; server views/export jobs; inline edit |
| 08 | Intelligent Notification Experience | A+B | Mostly | 75.5 | 80 | 80 | 70 | 80 | 80 | 70 | 80 | 60 | High | Preferences/mute/digest; archive; realtime; channels |
| 09 | Enterprise Design System 2.0 | A+B | Mostly | 78.5 | 90 | 70 | 70 | 100 | 70 | 70 | 100 | 70 | High | Migrate tabs/pagers/tables; icon/color tokens; docs/enforcement |
| 10 | Premium Responsive Experience | A+B | Mostly | 75.0 | 80 | 80 | 70 | 80 | 70 | 70 | 80 | 70 | High | Mobile authoring parity; 44px floor; full route matrix |
| 11 | Digital Dental Workbench | A+B | Mostly | 80.5 | 80 | 90 | 80 | 80 | 80 | 80 | 80 | 70 | High | Persisted scene; thumbnails; CAD/mesh authoring decision; split page |
| 12 | Dental Anatomy Intelligence | A+B | Mostly | 70.0 | 70 | 80 | 70 | 60 | 70 | 70 | 80 | 60 | High | Surfaces/regions; tooth↔3D mapping; clinical UX validation |
| 13 | Restoration Design Workspace | A+B | Mostly | 72.5 | 70 | 80 | 80 | 70 | 70 | 70 | 80 | 60 | High | Mesh revisions; spatial annotations; CAD integration; split page |
| 14 | Advanced Mesh Intelligence | A+B | Mostly | 78.0 | 90 | 70 | 70 | 80 | 80 | 80 | 80 | 70 | High | GLB/3MF, volume/self-intersection, repair, units, large-mesh proof |
| 15 | Precision Measurement & Analysis | A+B | Mostly | 78.0 | 90 | 70 | 70 | 80 | 80 | 80 | 80 | 70 | High | Server surface-anchor validation; persisted sections; geodesic/volume |
| 16 | Model Comparison & Revision Intelligence | A+B | Mostly | 76.0 | 80 | 80 | 70 | 80 | 70 | 80 | 80 | 70 | High | Registration; exact/adaptive Hausdorff; signed distance; export |
| 17 | Collaborative 3D Review | A+B | Mostly | 79.5 | 90 | 80 | 70 | 90 | 70 | 80 | 90 | 70 | High | SSE/WebSocket; guest/clinic participants; live cursors; export |
| 18 | Laboratory Digital Twin | A | Partially | 61.5 | 60 | 70 | 70 | 70 | 50 | 60 | 80 | 40 | Medium | Merge/renumber M97; spatial/3D; telemetry; production/inventory binding; E2E |
| 19 | CAD/CAM Production Visualization | B | Partially | 64.5 | 60 | 70 | 80 | 60 | 60 | 60 | 80 | 50 | High | CAM job/output/toolpath/telemetry; merge to main |
| 20 | Interactive Dental Case Presentation | B | Partially | 71.5 | 70 | 80 | 80 | 60 | 70 | 80 | 80 | 50 | High | Share tokens/expiry/recipient audit; snapshot; PDF; merge |
| 21 | AI Laboratory Copilot | B | Partially | 67.5 | 60 | 80 | 80 | 60 | 60 | 70 | 90 | 50 | High | Real provider or rename; conversation persistence; actions/confirmation; seed perms; merge |
| 22 | AI Case Intake Assistant | B | Partially | 70.0 | 60 | 70 | 80 | 80 | 70 | 80 | 80 | 50 | High | PDF/OCR; tooth/restoration extraction; confidence; merge |
| 23 | AI Workflow Intelligence | B | Mostly | 72.5 | 70 | 80 | 80 | 70 | 70 | 80 | 80 | 50 | High | Commit/merge; metric history; task transitions; SLA policy |
| 24 | AI Document Intelligence | B | Mostly | 75.0 | 80 | 70 | 70 | 80 | 80 | 80 | 80 | 60 | High | OCR/semantic; page coordinates; formats; malware scan; commit/merge |
| 25 | AI Production Forecasting | B | Mostly | 76.5 | 80 | 80 | 80 | 80 | 70 | 80 | 80 | 60 | High | Capacity/shift model; calibration; drift alerts; commit/merge |
| 26 | AI Quality Pattern Detection | B | Mostly | 76.5 | 80 | 80 | 80 | 80 | 70 | 80 | 80 | 60 | High | Structured defect IDs/severity; exposure denominators; commit/merge |
| 27 | AI Knowledge Assistant | A+B | Partially | 64.0 | 60 | 70 | 70 | 60 | 60 | 70 | 80 | 50 | High | Content index/embeddings; RAG with citations; provider decision |
| 28 | AI Automation Builder | A+B | Foundation | 18.0 | 20 | 10 | 20 | 20 | 10 | 20 | 60 | 10 | High | Rule model/catalogs/canvas/engine/approvals/dry-run/audit |
| 29 | Production Control Tower | A+B | Partially | 69.0 | 70 | 80 | 80 | 70 | 60 | 60 | 80 | 50 | High | Unified tower; realtime; capacity/forecast; alerts/escalation |
| 30 | Intelligent Production Scheduling | — | Not Implemented | 11.5 | 10 | 10 | 10 | 0 | 10 | 10 | 60 | 10 | High | Define capacity/shift policy; scheduler/optimizer; conflicts; UI |
| 31 | Digital Manufacturing Traveler | A+B | Partially | 63.0 | 60 | 70 | 70 | 60 | 60 | 60 | 80 | 50 | High | Unified traveler incl. operations; PDF/sign-off/share; print CSS |
| 32 | Equipment Intelligence Center | A+B | Partially | 68.0 | 60 | 80 | 70 | 70 | 70 | 70 | 80 | 50 | High | Downtime/OEE; calibration gates; recurring maintenance; telemetry |
| 33 | Smart Inventory & Material Traceability | A+B | Mostly | 81.5 | 80 | 90 | 80 | 90 | 80 | 80 | 80 | 70 | High | Lot master; FEFO/recall; stock count/valuation; auto-reorder |
| 34 | Quality Intelligence & CAPA | A+B | Mostly | 73.5 | 80 | 60 | 70 | 80 | 80 | 80 | 80 | 60 | High | CAPA UI; preventive actions; effectiveness monitoring; hold enforcement |
| 35 | Visual Workflow Builder | — | Not Implemented | 3.0 | 0 | 0 | 0 | 0 | 0 | 0 | 60 | 0 | High | Definitions/versioning/canvas/engine/monitoring/tests |
| 36 | Premium Clinic Portal | A+B | Mostly | 81.0 | 80 | 90 | 80 | 80 | 80 | 80 | 90 | 70 | High | Branding; pricing/invoices; design approval; notifications; realtime |
| 37 | Interactive Case Tracking | A+B | Partially | 63.0 | 60 | 80 | 70 | 60 | 50 | 60 | 80 | 50 | High | Clinic milestones; realtime/push; delay/ETA; carrier integration |
| 38 | Digital Prescription Experience | A+B | Mostly | 77.0 | 80 | 80 | 80 | 80 | 80 | 70 | 80 | 60 | High | Signed prescription; clinical history/consent; tooth attachments; PDF |
| 39 | Clinic Collaboration Workspace | A+B | Partially | 58.0 | 50 | 70 | 70 | 60 | 50 | 60 | 70 | 40 | High | Clinic design approval/revision; shared threads/mentions; guests/realtime |
| 40 | Branded Customer Experience | — | Not Implemented | 12.5 | 10 | 10 | 10 | 10 | 10 | 10 | 60 | 10 | High | Branding model/UI; custom domain/TLS; email templates; isolation |
| 41 | Customer Success Intelligence | A+B | Partially | 63.5 | 70 | 70 | 60 | 60 | 60 | 60 | 80 | 50 | High | Health scoring; segmentation/retention; CSAT trend; playbooks/alerts |
| 42 | Advanced Commercial Intelligence | A+B | Partially | 64.0 | 60 | 70 | 70 | 70 | 60 | 60 | 80 | 50 | High | Quote/contracts/tiers; discount approvals; price history; margin |
| 43 | Enterprise Multi-Branch Operations | A+B | Mostly | 74.0 | 80 | 80 | 70 | 80 | 70 | 70 | 80 | 60 | High | Branch security boundary; transfer acceptance; consolidated P&L |
| 44 | Advanced Business Intelligence | A+B | Mostly | 76.5 | 80 | 80 | 70 | 80 | 80 | 80 | 80 | 60 | High | Execute/schedule reports; server export; sharing; warehouse |
| 45 | SaaS Subscription & Entitlements | A+B | Partially | 60.0 | 60 | 70 | 70 | 60 | 50 | 60 | 70 | 40 | High | Billing provider; trials/grace; quota enforcement; platform admin |
| 46 | Partner API & Integration Hub | A+B | Mostly | 74.0 | 80 | 70 | 70 | 80 | 70 | 80 | 90 | 60 | High | Live webhooks/signing; retry worker; OAuth/mTLS; docs |
| 47 | Enterprise Governance & Audit | A+B | Mostly | 71.5 | 80 | 70 | 70 | 80 | 70 | 70 | 80 | 50 | High | Tamper evidence; retention/legal-hold jobs; audit coverage |
| 48 | Enterprise Security & Identity | A+B | Partially | 70.5 | 80 | 60 | 60 | 80 | 80 | 70 | 90 | 50 | High | MFA/SSO/SCIM; session management; key rotation; secret vault |
| 49 | Operational Observability & Recovery | A+B | Partially | 57.0 | 60 | 50 | 60 | 60 | 60 | 60 | 70 | 40 | High | OTLP/metrics/alerts; scheduled encrypted backups; real restore drill |
| 50 | Enterprise Release & Customer Readiness | A+B | Partially | 45.5 | 50 | 40 | 50 | 50 | 40 | 40 | 60 | 40 | High | CI/CD; staging/prod; signing; upgrade/rollback; reproducible build |

### 20.1 Status totals (best available implementation)

| Status | Count | % of 50 |
|---|---:|---:|
| Fully Implemented | 0 | 0% |
| Mostly Implemented | 28 | 56% |
| Partially Implemented | 18 | 36% |
| Backend Only | 0 | 0% |
| Frontend Only | 0 | 0% |
| Demo / Mock Only | 0 | 0% |
| Foundation Only | 1 | 2% |
| Blocked | 0 | 0% |
| Not Implemented | 3 | 6% |
| Deprecated / Legacy | 0 | 0% |
| Not Verified | 0 | 0% |

**Source distribution:** 8 features (19–26) are not in the main checkout and exist only in the unmerged feature worktree; 1 (18) exists only as an untracked change in the main tree; 27/28 exist in both; the remaining 41 are implemented in both trees (with the caveats in each feature section). **No single build contains all 50.**

**Average overall score:** **66.2 / 100**.  
**Median:** ~73.5. The average is pulled down by absent automation/scheduler/branding and release/observability.

### 20.2 Dimension averages (across all 50)

| Dimension | Score /100 | Interpretation |
|---|---:|---|
| Backend / Business Logic | 67.2 | Strong core; absent engines/provider and incomplete commercial logic drag it down |
| Frontend / Functional | 69.8 | Real pages/APIs; some features UI-partial; monoliths |
| UI/UX / Visual | 66.6 | Several premium surfaces; inconsistent navigation/legacy pages |
| Database / Persistence | 67.8 | Rich schema/tenant filters; branch/migration divergence and free-text fields |
| Integration / E2E | 63.8 | Real chains; branch-only features, simulated webhooks, missing realtime/engines |
| Testing / Verification | 65.8 | Good unit/feature tests; full suites not green; no load/restore/pen |
| Security / Permissions | 79.4 | Best dimension; strong authz/tenant; no MFA/SSO, permission drift |
| Production Readiness | 53.8 | Weakest dimension; no CI/staging/monitoring/upgrade/rollback |

### 20.3 Core vs AI vs Enterprise slices

| Slice | Backend | Frontend | UI/UX | DB | Integration | Tests | Security | Production | Read |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Core operational (1–17, 29–39, 42–44) | 70.0 | 73.9 | 67.4 | 70.6 | 67.1 | 67.1 | 80.6 | 58.7 | Usable vertical product with premium surfaces |
| AI/automation (21–28) | 63.8 | 67.5 | 70.0 | 66.3 | 61.3 | 70.0 | 78.8 | 48.8 | Deterministic analytics, not AI; automation absent |
| Enterprise/commercial (45–50) | 68.3 | 60.0 | 63.3 | 68.3 | 61.7 | 63.3 | 76.7 | 46.7 | Metadata/governance foundation, not SaaS-ready |

---

## 21. Architecture and Code Quality Findings

### 21.1 Highest-severity findings

| ID | Finding | Evidence | Impact |
|---|---|---|---|
| A-01 | **Two divergent product states and migration histories** | A `M97_LabDigitalTwin`; B `M97_CaseIntake`…`M101_QualityIntelligence`; installed app/Dev DB on B; main code on A | Cannot reproduce, merge, or safely migrate; Twin 500 in installed DB; future migrations may drop/ignore tables |
| A-02 | **Dirty/uncommitted feature work** | B: 126 changes, 56 untracked incl. MP23–26/M98–M101; A: Twin untracked | Installed product cannot be rebuilt from a commit; release evidence is not reproducible |
| A-03 | **Test-suite isolation is broken in A** | 506/614 pass, 108 fail; targeted reruns of two failures pass | The suite is not a trustworthy release gate |
| A-04 | **Frontend build gate fails in A** | 8 TS2307 `vitest` errors; `test:unit` binary missing | Canonical build/test gate red in the audited checkout |
| A-05 | **No CI/CD or staging** | no `.github/`, no pipeline; local SQL only | No repeatable deployment or regression gate |
| A-06 | **God services/pages** | `TwinService` 1,152 lines; `ReviewService` 1,142; `DocumentIntelligenceService` 51 KB; `CaseDetail.tsx` 213.8 KB; `Studio.tsx` 202.7 KB; `strings.ts` 672.8 KB | High change risk, slow review, inconsistent UX |
| A-07 | **AI provider seam is dead** | `IAiProvider`/`LocalDeterministicAiProvider` registered but never called | “AI” claims rest on deterministic templates; misleading architecture |
| A-08 | **Permission drift** | `workflow.*`, `automation.*`, `reports.schedule/export`, `pricing.approve`, `shipping.claim-manage`, `downtime.record`, `portal.approve` unused; `ai.*` not seeded | False authorization coverage; features/routes silently absent |
| A-09 | **Branch is not a security boundary** | `Membership.BranchId`/JWT claim not enforced in stores | Multi-branch feature cannot claim branch isolation |
| A-10 | **No workflow/scheduling/automation domain** | no definition/engine/optimizer entities | Features 28/30/35 are absent; visual canvas would be fake |

### 21.2 Code-quality findings

- **Duplication:** three/four navigation registries (`NAV_GROUPS`, `dests`, `LANDING_OPTIONS`, `knownRouteKeys`), 13 hand-rolled tablists, 10+ hand-rolled pagers, repeated CSV builders, two saved-view systems, two dashboard personalization stores.
- **Layering:** generally correct; API slices and Infrastructure stores occasionally carry presentation/business composition that belongs in Application. No circular project references found.
- **Validation:** FluentValidation is manually registered per DTO (hundreds of registrations) — explicit but easy to omit; many endpoint-level ad-hoc checks remain.
- **Transactions:** outbox/unit-of-work design is strong; some multi-step flows (e.g., document processing/review, review close, CAPA) rely on service-level guards rather than a single transaction boundary; tests cover many races.
- **Concurrency:** `RowVersion` and unique indexes are used widely; targeted concurrency tests exist (task start/complete, notification dedupe, receipt, NCR).
- **Frontend state:** no global store is appropriate at this size, but page-local state duplication and 28-hook Home fan-out are performance/maintainability risks.
- **Accessibility:** strong baseline, incomplete focus trapping/skip links/combobox semantics; 36px controls below the 44px floor.
- **Documentation drift:** `docs/product-completion/module-completion-matrix.md` says Notifications/SaaS/Automation are NOT IMPLEMENTED; notifications and SaaS now exist. `docs/release/KNOWN_GAPS_AND_DECISIONS.md` says dentist portal missing; portal exists. `docs/operations/local-setup.md` says asset versioning not implemented; it is. `README.md` still describes M03/M04; the product is far beyond. This undermines documentation as evidence.

---

## 22. Hidden Defects and Technical Debt

### 22.1 P0 (release/security/integrity)

1. **Migration/branch divergence** (A-01/A-02). Two M97s; installed DB ahead of main code; Twin 500 observed.
2. **Non-reproducible build**: installed `1.0.0+acf5eea` does not correspond to a clean commit; MP23–26 and M98–M101 untracked/modified.
3. **Test suite not green**: A 108/614 failures; B full suite aborts after 408. Targeted tests pass, so this is primarily isolation/reset and possibly environment, but it blocks release confidence.
4. **Frontend build gate failure in A** (vitest resolution) and no CI to catch it.
5. **No staging/production, backup for real data unproven, no monitoring/alerting**; project’s own decision is CONDITIONAL NO-GO.

### 22.2 P1 (functional/UX/security)

6. **Auth bootstrap 401 race**: every hard navigation/reload calls `effective-permissions` before silent refresh; 36/36 A and 9/9 B captured failures were this 401 in runtime captures. UI recovers, but widget-level errors/noise are possible.
7. **Twin runtime 500** in A against installed DB; no Twin table in Dev; untracked migration.
8. **Navigation duplication/clutter**: Recent/Pinned/grouped entries repeat (Copilot/Home/Intake), sidebar exceeds viewport, duplicate search inputs.
9. **Cases page hierarchy**: permanent new-case wizard above list, duplicate “Cases”/“Search” labels, saved-view controls bolted on.
10. **AI permissions not seeded**: non-owner administrators cannot use Copilot/legacy AI unless custom role; hidden 403s.
11. **Quality holds do not block production/inspection/shipment**; only export is blocked. A real quality escape risk.
12. **Branch not isolated**: a branch-assigned member can read other branches with org permissions.
13. **No pending-migration readiness check**: `/health/ready` can be green on an old schema.
14. **Ops backup state hard-coded “unverified/none”** even where scripts exist; no scheduled backup/alerting.
15. **Saved reports cannot execute/schedule/server-export**; BI is read-only dashboard + client CSV.
16. **Webhooks simulated**, no signing/retry worker; partner outbound is not production.
17. **SaaS entitlement enforcement only on partner API**; any org Administrator can manage its own plan; no platform-admin boundary.
18. **Job Pack omits operations and has no print CSS/PDF/share**; traveler is fragmented.

### 22.3 P2/P3

19. **i18n pre-paint flash** and unscoped `dl.lang` for API locale; untranslated Studio/Finance/Governance literals; raw currency; forced `en-US` in places.
20. **Analytics inconsistency**: “Active cases: NoData” while dashboard shows 30 open cases (semantic/readiness mismatch).
21. **Command Center client fan-out**: 12 requests/query, no server ranking/index; limited users trigger 403s.
22. **Notifications**: no preferences/mute/digest/archive/realtime; one event has no producer.
23. **Data workspace only Cases/Queue**; no grouping/multi-sort/generic grid.
24. **Academy bodies English-only**, local progress, no assignments.
25. **Dashboard default order** puts onboarding/OTP before KPIs; role defaults are heuristic.
26. **File pipeline no AV scan/retention purge**; asset downloads not audited.
27. **No OCR/semantic search/AI provider**; AI features are deterministic.
28. **No external carrier/billing/email/SMS/CAD/CAM/device adapters**; all simulated or absent.
29. **No load/fault-injection/multi-instance/real restore/penetration tests**.

---

## 23. Remaining Work

> Full task details and acceptance criteria are in `DENTALLAB-OS-50-FEATURE-BACKLOG.md`. This chapter lists the priority shape.

### P0 — Critical (must precede any customer data)

| Task | Feature(s) | Work | Acceptance | Complexity |
|---|---|---|---|---|
| P0-01 | 18–26, 50 | Freeze both worktrees; merge/renumber M97–M101; single migration chain; commit all AI suite/Twin code | Clean clone builds; DB migrates from empty to one head; installed app reproducible from commit | Very High |
| P0-02 | all | Fix test DB isolation/reset and rerun full integration suites | A and B full suites green on clean DB; failures triaged | High |
| P0-03 | 1,10,50 | Fix frontend build/test gate in A (vitest install/config) | `npm ci && npm run build && npm run test:unit` green | Low |
| P0-04 | 49,50 | CI pipeline: build, typecheck, unit, arch, integration, E2E smoke, artifact hash | Pipeline runs on every PR; artifacts reproducible | High |
| P0-05 | 49,50 | Staging host, TLS/DNS, secrets, scheduled backup, restore drill, monitoring/alerting | Staging smoke; restore RPO/RTO proof; alerts; named owner | High |

### P1 — High (commercial SaaS baseline)

| Task | Feature(s) | Work | Acceptance | Complexity |
|---|---|---|---|---|
| P1-01 | 2,1 | Navigation IA cleanup: dedupe Recent/Pinned/groups, collapse groups, skip link, focus trap, mobile IA | One destination per context; keyboard/screen-reader pass; no duplicate labels | Medium |
| P1-02 | 1,7 | Cases page restructure: wizard on demand, single search, saved views in toolbar, table/card parity | Primary list above fold; keyboard/a11y; E2E updated | Medium |
| P1-03 | 21–27 | AI positioning decision: real provider vs rename as deterministic assistance; seed `ai.read`; add provider adapter/secrets/cost/timeout only if approved | Product copy honest; admin access; provider path tested if built | High |
| P1-04 | 31,34 | Traveler: include operations/materials/QC/sign-off; server projection; PDF + print CSS | One immutable traveler PDF/share; tests | High |
| P1-05 | 34 | CAPA UI: investigation edit/close, action create/complete/verify/close, lists | Full CAPA lifecycle usable in UI; second-person verification | Medium |
| P1-06 | 8,37,39 | Notification preferences/realtime/portal collaboration: design approval for clinic, delay notifications | Clinic can approve/reject design; notifications delivered in-app/push per policy | High |
| P1-07 | 43,48 | Decide and enforce branch boundary; MFA/SSO/session management | Branch-scoped access tests; MFA/SSO flows; session revoke | High |
| P1-08 | 44,45 | Report execution/scheduling/server export; billing provider/quotas/platform admin | Scheduled report artifact; billing lifecycle; entitlement enforcement | High |
| P1-09 | 49 | OTLP/Prometheus/metrics/alerts; pending-migration health; real-size restore | Dashboards/alerts; readiness reflects schema; restore proof | High |

### P2 — Medium (premium polish/product depth)

| Task | Feature(s) | Work | Acceptance | Complexity |
|---|---|---|---|---|
| P2-01 | 6 | Pre-paint lang/dir; unify locale key; translate remaining literals; currency policy | No RTL flash; no raw keys/literals; locale tests | Medium |
| P2-02 | 7 | Generic data workspace: grouping/multi-sort/server views/export jobs | Cases/Queue/Inventory/Finance use same grid contract | High |
| P2-03 | 4,3 | Dashboard role/widget contract; server layout; server search index | Role-correct widget availability; fast global search | Medium |
| P2-04 | 12,13 | Anatomy surfaces/regions; spatial design annotations; tooth↔3D mapping | Clinical UX validated; tests | High |
| P2-05 | 16,15 | Registration/exact comparison; persisted sections; server anchor validation | Accurate comparison; no off-surface anchors | Medium |
| P2-06 | 33,32 | Lot master/FEFO/recall; downtime/calibration gates/OEE | Recall workflow; held/expired stock blocked | High |
| P2-07 | 36,38,41,42 | Portal branding/pricing/notifications; prescription PDF/signature; customer success; quotes/contracts | Commercial workflows end-to-end | High |

### P3 — Advanced / conditional

| Task | Feature(s) | Work | Acceptance | Complexity |
|---|---|---|---|---|
| P3-01 | 28,35 | Automation/workflow builder + execution engine | Definitions/versioning/approvals/execution/audit; not a canvas-only fake | Very High |
| P3-02 | 30 | Production scheduler/optimizer/capacity | Real constraints/conflicts/what-if; no fake capacity | Very High |
| P3-03 | 40 | Branding/white-label/custom domain/email | Tenant-safe branding; TLS/domain verification | High |
| P3-04 | 21–27 | Real LLM/OCR/RAG/ML only where data/privacy/economics justify | Provider eval, cost, privacy, quality, human review | Very High |
| P3-05 | 18 | Spatial 3D twin/telemetry | Coordinates/floor plan/live equipment status | Very High |

---

## 24. Priority Roadmap (dependency order)

1. **Stabilize source of truth** (P0-01/P0-02/P0-03): merge branches, one migration chain, clean tree, green builds/tests.
2. **Release engineering** (P0-04/P0-05): CI, staging, secrets, backup/restore, monitoring.
3. **Identity/authorization hardening** (P1-07, AI perms): MFA/SSO decision, branch boundary, platform admin, session management.
4. **Shared frontend system** (P1-01/P1-02/P2-01): nav IA, Cases, tokens, i18n, accessibility.
5. **Core operational completeness** (P1-04/P1-05/P1-06): traveler, CAPA UI, portal collaboration/tracking, notifications.
6. **Commercial/enterprise** (P1-08, P2-07): reporting, billing, branding, contracts, customer success.
7. **Advanced 3D/analytics** (P2-04/P2-05/P2-06, P3-05): anatomy/design/comparison/twin.
8. **Automation/scheduling/AI** (P3-01/P3-02/P3-03/P3-04): only after product decisions and foundations.

This order is derived from actual dependencies: everything depends on identity/tenant; AI/Billing/Branding depend on permissions/entitlements; Traveler depends on operations/inventory/quality; Workflow/Automation share a definition/execution engine; Twin depends on equipment/production/inventory.

---

## 25. Verification Limitations

1. **No source changes / no migrations were made.** Runtime screenshots used synthetic E2E/dev data; no real patient data was touched.
2. **Full E2E not re-run.** 87 A/94 B Playwright specs exist; only targeted runtime navigation and screenshots were performed. Historical green claims were not accepted as current proof.
3. **Integration suites not green.** A 506/614; B 408 passed then host crash. Targeted failing A tests pass alone; full-suite isolation remains unproven.
4. **Frontend build in A failed** because `vitest` is missing from that checkout’s node_modules; this may be an environment/install issue, but the canonical gate did not pass.
5. **Browser coverage**: 1440×900 and 390×844; not 1280/1024/768/360; not all 52 org routes. Screenshots are real but limited.
6. **Auth bootstrap 401** was observed but not root-caused to a single line; it recovers, so it is recorded as a transient defect, not a confirmed data leak.
7. **Twin 500** was observed against the installed Dev DB; it is explained by missing `twin` schema/migration, not debugged as a separate Twin logic bug.
8. **No production/staging environment, no real backup/restore, no load/soak/fault-injection/penetration/vulnerability scan, no multi-instance test.** AI/provider/carrier/billing/email/SMS/device integrations were not exercised because they do not exist or are simulated.
9. **Docs conflict.** Where docs say “implemented” but source/runtime disagree, source/runtime wins; where source is branch-only, the feature is marked with its source and release gap.
10. **Audit date**: 2026-11-08. The worktrees are dirty; findings may change after commits/merges.

---

## 26. Final Product Maturity Assessment

### 26.1 Maturity by dimension

| Dimension | Level | Verdict |
|---|---|---|
| Backend/domain | **Mature Vertical SaaS (4/6)** | Rich, tested core; strong tenant/authz; missing engines/providers and some commercial logic |
| Frontend | **Functional Application → Mature Vertical SaaS (3–4/6)** | Real pages, 3D, analytics; monoliths/nav inconsistency/build gate |
| UI/UX | **Premium SaaS on selected surfaces (4/6)** | Review/Design/Studio/Analytics/Portal are strong; older lists still CRUD-like; a11y/responsive gaps |
| Data/persistence | **Mature (4/6)** | 148 tables, tenant filters, row versions; migration divergence and free-text quality fields |
| Integration | **Functional (3/6)** | Real end-to-end flows; branch-only features, simulated webhooks, no realtime/engines |
| Testing | **Functional (3/6)** | Good unit/feature tests; full suites not green; no load/restore/pen |
| Security | **Mature foundation (4/6)** | Strong authz/tenant/token controls; no MFA/SSO/pen test; permission drift |
| Production/release | **Early (2/6)** | Scripts exist; no CI/staging/monitoring/upgrade/rollback; conditional no-go |

### 26.2 Product maturity level

**Best available product:** **Level 4 — Mature Vertical SaaS (early)**, with selected **Level 5 (Premium SaaS)** surfaces (portals, 3D review, analytics, clinic portal, copilot UI).  
**Main checkout alone:** **Level 3 — Functional Application** because 8 major AI/3D features are absent and Twin is unmerged.  
**Enterprise-ready platform:** **No.** Release integrity, MFA/SSO, observability, billing, upgrade/rollback and operational ownership are not there.

### 26.3 Most important strengths

1. Real domain depth in cases, production, quality, inventory, finance, portal, files, design/review and analytics.
2. Strong tenant/permission/session security foundation and blind-404 discipline.
3. Real 3D/mesh/measurement/comparison/review algorithms, not visual mockups.
4. Honest deterministic analytics/forecasting/quality statistics with denominators and limitations.
5. A design language that, on its best pages, feels genuinely specialized for dental laboratories.
6. Extensive docs/test evidence and a project culture that distinguishes verified vs unverified work.

### 26.4 Most important weaknesses

1. **No reproducible single product**: branch/migration divergence + dirty worktrees.
2. **No green release gate**: integration isolation failures, B host crash, A frontend build failure, no CI.
3. **“AI” is deterministic**, not generative/ML; no provider, OCR, embeddings, or conversation persistence.
4. **Automation/scheduling/visual workflow/branding are absent**, and were not faked (a positive, but a product gap).
5. **SaaS/commercial layer is metadata**, not billing/entitlements; no platform-admin control plane.
6. **Observability/recovery/release are early**; no staging/production, alerting, real restore or upgrade path.
7. **UX inconsistency/nav duplication** undermines the premium feel; mobile authoring and accessibility are incomplete.
8. **Permission and documentation drift** create false confidence and stale guidance.

### 26.5 What Morvariz can actually do today

**It can** run a single-lab Windows deployment (B) with real multi-tenant orgs, cases/prescriptions, production tasks/operations, QC/rework, inventory/procurement, finance invoices/payments, design approvals/handoffs, digital assets, 3D review/measurement/comparison, clinic portal/orders, analytics, notifications, governance/audit, partner API (inbound) and deterministic copilot/analytics.  
**It cannot yet** claim a reproducible enterprise release, real AI, autonomous automation, optimized scheduling, visual workflow authoring, white-label branding, live webhooks, billing/entitlements, MFA/SSO, or proven disaster recovery.  
**It should not** be sold as “AI-powered” or “Enterprise-ready” without qualification; the honest label is “dental-lab vertical SaaS with deterministic assistance and strong domain workflows, in pre-production hardening.”

### 26.6 Final verdict

- **Fully Implemented:** 0/50.
- **Mostly Implemented:** 28/50.
- **Partially Implemented:** 18/50.
- **Foundation Only:** 1/50.
- **Not Implemented:** 3/50.
- **Overall score:** **66.2/100** (best available), **~55/100** if restricted to the main checkout.
- **Confidence in findings:** High for source/test/runtime evidence; Medium for branch-only features not fully exercised; Low for production recovery/scale (not testable here).
- **Recommendation:** **Conditional continuation, not release.** First fix P0 source/migration/test/release integrity; then P1 security/UX/operational gaps; then decide whether automation/scheduling/AI are truly in product scope.

---

## Appendix A — Evidence Index

### A.1 Fresh runtime screenshots (this audit)

All under `docs/audits/evidence/`; viewport 1440×900 or 390×844, synthetic data.

| Screenshot | Page | Source | Notes |
|---|---|---|---|
| `current-home-1440.png` | Dashboard | A (current tree, Dev DB) | Real counts; onboarding/OTP above KPIs |
| `current-cases-1440.png` | Cases | A | Permanent wizard, duplicate search/labels |
| `current-case-detail-1440.png` | Case detail | A | Operations overview/tabs |
| `current-production-1440.png` | Production | A | Empty board in synthetic org |
| `current-studio-1440.png` | Digital Studio | A | Empty state; honest local-only |
| `current-inventory-1440.png` | Inventory | A | Materials command center |
| `current-quality-1440.png` | Quality Center | A | Genealogy |
| `current-analytics-1440.png` | Analytics | A | Metric catalog/statuses |
| `current-twin-1440.png` | Digital Twin | A | **500 error evidence** (missing twin schema) |
| `current-home-390.png`, `current-cases-390.png`, `current-studio-390.png` | Mobile | A | Skeleton/cards/empty state |
| `feature-copilot-1440.png` | Copilot | B installed | Local deterministic labels |
| `feature-intake-1440.png` | Intake | B | Empty queue |
| `feature-workflow-1440.png` | Workflow intelligence | B | Real metrics/map |
| `feature-forecasting-1440.png` | Forecasting | B | Readiness/model limits |
| `feature-quality-intel-1440.png` | Quality intelligence | B | Denominators/limits |
| `feature-documents-1440.png` | Document intelligence | B | Inventory/queues |
| `feature-cadcam-1440.png` | CAD/CAM | B | Read-only visualization |
| `feature-presentation-1440.png` | Case presentation | B | Internal presentation |
| `reload-after-7s-1440.png` | Dashboard after reload | A | Session-restore recovery |
| `runtime-observations.json`, `feature-runtime-observations.json` | Network/console | A/B | 401/500 evidence |

### A.2 Historical evidence used for corroboration (not fresh proof)

- `docs/product/enterprise-experience-redesign/evidence/*`
- `docs/product/personalized-executive-dashboard/evidence/*`
- `docs/product/digital-dental-workbench/evidence/*`
- `docs/product/restoration-design/evidence/*`
- `docs/product/collaborative-review/evidence/*`
- `docs/product/mesh-intelligence/evidence/*`
- `docs/product/model-comparison/evidence/*`
- `docs/product/precision-measurement/evidence/*`
- `docs/qa/evidence/*`
- `docs/engineering/batch-108/evidence/*`

### A.3 Primary source index

- Architecture/DI: `src/DentalLab.Api/Program.cs`, `src/DentalLab.Infrastructure/DependencyInjection.cs`, `src/DentalLab.Api/Middleware/*`, `src/DentalLab.Api/Authorization/*`.
- Tenant/data: `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`, `Configurations/*`.
- AI/statistics: `src/DentalLab.Application/AI/*`, `Workflows/*`, `Documents/*`, `Forecasting/*`, `QualityIntelligence/*` (B).
- 3D: `src/DentalLab.Application/Mesh/*`, `Studio/*`, `Comparison/*`, `Reviews/*`; `frontend/src/studio/*`.
- Frontend shell/UX: `frontend/src/components/layout.tsx`, `ui.tsx`, `dashboardWidgets.ts`, `dataWorkspace*`, `academy*`; `frontend/src/pages/*`.
- Tests: `tests/DentalLab.UnitTests/*`, `tests/DentalLab.IntegrationTests/*`, `frontend/e2e/*`, `frontend/e2e-mock/*`.
- Release/ops: `deploy/windows/*`, `scripts/*`, `docs/release/*`, `docs/release-readiness/*`.

---

## Appendix B — Companion Files

- `docs/audits/DENTALLAB-OS-50-FEATURE-MATRIX.csv` — machine-readable 50-row matrix.
- `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` — prioritized backlog with acceptance criteria.
- `docs/audits/DENTALLAB-OS-DEPENDENCY-MAP.md` — cross-feature dependency graph and shared foundations.
- `docs/audits/DENTALLAB-OS-UI-UX-FINDINGS.md` — page-by-page UI/UX, responsive, accessibility, localization findings.

**End of report.**


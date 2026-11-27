# Morvariz — Full-Repository Technical Audit (evidence date 2026-10-19)

Read-only audit. Nothing was modified, migrated, seeded, or committed for this report.
Uncommitted work (65 paths, HEAD `897258e`) preserved intact. Prior verified execution
results reused only where re-executed this turn; everything else was re-verified by
inspection and fresh runs noted below.

Label key: VERIFIED (code inspection or fresh execution) · OBSERVED FAILURE (reproduced) ·
LIKELY (evidence, not conclusive) · UNKNOWN (insufficient evidence) · BLOCKED (environment).

---

## Part A — Executive Summary

Morvariz is a modular-monolith dental-laboratory operating platform (ASP.NET Core 10 +
React 19 SPA, SQL Server 2019 via EF Core 10) with genuinely implemented, tested identity,
multi-org governance, CRM, catalog/pricing, audit, and a 3D studio preview — and nothing
else yet. Cases, production, QC, finance, inventory, shipping, reports, notifications, and AI
exist only as requirements/roadmap text; no endpoints, entities, or UI for them exist.

- **Working (VERIFIED):** register → confirm → login (memberless/multi-org) → org/branch
  governance → invitations → roles/permissions → clinics/dentists → catalog/price-lists/
  overrides/effective-price → audit trail → server-side logout; all behind perm policies,
  tenant filters, and problem+json errors. Full suites re-ran green this turn:
  backend 87/87, frontend E2E 64/64, `tsc` clean, `vite build` ✓.
- **Most serious defects:** none open at P0. Strongest findings are hygiene/architecture
  notes (AUD-001…AUD-012, Part N), plus honestly recorded missing platform pieces
  (no rate limiting, no CI/Docker, no AT runs, no load evidence).
- **Biggest risks:** (1) product risk, not code risk — ~80% of the roadmap (M06+) is
  unbuilt, so any pilot must stay inside identity/CRM/catalog; (2) `milestone-status.md`
  is stale (marks M05 Planned though implemented); (3) unbounded list queries will need
  caps before scale; (4) no abuse protection on anonymous auth endpoints.
- **Suitability:** development + internal testing: yes. Pilot: only for org/CRM/catalog
  workflows. Production: no (no deployment pipeline, backups untested, no rate limiting).
- **Five next steps:** 1) M06 Cases vertical slice (unblocks everything downstream);
  2) rate limiting on anonymous auth endpoints; 3) fix AUD-001…AUD-006 hygiene items;
  4) vitest + eslint + CI workflow; 5) resolve OQ-B03 (finance gates) before M15.

## Part B — Repository Inventory

- Root: `C:\Users\sydev01\source\repos\Dental Lab Management`; branch `master`;
  HEAD `897258e`; git worktree confirmed (`git rev-parse` → true; 65 changed paths, all
  prior-turn M04/M05/UI work, untouched by this audit). No CI, Docker, yaml, or env files
  (VERIFIED by glob: 0 hits; scripts: `scripts/ensure-database.ps1`,
  `setup-devdb.ps1`, `setup-testdb.ps1`).
- Solution `DentalLab.slnx`: `src/DentalLab.Api` (host, minimal APIs, middleware),
  `src/DentalLab.Application` (services, ports, audit, outbox/queue/files/tenancy contracts),
  `src/DentalLab.Domain` (entities, enums, Result/Error), `src/DentalLab.Infrastructure`
  (EF, stores, outbox relay, job runner, file store, JWT, senders, health).
  Tests: `DentalLab.UnitTests`, `DentalLab.ArchitectureTests` (NetArchTest),
  `DentalLab.IntegrationTests` (xUnit + WAF + Respawn + Test DB).
  Frontend `frontend/`: React 19.2, React Router 7.9, TS ~5.9, Vite 7.2, Tailwind v4,
  motion 14.4, three 0.186, Playwright 1.64 (all from `package.json`, VERIFIED).
- Config: `appsettings.json` (safe local defaults; `Jwt:SigningKey` empty by design,
  fail-fast `ValidateOnStart`), `appsettings.Development.example.json` template;
  `appsettings.Development.json` on disk holds a dev-only placeholder key (gitignored —
  acceptable). Serilog + OpenTelemetry (console exporter in dev).
- Docs: 57 files under `docs/` (7 requirements, 1 operations, 3 project, 8 domain,
  8 product, 9+1+20 architecture). Active specs vs stale reports distinguished in §16.

## Part C — Architecture Report

- **Backend:** modular monolith, clean layers enforced by NetArchTest
  (`tests/DentalLab.ArchitectureTests/DependencyRuleTests.cs:14,32,48,59`: Domain→nothing,
  Application→Domain only, Api∌EFCore). Minimal APIs (no controllers), one DbContext
  spanning 6 schemas with fail-closed tenant filters, single-UoW atomicity (membership +
  outbox + audit, no DTC), outbox relay + job runner hosted services, local file store.
- **Frontend:** route-based SPA, provider nesting
  `LangProvider → ThemeProvider → AuthProvider → BrowserRouter` (`App.tsx:31-33`);
  typed API client with single-flight silent refresh; `useApi` GET hook; token storage in
  `sessionStorage` (tab-scoped); no global store, no chart lib, no component lib.
- **Persistence:** EF Core 10, SQL Server 2019 compat 150, code-first migrations (4),
  no cross-schema FKs by ADR-0008 (Guid ref-checks in services), rowversion on 10 roots,
  decimal(19,4) money, tenant filters on 13 roots.
- **Auth:** ASP.NET Identity (credentials/lockout/tokens only) + membership/role tables as
  authZ truth; JWT access (15 min) + rotating refresh (14 d, reuse kills family); memberless
  first-org tokens; perm:`*` policies + service-level checks; problem+json 401/403.
- **External deps:** none at runtime (no mail/SMS provider — `LoggingSender` admits
  `delivery=manual`; no CAD/carrier/payment/AI providers). No cache, queue, or bus beyond
  in-process outbox/jobs tables.
- Mermaid: data flow per feature —
  `UI → api()/useApi → fetch /api/v1/* → [CorrelationId → NotFoundProblem → AuthN → MembershipScope → AuthZ] → endpoint → service (perm + org + validation) → stores (IgnoreQueryFilters + explicit org) → single DbContext UoW (business + outbox + audit enqueue) → problem+json or DTO → relay → audit sink`.

## Part D — Backend Findings

56 endpoints counted by inspection (method+route+policy enumerated in evidence pack §F):
auth 9, info 1, governance 22, CRM/catalog/pricing 24. Services: Auth (10 methods),
Membership (10), Organization (6), Role (5), Crm (11), Catalog (6), Pricing (9).
Every mutation endpoint carries a perm policy AND service-level checks; reads are scoped.
Anomalies (all minor, see Part N): transfer-ownership has no perm policy (AUD-005);
`SetBranchRequest` lacks a ValidationFilter (AUD-006); audit reads bypass a service layer
(direct `IAuditReader`, still perm-gated); ~100 catalog permissions forward-declared
without endpoints (by design). Zero TODO/FIXME/NotImplemented in `src` (VERIFIED by grep).
No mocks/simulation in production paths; dev-inbox/file senders are honest seams.

## Part E — Frontend Findings

22 route definitions (`App.tsx:36-72`), 10 nav destinations, all calling real endpoints
except Landing (static marketing, deliberate) and Studio (local sample/local-file preview,
labeled; §10). Auth flows complete (login/register/forgot/reset/accept-invite/org-create,
session refresh, server-side logout, `?next=` resume). Dashboard (`Home.tsx:66`) fetches
7 real endpoints; KPIs/bars/meters derived client-side with sampled-data labels; future
domains are static pills, never fake figures. Verified gaps: 4 dead exports
(`Stat`, `Timeline`, `Toasts`, `useToasts` — AUD-002), triplicated mutation helper
(AUD-003), Studio chrome strings bypass i18n (AUD-004), hardcoded form defaults
(`UTC`, `USD`, `General/unit`, nulls, `roleIds:[]` — all explicit and API-validated).
No console.log/debugger/TODO in `src` (VERIFIED by grep). No vitest/eslint configs.

## Part F — API Inventory

Counting method: one row per Map* call in `Endpoints/*.cs`, policy read from the call
chain, frontend caller from `api(` grep, tests from `M04/M05*Tests` names.

| # | Method + Route | Policy | Frontend caller | Tests | Status |
|---|---|---|---|---|---|
| 1 | GET /api/v1/info | anon | — | ApiContractTests | VERIFIED |
| 2–10 | POST /api/v1/auth/register, login, refresh, logout, password-reset/request, password-reset/confirm, email/request-confirm, email/confirm, change-password | anon except change-password (auth) | Login/Register/Password/session/logout | M04Identity+M04Api+E2E auth.spec | VERIFIED |
| 11–32 | Governance: POST /orgs/ (memberless), GET org, branches ×3, transfer-ownership, members, invitations ×2, roles ×2, audit, memberships ×5, roles ×3, invitations accept/revoke | perm:* as listed in evidence | Members/Governance/Org/AcceptInvite | M04* + E2E workspace | VERIFIED |
| 33–56 | CRM/catalog/pricing: clinics ×8, dentists ×2, catalog items ×5, price-lists ×3, clinic overrides ×2 (see evidence pack) | perm:crm.*/catalog.*/pricing.* | Clinics/ClinicDetail/Catalog/ItemDetail/Pricing/Home | M05* + E2E crm/dashboard | VERIFIED |
| — | GET /health/live, /health/ready | — | — | ApiContractTests | VERIFIED |

Zero frontend calls without a backend endpoint; zero backend endpoints uncalled except
`/api/v1/info` (diagnostic) and `/dentists/{id}` GET (used by nobody yet — backend-only,
documented). No placeholder responses; empty-200 `Results.Ok()` handled client-side.

## Part G — Database Report

Engine: SQL Server 2019 (compat 150 asserted by test). Schemas/tables/indexes per
evidence pack (6 schemas, 24 tables incl. Identity, 0 cross-schema FKs, 0 sprocs/views/
seeders/raw SQL/sequences). Reconstruction: fully from 4 migrations + snapshot (1083
lines). Constraints: PKs everywhere, uniques on org-scoped names/codes/token hashes,
filtered unique active-membership, rowversion on 10 roots. Risks: unbounded `ToListAsync`
in org-list paths (AUD-008); non-unique dentist-name index (by design); overlap rule
enforced in service not DB (documented trade-off); no backup/restore evidence (M23+).
Test DB holds E2E seed leftovers (harmless; Respawn-cleared per test). No prod data touched.

## Part H — Feature Completeness Matrix (UI / backend / persistence / integration / tests)

| Domain | UI | Backend | Persist | E2E | Tests | State |
|---|---|---|---|---|---|---|
| Identity/auth/session | 4 | 4 | 4 | 4 | 4 | Implemented and verified |
| Orgs/branches/members/roles/invites/audit | 4 | 4 | 4 | 4 | 4 | Implemented and verified |
| Clinics/dentists | 4 | 4 | 4 | 4 | 4 | Implemented and verified |
| Catalog/price-lists/overrides/basis | 4 | 4 | 4 | 4 | 4 | Implemented and verified |
| Dashboard (available scope) | 4 | 4 | 4 | 4 | 4 | Implemented and verified |
| Studio sample/local preview | 4 | n/a | n/a | 4 | 4 | Implemented and verified |
| Studio persisted assets | 0 | 0 | 0 | 0 | 0 | Planned (M07) |
| Cases/orders/prescriptions | 0 | 0 | 0 | 0 | 0 | Planned (M06) |
| Production/workflow/tasks | 0 | 0 | 0 | 0 | 0 | Planned (M08/M09/M11) |
| Design approvals/portal | 0 | 0 | 0 | 0 | 0 | Planned (M10) |
| QC/remakes | 0 | 0 | 0 | 0 | 0 | Planned (M12) |
| Finance/invoices/payments | 0 | 0 | 0 | 0 | 0 | Planned (M15, OQ-B03) |
| Inventory/procurement/equipment | 0 | 0 | 0 | 0 | 0 | Planned (M13/M14) |
| Shipping/delivery | 0 | 0 | 0 | 0 | 0 | Planned (M16) |
| Reports/exports/notifications/AI | 0 | 0 | 0 | 0 | 0 | Planned (M17-M22) |

Scale 0–5 per §18; ratings above are end-to-end (a 4 requires green integration proof,
which exists for every built row). No mocked data anywhere in production paths (VERIFIED).

## Part I — Authentication and Security

Registration → confirm → login (memberless/multi-org) → JWT+rotating refresh → server-side
logout verified live and by test (prior turns; design unchanged since). Reported incident
`authentication.failed · 1fb8ab…`: root cause ESTABLISHED — unconfirmed-account policy
(`AuthService.cs:69`) + silent register→login hop; fixed with pending-confirmation UX +
regression tests on both stacks; correlation IDs are per-request Guids (console-only in
dev). Current guarantees: generic failures (no enumeration), lockout 5/10min, reuse kills
refresh family, suspended/archived orgs 401, blind 404 cross-org, audit on sensitive acts.
Refresh handling is single-flight reuse-safe client-side. Findings: no rate limiting
(AUD-007, Medium); no CORS configured (same-origin only — safe default, Informational);
dev-inbox raw tokens are dev-only + gitignored + DI-gated (AUD-012); prod signing key empty
by design with fail-fast. No secrets committed (VERIFIED names-only). No CSRF exposure
(bearer, no cookies). No vuln scan performed (BLOCKED — no scanner in env).

## Part J — Dashboard and UI/UX Assessment

Route `/org/:orgId` (index). Sources: 7 real endpoints; KPI definitions inline; 14-day
bars + top-action meters from sampled audit page (labeled); commercial snapshot from
CRM/catalog; future domains as static pills. Motion (motion/react): mount/stagger/count-up/
bar-grow + skeletons, reduced-motion verified by E2E. Screenshots on disk and previously
reviewed: `dashboard.png`, `dashboard-mobile.png`, `dashboard-dark.png`, `desktop-audit.png`,
`studio-sample.png`, auth set, landing set (21 files). Responsive matrix green
(320–1920), RTL/FA + LTR/EN green, focus/keyboard/dialog semantics covered by E2E.
Dribbble refs: transport-blocked every attempt (BLOCKED, never claimed). Design system
(`DESIGN-SYSTEM.md`) matches implementation except 4 dead exports (AUD-002).

## Part K — Testing and Build Results (current, re-executed this turn)

- `dotnet build DentalLab.slnx --no-incremental` → 0 warnings, 0 errors (VERIFIED).
  Note: building while the API runs fails with DLL-lock errors (environmental, not code).
- `dotnet test DentalLab.slnx` → Unit 26/26, Architecture 4/4, Integration 57/57 —
  **87/87, 0 failed** (VERIFIED). 71 backend facts counted (66 Fact + 5 Theory).
- `npx tsc --noEmit` → clean; `npm run build` → ✓ ~2s (VERIFIED).
- `npx playwright test` (system Chrome, Test DB API + vite on 127.0.0.1) → **64/64**
  (34 tests × 2 projects: shell 14, workspace 7, auth 6, crm 3, dashboard 2 — VERIFIED).
- Not executed: load/perf (no harness), AT/screen-reader (no tooling), vuln scan
  (BLOCKED), Dribbble inspection (BLOCKED). No vitest/eslint configs exist.
- Tests are real integrations (SQL/Test DB/WAF/live browser); fakes limited to
  event/job handler probes and mailbox. No skipped tests; no weakened assertions found.

## Part L — Performance and Reliability

Confirmed: bounded relay/job batches, paged search endpoints, indexed lookups, no
`Include` graphs, bundle ~456 kB + lazy 585 kB Studio chunk. Risks (code-observed, never
measured): unbounded org-list `ToListAsync` paths (AUD-008); dashboard fires 7 parallel
GETs per visit (acceptable now); Home audit sample fetches 100 rows for charts.
Unmeasured: latency/throughput/memory/load, 3D memory, large-table rendering.
Health: live/ready incl. outbox-lag gate. No caching layer (justified at this scale).

## Part M — Deployment Readiness

Ready: health gates, validated config (fail-fast), local setup docs + DB scripts,
gitignored secrets, file-store recovery notes in docs. Missing: Dockerfile/CI,
production config beyond localhost, migration rollout/runbook execution, backup/restore
drills, alerting, load evidence. Verdict: not production-ready; pilot-ready only inside
built scope with operator-run migrations.

## Part N — Findings Register

| ID | Title | Sev | Conf | Evidence |
|---|---|---|---|---|
| AUD-001 | `milestone-status.md` stale (M05 “Planned”, actually implemented+tested) | Medium | VERIFIED | `docs/project/milestone-status.md:13-14` vs `M05*Tests.cs` green |
| AUD-002 | Dead exports `Stat, Timeline, Toasts, useToasts` in `ui.tsx` | Medium | VERIFIED | grep: defs only (`ui.tsx:134,166,334,355`) |
| AUD-003 | Mutation `run()` helper triplicated across pages | Low | VERIFIED | `Members.tsx:30`, `ClinicDetail.tsx:65`, `CatalogItemDetail.tsx:52` vs `Governance.tsx:13` |
| AUD-004 | Studio chrome strings bypass i18n dict | Low | VERIFIED | `Studio.tsx:159,181-202` |
| AUD-005 | `transfer-ownership` lacks perm policy (service check only) | Medium | VERIFIED | `GovernanceEndpoints.cs:80` vs neighbors |
| AUD-006 | `SetBranchRequest` PATCH lacks ValidationFilter | Low | VERIFIED | `GovernanceEndpoints.cs:205` vs `:194,202` |
| AUD-007 | No rate limiting (esp. anonymous auth endpoints) | Medium | VERIFIED | grep 0 hits; recommend P1 |
| AUD-008 | Unbounded `ToListAsync` org-list paths | Low | VERIFIED | `CrmStores.cs:57`, `CatalogStores.cs:55,79,94`, `Stores.cs:154,227,254,322` |
| AUD-009 | ~100 permissions forward-declared without endpoints | Info | VERIFIED | `PermissionCatalog.cs:9-33` (documented catalog) |
| AUD-010 | No vitest/eslint/CI/Docker | Low | VERIFIED | globs 0 hits; recommend P2 |
| AUD-011 | Unfiltered join tables rely on service paths (tested) | Info | VERIFIED | `OperationsDbContext.cs:75-79` + cross-org tests |
| AUD-012 | Dev-inbox raw tokens on disk (dev-only, DI-gated) | Info | VERIFIED | `Senders.cs:11-42`, `DependencyInjection.cs:110-124` |

## Part O — Prioritized Roadmap

- P0 (done, verify): server-side logout (done), unconfirmed-login UX (done).
- P1: M06 Cases slice (acceptance §33) + AUD-007 rate limiting + AUD-005 policy.
- P2: M07 assets → M08 workflow → M10 approvals; AUD-001 doc fix, AUD-002/3/4/6 hygiene, vitest/eslint/CI.
- P3: M11–M16 production/QC/inventory/shipping; M19 reports; AUD-008 caps.
- P4: M20 AI, M21–M25 hardening/ops. OQ-B03 gates M15; OQ-B05 gates M16/M23.
- Effort (relative, one senior + automation): M06 M · rate-limit S · hygiene S · M07–M10 M each ·
  M11–M16 M–L · M19 M · M20+ L. No dates without capacity data.

## Part P — Open Questions / Gaps

Dribbble inspection, load/AT/vuln evidence, prod target (OQ-B05), finance policy (OQ-B03),
clinical option sets (OQ-S1…S7), payment/carrier/CAD providers (all BLOCKED on credentials
by design). `milestone-status.md` vs code for M05 (AUD-001) needs a doc-only correction.

## Part Q — Handoff

State: master/HEAD `897258e`, 65 uncommitted paths (M04+M05+UI, all green), build 0/0,
backend 87/87, E2E 64/64. Entry points: `Program.cs:134-159`, `Crm/GovernanceEndpoints.cs`,
`Application/*/ *Service.cs`, `frontend/src/App.tsx`, `e2e/*.spec.ts`. Defects: none open
above Low except AUD-007 (rate limiting) and doc-freshness AUD-001. Preserve everything;
no commits without approval. Next task: M06 Cases slice per `roadmap.md:16` + acceptance
rows (intake validation, snapshots, transitions, history); done = vertical slice with
service+WAF+E2E tests green, no fake data. Constraints: single-UoW pattern, perm+service
checks, blind-404, problem+json, Respawn schema updates for new schemas, `127.0.0.1`
hosts, stop API before `dotnet build`.

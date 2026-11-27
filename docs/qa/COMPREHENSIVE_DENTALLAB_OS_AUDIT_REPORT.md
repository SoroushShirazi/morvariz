# COMPREHENSIVE Morvariz AUDIT REPORT

**Date:** 2026-10-31 · **HEAD:** `05377fe` · **Branch:** master · **Mode:** report + ordered remediation (owner: "fix all bugs")
**Working tree at audit:** only the 8 pre-existing screenshot-noise PNGs modified (preserved, uncommitted).
**Scope:** full repo — solutions, projects, docs, frontend, backend, DB, auth, permissions, UX, tests, AI, enterprise readiness.
**Method:** 5 parallel read-only codebase audits + first-hand verification + fresh test execution this session.
**Previous related artifact:** `docs/execution/REPOSITORY_AUDIT.md` (Phases 293–294 batch 1, committed `8602d40`).

Confidence labels — **High:** verified in source and/or actual behavior. **Medium:** strong evidence, incomplete runtime verification. **Low:** inferred; explained where used.

---

## 1. Executive Summary

**What Morvariz is:** a real, working, single-tenant dental-laboratory operating system — Modular Monolith (.NET 10 / EF Core / SQL Server) + Vite React SPA — covering org/membership/roles, dentist portal, case lifecycle, production tasks/QC, files/CAD review, inventory, procurement, finance, shipments, support desk, audit, and reporting, in 4 locales (fa/en/ar/de) with per-user preferences.

**Genuinely implemented (High):** identity (PBKDF2, 15-min JWT, rotating refresh with reuse detection, lockout, generic errors, audit); 3-layer authorization with portal ceiling and blind cross-org 404s; case/production/inventory/procurement/finance/shipment workflows end-to-end E2E-pinned; role-permission administration with member counts; file pipeline with sniffing + authz; audit outbox; 417 backend + large E2E suites green.

**Most important strengths:** server-authoritative security architecture; honest-UI discipline (no fake data/buttons — verified by grep + review); real regression coverage incl. pixel-geometry and failure-path tests; per-user device prefs; script-aware typography.

**Most important weaknesses (found in this audit, all fixed except blocked):** a shared frontend mutation helper that closed dialogs/cleared drafts on failed saves (P2, ~30 sites, fixed `05377fe`); end-of-list detection by row count (P3, fixed); unknown-slug breadcrumb labelled Home (P3, fixed); cryptic unit/upload/register details (P3, fixed). Pre-existing from earlier phases: fa/ar mojibake (fixed), nav hover twitch (fixed), drawer focus (fixed).

**Critical blockers (unchanged, need owner/external):** notification inbox (entity + migration + provider); recipes/BOM + costing; automation rule store; integration adapters; AI provider/consent; push delivery; month-grid scheduling semantics; case saved views table; bulk-ops semantics; Google/Apple credentials; SaaS billing; malware scanning.

**Main risks:** (1) three documentation universes with overlapping HEAD claims (see §5); (2) stale README/KNOWN_GAPS contradict the product; (3) no automated visual-regression or accessibility scanners; (4) no tablet-viewport or load/stress evidence; (5) permission descriptions absent (105 raw strings).

---

## 2. Repository Inventory (High)

| Project | Path | Tech | Responsibility |
|---|---|---|---|
| `DentalLab.slnx` | `/` | .NET 10 slnx | 4 src + 3 test projects |
| `DentalLab.Domain` | `src/DentalLab.Domain` | net10, no deps | Entities, enums, `Result/Error`, `IClock` |
| `DentalLab.Application` | `src/DentalLab.Application` | +Options | Services, ports, outbox/job/audit abstractions, `PermissionCatalog`, `MembershipContext` |
| `DentalLab.Infrastructure` | `src/DentalLab.Infrastructure` | EF Core SqlServer 10.0.13, Identity EF, SkiaSharp/HarfBuzz, OTel | Stores, `JwtIssuer`, senders, outbox relay, job runner, PDF |
| `DentalLab.Api` | `src/DentalLab.Api` | Minimal API, JwtBearer, FluentValidation, Serilog, WindowsServices | Endpoints, middleware, validators; ~311 .cs files |
| `DentalLab.UnitTests` | `tests/` | xUnit | 68 tests |
| `DentalLab.ArchitectureTests` | `tests/` | NetArchTest | 8 tests (layer + token-contract gates) |
| `DentalLab.IntegrationTests` | `tests/` | xUnit + EF + WAF | 341 tests, real SQL |
| `frontend` | `frontend/` | Vite React + Playwright | SPA + 62 e2e specs (~230 tests) |

Not in solution: `frontend/` (served optionally via static-files + SPA fallback `Program.cs:320-334`); `deploy/windows/Install.ps1` (writes `Jwt:SigningKey` at install). Zero `TODO/FIXME/HACK` in `src/` (1 descriptive comment only).

---

## 3. Markdown Documentation Inventory (High — 126 files)

Groups: `/` README; `frontend/` README + DESIGN-SYSTEM; `public/` fonts/3D attributions; `docs/execution/` (13: UX/product/ERP roadmaps, PHASE_STATUS 510, TEST_EVIDENCE, REPOSITORY_AUDIT, BLOCKERS, OPERATIONAL_READINESS…); `docs/qa/` (PRODUCT_QA_FINAL_REPORT, PRODUCT_TEST_INVENTORY); `docs/project/` (10); `docs/release/` (3); `docs/roadmap/` (13: generated 5000-rec ledger, E01–E10 epics); `docs/product/` (12); `docs/requirements/` (7); `docs/security/` (2); `docs/operations/` (2); `docs/marketing/` (7); `docs/research/` (2); `docs/architecture/` (12 + 20 ADRs); `docs/domain/` (8); `docs/audit/` (1). No `.mdx`. Excluded: node_modules/bin/obj/dist/coverage/test-results.

---

## 4. Documentation-to-Code Accuracy

| # | Claim | Status | Evidence |
|---|---|---|---|
| 1 | Phases 62–70 VERIFIED | VERIFIED (with fixes noted below) | Commits `e518cbb`…`f628889`; suites green |
| 2 | BUG-001 unknown-org wall | VERIFIED | `layout.tsx:249-267` + `app-shell` wall test (executed: pass) |
| 3 | BUG-002 outbox race → settled assertions | VERIFIED | `dashboard.spec:186-213` poll-then-assert (rationale documented) |
| 4 | Case-flow endpoint | VERIFIED | `CaseService.CaseFlowAsync:723-749` + `CaseFlowTests` (doc 10k-cap falsehood removed in `8602d40`) |
| 5 | Task saved views (M38) | VERIFIED | Endpoints + service + applied migration `M38_TaskSavedViews` + tests |
| 6 | Notification inbox absent | VERIFIED (correctly absent) | No `Notification*` entity; Ph66 BLOCKED holds |
| 7 | Phase 45 portal slice | VERIFIED | Ceiling `{portal.read, portal.orders.create}`, server-derived clinic, idempotent submit |
| 8 | Auth hardening (PBKDF2/rotation/reuse/lockout) | VERIFIED | Code + 68+8+341 backend green this session |
| 9 | Role member counts (Ph295) | VERIFIED | `RoleService` grouped count + `RoleAdminTests` isolation test + governance E2E |
| 10 | Google/Apple SSO | MISSING (honestly unbuilt) | Zero OAuth hits in `src/` (verified firsthand); no fake buttons |
| 11 | AI capabilities | MISSING (honestly unbuilt) | Zero provider/LLM hits in `src/`; ADR-0020 proposal only |
| 12 | Recipes/BOM, automation, integrations | MISSING | Zero `Recipe/Bom` hits; only `ImportService` real; Ph58/59 gaps |

**Conflicts (High):** (a) three ledger universes — `docs/roadmap/PHASE_STATUS.md` (5000 recs) vs `docs/execution/PHASE_STATUS.md` (510 phases) vs `MASTER_EXECUTION_PLAN` (500+10) — cross-walking impossible; (b) `README.md` frozen at M03 (57 tests, zero commits) vs actual 400+ backend tests, ~35 pages; (c) `KNOWN_GAPS_AND_DECISIONS.md` claims portal/finance/inventory primitive — contradicted by P1-2/ERP verifications (marked stale in-repo); (d) QA report vs roadmaps cite different hashes for the same slices (typography `71e712b` vs `462e091`) and overlapping done-ness claims dated 2026-10-31. **Resolution applied:** authoritative tracker is `docs/execution/UX_MATURITY_ROADMAP.md` (title fixed 62–70, duplicate block removed, hashes recorded); stale docs flagged, history preserved.

---

## 5. Product Module Inventory (condensed; High unless noted)

- **Org/enterprise admin:** VERIFIED — orgs, branches, memberships, roles + permission editor + member counts, invites, ownership transfer (blind foreign, SoD), audit + CSV export.
- **Dentist/clinic mgmt:** VERIFIED — clinics, dentists, onboarding progress, portal ceiling enforced at invite/role/endpoint.
- **Portal:** VERIFIED (ceiling) — scoped list/detail/files/notes, 4-step order wizard with autosave + duplicate warnings. No portal *ordering* beyond scoped update/submit (by design).
- **Prescription/FDI:** VERIFIED (format-only) — 52-tooth catalog, shade/material validation; no clinical interpretation (by design).
- **Cases:** VERIFIED — intake wizard, submit→accept→revise→complete, versions, preflight, notes/attachments/tasks, history.
- **Production:** VERIFIED (flat) — board/queue/my-work/deadlines/workload, skill gates, dependencies, checklist-gated completion, rework. No stages/capacity/scheduler (G11 BLOCKED).
- **Technicians/skills:** PARTIAL — skills + required-skill guards + credentials; no equipment↔task authz link (no approved interpretation).
- **Quality/CAPA:** PARTIAL — inspections, verdicts, pending queue. CAPA/non-conformance entities: MISSING.
- **CAD/CAM:** PARTIAL — upload/sniff/version/pins/3D measure/persist; no CAD engine, no scanner/mill integrations (explicitly disclaimed).
- **Inventory:** VERIFIED — ledger, reservations, lots, consume/waste/release/transfer/adjust, idempotency keys. No valuation/reorder automation.
- **Recipes/BOM:** MISSING (blocked).
- **Procurement:** VERIFIED — supplier→PR→approve→PO→send→receipt→match→close.
- **Finance:** VERIFIED (ops billing) — invoice snapshot/issue/payments/idempotency/credit/refund, PDF over HTTP. No tax engine, no SaaS billing.
- **Remake/warranty:** PARTIAL — rework-from-failed-inspection only; no standalone remake/warranty flow.
- **Equipment:** VERIFIED (registry + maintenance) — serials, transitions, maintenance close, overdue by server date.
- **Outsourcing:** MISSING. **Logistics:** VERIFIED (manual tracking + POD/fail/return). **Messaging/support:** PARTIAL — tickets, notes threading, comments; no realtime, no provider email/SMS.
- **Notifications:** BLOCKED/MISSING (attention worklists + audit/outbox exist instead; no fake badge).
- **Reporting/BI:** VERIFIED (server-computed + drills + CSV) — no warehouse. **AI:** BLOCKED/MISSING. **Multi-branch:** VERIFIED (basic). **SaaS governance:** PARTIAL (tenancy + isolation verified; metering/billing absent).

---

## 6. Frontend Report (High)

30+ routes (`App.tsx:54-119`), all real; `*` funnels to `/gate`. Gating = `RequireSession` + server authZ per query + nav hiding (never sole enforcement). Every major page: Skeleton/ErrorBox(retry)/Empty states; forms labelled with inline + server errors; duplicate-submit guards; URL-persisted filters/paging; drill-down links. Zero mock/placeholder data (grep-verified; only legitimate input `placeholder=` attrs). 62 e2e specs (~230 tests); no snapshot assertions (human-review screenshots only).

**Defects found this audit — all fixed in `05377fe`:**
- P2 BUG-101: `useMutation.run` swallowed outcomes; ~30 `.then(close/clear)` chains discarded dialogs/drafts on failed saves (Home shortcuts, Governance rename/delete/perms/transfer/branch/revoke, Members roles/branch/invite/suspend/reactivate/leave/skill/credential/approve/reject, CaseDetail cancel/feedback/invoice/pay/checklist/comment/dep/shipments/tickets, ClinicDetail dentist/override/deactivate/reactivate/edit, CatalogItemDetail retire/reactivate/rename, Inventory ×9, Procurement ×10, Pricing, Shipments). Root fix: `run` returns `Promise<boolean>`; all UI-destroying chains gated. Inner `api().then()` chains (already success-only) identified and left intact after one over-application caused a crm failure (see §12).
- P3 BUG-102: end-of-list by `items.length < 25` hid Next on full final pages — Cases/Queue×2/Clinics/Desk now use `page*25 >= total` (totals already in responses).
- P3 BUG-103: unknown-slug breadcrumb labelled Home — now em-dash (`layout.tsx`).
- P3 BUG-104: Studio non-mm unit rendered bare `u` — now localized `modelUnits` ×4.
- P3 BUG-105: portal uploading status was bare `…` — now names pending files.
- P3 BUG-106: Register pending screen had a misleading duplicate “resend” link — removed (button to login, where the E2E-covered resend form lives).
- Accepted (not defects): universal technical placeholders (`0.00`, `11`/`A2`, Iranian `0912` mobile hint on a fa-first product).

---

## 7. UI/UX Report (High)

Shell: navy sidebar + white topbar, grouped nav (24 destinations), permission-aware hiding, active rail (pseudo-element, layout-neutral), motion only on page surface. P0 fixed earlier (`f628889`): hover `translateX` twitch removed (painted-box regression test), drawer focus return to More trigger. Verified this session: 24 destinations navigate (en+fa), back/forward/refresh, RTL mirror, German labels fit, drawer/keyboard/bottom-nav pass. Themes (light/dark/system × blue/teal/violet × 3 densities × 3 font scales, per-user JWT-sub scoping) intact; typography central tokens + script-aware leading; fa/ar RTL + de compounds verified in screenshots. No dead buttons (every control wires api/navigate/state/dialog). Touch targets 44px. Residual polish: none blocking.

---

## 8. Authentication Report (High)

Email+password (PBKDF2/Identity, 10+complexity, show/hide, autofill, resend-confirm, reset/recovery, lockout 5/10m, 120/min throttle, generic errors); Iranian mobile+OTP (salted-SHA256, 5-min TTL, cooldown, fail-closed 503); sessions (memory access token + HttpOnly Strict refresh, rotation, reuse-detection revokes family, TokenVersion kill-switch); memberless first-org flow; portal principals diverted from lab workspace. **Google/Apple/MFA/SSO/passkeys: absent** — zero hits, no buttons, no config; provider work correctly remains architecture-only until credentials + review. Invite/confirm/reset tokens: opaque, hashed, single-use, purpose-bound.

---

## 9. Backend Report (High)

Modular monolith, clean layering (arch tests green). ~95 validators, explicit DTOs, no entity binding, no raw SQL/Dapper. Services own transitions + validation + audit; org-match + blind-404 defense in depth. Outbox (batch 50/5s, 10 tries, poison DLQ) + job queue (idempotent per tenant+key, exp backoff, tenant passed to handlers). Finance balances derived (no stored balance), payment idempotency + race re-check. Shipment one-live-per-case filtered unique. No N+1 introduced by this audit's change (single grouped count query). Anemic-domain-by-design (ADR-0008, no cross-schema FKs — orphan-Guid risk carried by service checks). `BulkTransition` duplicates single-transition checks (smell, not defect). Unthrottled business endpoints by design (only auth throttled).

---

## 10. Database Report (High)

SQL Server compat 150, EF Core, 43 migrations (latest `M43_TaskCommentAttachment` 2026-10-29). Schemas: identity/org/audit/platform/crm/catalog/cases/studio/files/billing/inventory/procurement/dispatch/equipment/import. `decimal(19,4)` money/qty; `RowVersion` on contention entities (append-only tables excluded by design); UX uniques (suppliers/POs/equipment/shipments/SKUs/outbox EventId/jobs tenant+key); filtered unique for live shipment; per-aggregate `IsActive` flags (no global soft-delete except DigitalAssets). Tenant isolation via global query filters + per-request scope + service re-checks (verified by isolation suites). No migration needed or applied in this audit.

---

## 11. Permission and Security Report (High)

~117-permission catalog, org-scoped roles (Administrator/Member/Dentist-ceiling), owner bypass explicit + audited, non-owner grant limits, ceiling enforced at invite/assign/role-edit, portal clinic-scope re-checked per request, unknown-org → 403/wall, cross-org → blind 404. Three enforcement layers (policies → middleware → service). Files: tenant-prefixed keys, traversal-proof, authz-gated downloads, formula-guarded CSV export. Uploads: 200MB cap, 8-type allowlist + magic-byte sniffing. Headers: nosniff/SAMEORIGIN/referrer/permissions-policy; **no CSP** (Vite HMR, documented), **no HSTS on Kestrel** (reverse-proxy concern, documented); **no CORS** (fail-closed). No XSS sinks, no SSRF surface, no open redirect, safeNext-style guards. Secrets: empty defaults + `ValidateOnStart`, installer-generated key, gitignored dev inbox, never logged. Gaps: MFA/SSO/OAuth absent; push absent; malware scanning absent (allowlist+sniff only); rate limits generous (120/min); confirm-token in URL (accepted); no destructive-load/fuzz evidence.

---

## 12. Testing Report (this session only)

| Suite | Result |
|---|---|
| Unit (68) | 68 pass |
| Architecture (8) | 8 pass |
| Integration (341, incl. Ph295 isolation test) | 341 pass |
| E2E desktop post-fix: cases21+desk2+crm3+delivery3+governance4+queue5 (38) + procurement3+inventory5+studio9+portal3+auth7+workspace12+production6+board3 (48) + pre-fix baseline governance4+app-shell4+auth7 (15) | 101 pass |
| E2E mobile post-fix: cases21+governance4+portal3+queue5+workspace12 | 45 pass |
| tsc | clean |
| **First-run failure (honest)** | crm override test failed once: my P2 fix over-applied boolean gating to an inner `api().then()` chain where the 204-empty response is falsy. Root-caused, reverted all 20 inner-pattern edits (they were already success-only), re-green 38/38. Plus 1 spec syntax error (duplicate const, my probe edit) fixed before execution. No retries hiding results; no skips; no weakened assertions. |

**Not executed this session (marked NOT TESTED):** full 230-E2E sweep, tablet widths (768/1024), axe/pa11y scans, visual snapshots (none exist by design), load/stress/fault injection, backup-restore drill, dependency audit.

---

## 13. Bug Register

| ID | Sev | Title | Status |
|---|---|---|---|
| BUG-001 | P1 | Unknown-org rendered workspace | FIXED (earlier, re-verified) |
| BUG-002 | P3 | Outbox relay test race | FIXED test-only (earlier, settled assertions green) |
| BUG-101 | P2 | Mutation chains discard UI on failed save (~30 sites) | FIXED `05377fe` + failure-path regression test |
| BUG-102..106 | P3 | Paging/ellipsis breadcrumb/`u` unit/bare uploading/misleading resend | FIXED `05377fe` |
| BUG-107 | P0 | Sidebar hover twitch | FIXED `f628889` |
| BUG-108 | P1 | Drawer focus loss | FIXED `f628889` |
| BUG-109/110 | P2/P3 | fa/ar mojibake; accept-invite chrome/guards | FIXED `8602d40` |
| OPEN-1.. | — | Blocked: notifications, recipes/BOM, automation, adapters, AI, push, scheduling, case views, bulk semantics, Google/Apple, SaaS billing, malware scan | BLOCKED (owner/external) |

---

## 14. Performance and Reliability (Medium)

No profiling executed this session (no invented benchmarks). Design facts: paged lists (25/50/100/200) with server totals; bounded 90-day aggregation; outbox/job retry with DLQ; idempotent payments/jobs; single grouped count query; 44px targets; lazy Studio/three.js. Observed: full suites run in minutes; no timeout/flake pattern in executed legs. Risks: unbounded `includeClosed` exports rely on 2000-row cap; business APIs unthrottled; backup validity never drill-verified (`OpsTests` marks backup NOT_STARTED).

---

## 15. AI Readiness (High)

No provider abstraction, no credentials, no prompts, no execution, no evaluation, no UI, no cost tracking. ADR-0020 proposal-only. Frontend “AI” hits are prose disclaimers. Opportunity map exists in directives (§12) but nothing implemented. Verdict: **AI readiness = zero; correctly so** (no fake AI). Blocked on provider selection + credentials + privacy review + consent.

---

## 16. Dental Laboratory Feature Coverage

Implemented: org/branch/membership/roles, clinics/dentists, portal (ceiling), FDI/format prescription, full case lifecycle, flat production + QC inspections, skills, files + 3D review, inventory ledger, procurement, ops finance + PDF, manual dispatch, tickets/notes, audit/export, server-computed reports. Partial: technicians-equipment link, CAD (review only), remake (rework only), messaging (no provider), SaaS (no billing). Missing: CAPA entities, recipes/BOM, outsourcing, notifications, AI, SaaS billing, malware scanning, month-grid scheduling, case saved views, bulk ops.

---

## 17. Integration Report (High)

Real: local file store, dev/file SMS + logging senders, CSV import. Adapter/test-double only: integration-event handlers (`Ping/Boom/Flaky`), `TestMailBox`. No live external connectors (no Google/Apple/SMTP/production SMS/carrier/CAD/SaaS). Rule: nothing claims to be live that is not.

---

## 18. Roadmap and Phase Status (High)

Authoritative: `docs/execution/UX_MATURITY_ROADMAP.md` (Ph62–70 VERIFIED, Ph295 VERIFIED). Prior audit: `REPOSITORY_AUDIT.md`. Legacy universes retained but contradictory (see §4). This report obsoletes no history.

---

## 19. Blockers and Decisions

External/owner-gated: notification entity+migration+provider; case-saved-views migration; recipes/BOM; rule store; integration contracts; AI provider/consent/budget; push provider; scheduling semantics; bulk-ops semantics; Google/Apple credentials + domain verification; SaaS billing model; malware-scanning service; permission-description terminology review; backup-restore drill sign-off.

---

## 20. Priority Remediation Plan

- P0: none open.
- P1: none open (drawer focus fixed; BUG-001 fixed).
- P2: permission descriptions (105×4, needs terminology review — owner decision on wording authority); realtime provider for messaging (needs X-MSG); expired-token refresh E2E (test gap, no app defect).
- P3: 390px-only commercial fit assertion exists; German/Arabic flow coverage thinner; `formatKB` no MB tier (Portal); table `pageSize` hardcoded 25 (no user control); backup drill; dependency audit; CSP/HSTS per-env policies; tablet viewports; axe/pa11y adoption; snapshot visual regression adoption.
- Blocked: §19 list (no code until approvals).

---

## 21. Enterprise Readiness Assessment

Product B+ (broad real workflows; gaps honestly blocked, not faked). UI/UX A- (premium shell, fixed nav defects; no snapshot rig). Frontend A- (states/errors/i18n/RTL solid; descriptions missing). Backend A (layering, validation, idempotency, audit). Database A- (constraints/indexes/isolation; no check-constraints, backup undrilled). Security A- (strong identity/authZ/isolation; MFA/SSO/CSP/push absent by decision). Authentication A- (email+OTP hardened; providers absent). Permissions A (catalog + enforcement + preview + counts). Integrations C (only local/test doubles). AI F (absent — correctly). Performance B (designed, unprofiled). Reliability B+ (outbox/jobs/DLQ; no chaos evidence). Testing A- (417 + broad E2E; gaps in §12 NOT TESTED). Documentation B (accurate tracker + audit trail; stale README/KNOWN_GAPS; ledger scale confusion). Operations B (runbooks + health; backup undrilled).

---

## 22. Final Honest Assessment

**Genuinely complete:** identity/session/authZ, org/role administration, portal (ceiling), cases, flat production + QC, files with authZ, inventory, procurement, ops finance, dispatch tracking, tickets/notes, audit/export, 4-locale shell with prefs, regression suites.
**Partially complete:** technicians-equipment link, CAD (review), remake, messaging, SaaS (no billing), reports (no warehouse).
**Does not work:** nothing claimed that is broken — every audited claim either verified or classified Missing/Blocked.
**Unverified this session:** full 230-E2E sweep, tablets, scanners, perf/fault/dependency/backup evidence.
**Blocked:** §19. **Serious risks:** doc-universe confusion; stale top-level docs; no visual/a11y automation; untested backup.
**Must fix first:** descriptions terminology authority; backup drill; CSP/HSTS per-env; tablet + axe coverage (all P2/P3 — no P0/P1 open).
**Distance to enterprise-grade:** the core laboratory OS is production-shaped and honestly tested; remaining distance is blocked integrations/AI + operational hardening (backup, CSP, scans, tablet matrix), not hidden dysfunction. No zero-bug guarantee is made; evidence above is the basis.

---

*Evidence standard: every material claim cites file:line, test name + count, or commit. Inference is labelled. No invented screenshots, counts, or references.*

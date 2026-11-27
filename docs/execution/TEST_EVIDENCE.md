# Morvariz — Test Evidence (510-phase mission)

## Task-comment attachments 2026-10-30 — case-linked file references on comments (M43, additive)

Comments may reference one file already linked to the task's case (display reference, never a copy; same convention as case notes). Server rules: unknown/foreign asset → blind 404, unlinked same-org asset → 422; link re-checked at post time against `caseAssets`. UI: `TaskComments` gains an attachment picker (populated from the case file list, `attachFile`/`noAttachment` keys reused — no new i18n keys) plus a download button per attached file. M43 adds nullable `TaskComments.AttachmentAssetId`; Dev migrated with approval, Test via suite runs.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx` (repo root) | **68 + 8 + 336 passed** (3 new attachment tests: linked round-trip, unlinked 422, foreign 404) | Console only. |
| Typecheck/i18n/build | `npx tsc --noEmit`, `node ../scripts/check-i18n.mjs`, `npm run build` (`frontend/`) | clean / PASS (0 new keys) / built | Console only. |
| Focused E2E | `npx playwright test --project=desktop-1280 --project=mobile-390 e2e/task-comments.spec.ts` | **2 passed** (attach → filename shown → download works → reload persists; junk GUID → 404, thread untouched), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test` chunks (`frontend/`; desktop-1280 + mobile-390) | **desktop 200 passed / mobile 197 passed**, pre-existing skips only, zero flakes | Same artifact location. |

## Task comments 2026-10-29 — append-only discussion per task (M42, no migration risk)

Flat chronological thread per task with author attribution. Server rules: reads need `tasks.read`, posts need `tasks.update` on a non-terminal task (finished tasks 409, history stays readable); 1–2000 chars; tenant-blind 404s; no edits/deletes. UI: shared `TaskComments` thread on top-level and subtask rows (lazy load, author via roster). Dev at M42 with approval.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx` (repo root) | **68 + 8 + 333 passed** (2 new `TaskCommentTests`: post/list/validate/finish-guard + auth/tenant blindness) | Console only. |
| Typecheck/i18n/build | `npx tsc --noEmit`, `node ../scripts/check-i18n.mjs`, `npm run build` (`frontend/`) | clean / PASS (3 keys ×4) / built | Console only. |
| Focused E2E | `npx playwright test --project=desktop-1280 --project=mobile-390 e2e/task-comments.spec.ts` | **2 passed** (post → author shown → count badge → reload persists; empty draft disabled), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test` chunks (`frontend/`; desktop-1280 + mobile-390) | **desktop 199 passed / mobile 196 passed**, pre-existing skips only, zero flakes | Same artifact location. |

## G06-S4 portal file exchange 2026-10-29 — clinic uploads through the hardened pipeline (HEAD `1c51435`, tree dirty, no commit)

Threat review first (this entry): reuse don't reinvent — same allowlist/size-cap/signature-sniffing/tenant-keyed storage, new `UploadPortalAsync`/`ListPortalAsync`/`DownloadPortalAsync` sharing one store→row→link→event→audit tail with the lab path; portal-only deltas: scope-forced clinic, mandatory case link, working-status gate (completed/cancelled/rejected → 409), no supersede chain, brand-new `portal.asset-uploaded` audit action. Approvals deliberately deferred (no defined dentist-decision semantics — genuine open product question, not an implementation gap).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx` (repo root) | **68 + 8 + 331 passed** (S4 file test: upload/list/download + blind/staff/sniffing/completed-case guards) | Console only. |
| Typecheck/i18n/build | `npx tsc --noEmit`, `node ../scripts/check-i18n.mjs`, `npm run build` (`frontend/`) | clean / PASS (6 keys ×4) / built | Console only. |
| Focused E2E | `npx playwright test --project=desktop-1280 --project=mobile-390 e2e/portal.spec.ts e2e/portal-scope.spec.ts` | **4 passed** (scan upload → lab sees link → download works; junk rejected; completed-case conflict), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test` chunks (`frontend/`; desktop-1280 + mobile-390) | **desktop 198 passed / mobile 195 passed**, pre-existing skips only, zero flakes this round | Same artifact location. |

## G06-S3 portal tracking + follow-ups 2026-10-29 — shipments display + Message-only thread (HEAD `d7974d5`, tree dirty, no commit)

Portal detail gains shipment tracking (`GET /portal/cases/{id}/shipments`, full delivery facts of the clinic's own cases) and a Message-only conversation thread (`GET` notes filtered server-side, `POST` replies forced to `Message`, no attachments, replies only to Message notes, staff identities reduced to mine/Laboratory). New `portal.note-added` audit. Same scope/ceiling/blind-404 rules as S1/S2.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx` (repo root) | **68 + 8 + 330 passed** (2 new portal shipment/note tests: tracking display + blindness, Message-only thread + redaction + reply validation) | Console only. |
| Typecheck/i18n/build | `npx tsc --noEmit`, `node ../scripts/check-i18n.mjs`, `npm run build` (`frontend/`) | clean / PASS (3 keys ×4) / built | Console only. |
| Focused E2E | `npx playwright test --project=desktop-1280 --project=mobile-390 e2e/portal.spec.ts e2e/portal-scope.spec.ts` | **4 passed** (ship → tracking visible, reply via UI, lab message labeled Laboratory; empty shipments honest), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test` chunks (`frontend/`; desktop-1280 + mobile-390) | **desktop 198 passed / mobile 195 passed**, pre-existing skips only | Same artifact location. |

## G06-S2 dentist portal shell 2026-10-29 — read-only my-clinic cases + limited detail (HEAD `06bdaac`, tree dirty, no commit)

Portal API (`GET /api/v1/portal/cases`, `GET /api/v1/portal/cases/{id}`, `perm:portal.read`, scope required, clinic forced from server claims, other-clinic/unknown ids blind 404) returns only clinic-safe fields (no price snapshots, assignees, workflow internals, staff identities, notes). MembershipSummary carries `portalClinicId`; Gate routes scoped logins to `/portal` (own minimal shell, no lab nav); portal list + detail pages with translated statuses; dentist roster form gains the email needed for binding. Pre-existing flakes observed and proven unrelated: dashboard activity empty-state (outbox-relay race — fails identically on clean HEAD) and command-palette debounce (passes in isolation).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx` (repo root) | **68 + 8 + 328 passed** (4 new `DentistPortalTests`: scoped list/detail, field redaction, blindness ×2, staff/anon rejection, status filter) | Console only. |
| Typecheck/i18n/build | `npx tsc --noEmit`, `node ../scripts/check-i18n.mjs`, `npm run build` (`frontend/`) | clean / PASS (3 keys ×4) / built | Console only. |
| Focused E2E | `npx playwright test --project=desktop-1280 --project=mobile-390 e2e/portal.spec.ts` | **2 passed** (dentist login → /portal, only own clinic listed, limited detail without prices, other-clinic URL → blind error), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test` chunks (`frontend/`; desktop-1280 + mobile-390) | **desktop 198 passed / mobile 195 passed**, pre-existing skips; two pre-existing flakes (dashboard activity, palette debounce) green on rerun | Same artifact location. |

## G06-S1 dentist-portal scope 2026-10-29 — scope record + claim + role + invitation binding (HEAD `7bd9b35`, tree dirty, no commit)

Invitation-with-clinic-binding creates a `DentistPortalScope` row at accept time; scoped logins carry the `portal_clinic` JWT claim and `MembershipContext.PortalClinicId` (re-checked per request in middleware); Dentist role seeded per org (exactly `portal.read`, backfilled lazily); roster-email match required; non-ceiling roles rejected at invite/accept; `SetRoles`/`SetPermissions` ceiling guards against privilege creep; dentist email added to the clinic roster form; Members invite gains a portal-clinic picker; invitations list shows a Portal badge. M41 additive (nullable column + new table; Dev migrated with approval, Test via suite).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx` (repo root) | **68 + 8 + 324 passed** (5 new `DentistPortalScopeTests`: scope+claim+confinement, roster/ceiling/foreign-clinic rejects, escalation + permission-widening blocks, suspend kill-switch) | Console only. |
| Typecheck/i18n/build | `npx tsc --noEmit`, `node ../scripts/check-i18n.mjs`, `npm run build` (`frontend/`) | clean / PASS (4 keys ×4) / built | Console only. |
| Focused E2E | `npx playwright test --project=desktop-1280 --project=mobile-390 e2e/portal-scope.spec.ts` | **2 passed** (clinic → roster dentist with email → bound invite → Portal badge; non-roster invite → alert), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Regression E2E | desktop + mobile `workspace, governance, crm` | **17 + 17 passed** | Same artifact location. |

## Landing 3D Studio showcase 2026-10-24 — dead `#studio` anchors → live viewer (HEAD `3854028`, tree dirty, no commit)

Tour tabs + showcase cards linked `#studio`, but no such element existed (an invisible-anchor hack on an article carried the id). New `id="studio"` section embeds the real `ModelViewport` on the bundled `/sample-crown.stl` (same STLLoader path as Studio): orbit presets, wireframe toggle, triangle/vertex stats, loading/error/no-WebGL fallbacks, lazy chunk, sample-only disclaimer. Removed the duplicate-id hack. 2 keys ×4. No new dependency (three.js already in the landing chunk), no backend change.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=1006`, `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/landing.spec.ts` (both viewports) | **36 passed** (34 + 2 new showcase incl. fa re-render), zero pageerrors. Journey: `#studio` lands on the real section; presets/wireframe/stats act on the viewer; disclaimer always present. Three spec defects fixed en route (ancestor-matching text locators, hyphen/em-dash, retargeted anchor heading). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **288 passed, 0 failed, 8 skipped (pre-existing), ~10 min**, EXIT 0 — final gate over the showcase slice. | Same artifact location. |

## Dashboard: blocked-work section replaces false "Future domains" 2026-10-24 (HEAD `3854028`, tree dirty, no commit)

Dashboard claimed Quality/Finance/Inventory/Delivery had "no backend yet" while all four are live (G15 summary renders on the same page) — actively misleading. Removed the strip; replaced with a live Blocked-work section answering what/who/why/next: rows from the existing `GET /orgs/{id}/tasks?status=Blocked` (tasks.read, pageSize 10) showing title + block reason + owner (roster lookup) + due date, each linking to its case; header action deep-links the queue (`view=tasks&taskStatus=Blocked`); truthful empty/error/loading states via established patterns (UX-05 ops-independence: fetch joins the non-blocking ops set). No new endpoint, no new rule, no migration. Removed 7 dead keys ×4 (1009→1004... recount at gate). No phase flip (G05 aspects already VERIFIED).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=1004`, `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/dashboard.spec.ts e2e/dashboard-blocked.spec.ts` (both viewports) | dashboard.spec **10/10** (updated: empty-blocked assertion replaces planned-domains), blocked journey **2/2** (seed → block with reason → row + reason + case-link drill-down), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Visual | Blocked-work section screenshot (en, mobile) | Row with reason, owner, Blocked pill, View-all link; reviewed inline, probe PNG removed. | Described (artifact removed). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **286 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 — final gate over the dashboard slice. | Same artifact location. |

## Case-list overdue pills 2026-10-24 — detector-fed attention on rows (HEAD `3854028`, tree dirty, no commit)

Case rows showed status + due date but nothing flagged overdue work in the list itself (§6 gap). Fix reuses the G05 `overdue-cases` detector feed (E-510-17): `Cases.tsx` builds the flagged id set from `/orgs/{id}/exceptions` and renders an err-tone `t.overdue` pill. No client date math, no second rule, no new endpoint/keys; users without detector visibility see no pills (never an error). No phase flip (list aspects already VERIFIED).
Evidence: E2E negative journey (fresh cases never flagged) + manual positive proof (backdated Test-DB seed row → pill renders beside status, screenshot reviewed then removed). Debugging note: intermediate failures were a stale Vite transform + a killed dev server during diagnosis, not product defects — fresh-serve re-verification passed; API forbids past dues at creation so overdue fixtures cannot be seeded via API (backdate pattern from ExceptionTests used manually).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/cases.spec.ts` (both viewports) | **20 passed** (18 + 2 new), zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **284 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 — final gate over all slices (deps + anchors + header + overdue). | Same artifact location. |

## Landing header recomposition + hero overflow fix 2026-10-24 (HEAD `2df6edf`, tree dirty, no commit)

Owner-dissatisfaction drivers, verified in the running app: (1) 8 equal-weight nav links wrapping to two lines at 1440px (generic template look); (2) white-box language select clashing with the midnight header; (3) mobile H1/body CLIPPED — three.js canvas froze at a 600px inline style, stretching the grid track (measured: h1 600px in a 390px viewport).
Changes (frontend-only, all destinations real, no backend/contract changes): header shows 4 primary anchors + accessible More menu (Escape/outside-close, aria-haspopup/expanded, menuitem roles, `end-0` RTL-safe; breakpoint 1400→lg); `LanguageSelect` gains a `dark` variant (shared default untouched); canvas display size CSS-driven (`setSize(w,h,false)`, same hardening in Studio `ModelViewport`); `min-w-0` on the hero stage; `Section` gains optional `anchor` (unused by header work — supports preflight deep-links). No new i18n keys. No phase flip (presentation-only).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=1009`, `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/landing.spec.ts e2e/shell.spec.ts` (both viewports) | **62 passed**, zero pageerrors — incl. 2 new: mobile no-clip regression (h1/canvas ≤ viewport) + header More menu (open/Escape/navigate/CTA hrefs). 2 existing tests updated to the new IA (structure test opens More; anchor test breakpoint 1400→1024). | `frontend/test-results/` (git-ignored). |
| Visual | Screenshots en/fa × desktop/mobile + open-menu states | Single-line nav, dark language pill, positioned menu; RTL mirrored correctly (brand right, menu end-aligned). | Reviewed inline (probe PNGs removed). |

## REQ-TSK-01 task dependencies 2026-10-24 — user-declared sequencing, no phase flip (HEAD `2df6edf`, tree dirty, no commit)

`TaskDependency` link rows (`cases.TaskDependencies`, composite PK = duplicate backstop, M34 additive; Test DB applied, Dev untouched); `ProductionService` add (same org+case, non-terminal, no self-link, no duplicate, DFS cycle rejection) + remove + list (titles/statuses resolved) + start/complete guards naming the blocking task; 3 endpoints (`GET/POST /tasks/{id}/dependencies`, `DELETE .../{dependsOn}`; read tasks.read, writes tasks.update); CaseDetail expandable deps panel mirroring the checklist (lazy load, local mutator, sibling picker, status pills); 2 keys ×4. No capacity/scheduling/stage-model semantics (E-510-16); comments/attachments-by-ref stay out. No 510 phase covers deps — recorded under REQ-TSK-01, no status flipped.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend full | `dotnet test DentalLab.slnx` (repo root; API stopped for build — Windows DLL lock, own task process) | **30+4+223=257/257, 0 failed**, exit 0. NOTE: one full run mid-slice reported 221 (stale incremental — new tests silently absent); re-ran to 223 and verified the increment from now on. | Console only. |
| Focused backend | `dotnet test tests/DentalLab.IntegrationTests --filter FullyQualifiedName~TaskDependencyTests` | **2/2**, exit 0 (link/guard/remove/escape; self/duplicate/cycle/cross-case/terminal/cross-org/permissions) | Console only. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=1009` (1007 + 2 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/production.spec.ts --reporter=line` (both viewports) | **10 passed** (8 + 2 new deps journey), zero pageerrors. Journey: API link + 409 cycle → UI panel renders edge → gated start alerts → complete prerequisite in UI → gated task runs. One locator fixed en route (dep title collides with task title — semibold-scoped rows). | `frontend/test-results/` (git-ignored). |
| Focused E2E | `npx playwright test e2e/cases.spec.ts -g "preflight findings"` (both viewports) | **2 passed**, zero pageerrors. Draft without due date → readiness finding renders as link → click lands on `#case-details` with the section in viewport. (First version used a lineless draft — API requires ≥1 line; reworked to the no-due-date finding.) | Same artifact location. |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **276 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 — final gate over the complete slice (deps + anchors). The mid-slice gate2 run (270+4) is superseded: it overlapped the API stop/rebuild/restart for the backend gate, which accounts for its failures. | Same artifact location. |
| Defects found + fixed | Tracked-entity conflict on remove-after-add (same class as G12-S1 key-based-delete defect) → `RemoveByKeyAsync` (Local-first, else stub attach). Trace-proven, green after fix. | Backend tests. |

## P2 correctness/UX batch 2026-10-24 — audit-driven fixes, no phase flips (HEAD `2df6edf`, tree dirty, no commit)

Dual-agent audit (API auth × frontend controls) + triage. Real fixes, all additive/backward-compatible:
API: `GetOrganization`/`ListBranches` now reject foreign path orgIds at the route (services already did — consistency hardening, zero behavior change; verified `OrganizationService` enforces `ctx.OrgId != orgId`). No other auth gaps: all mutations carry group auth + perm + service actor checks; errors via ProblemFactory (no leaks).
UI: 5× U+FFFD mojibake in CaseDetail rendered as U+FFFD (→ —/·/t.unassigned); `total:` prefix → `tx(t.totalCount)` on Clinics/Catalog/Cases/Equipment; Queue status options + Desk priority + case header pill + priority dd now localized (StatusText/t.rush/t.normal); `General` category fallback display-mapped (persisted value untouched); inflow-capped suffix, receiver hint, site nav labels, import-mapping error, demand summary line (full-sentence `demandMeta` interpolation — no Latin-only day fragments), empty-select hints (clinics/catalog/pricing/procurement/skills); locale-neutral password eye icon (localized aria-label kept); forgot-password shows ErrorBox on transport failure instead of false "sent" (endpoint stays always-200 — no enumeration change); import column-mapping failure throws localized error instead of silent return. 10 new keys ×4 (997→1007).
Triaged NOT changed (with reason): price `basis` Pill (dynamic provenance incl. real names — must stay verbatim), `SKU` (universal abbreviation), leave/support perm policies (role-matrix behavior change — out of scope).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend full | `dotnet test DentalLab.slnx` (repo root; API stopped for build — Windows DLL lock, own task process) | **30+4+221=255/255, 0 failed**, exit 0 (fresh build incl. guard change) | Console only. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 (after fixing de `noAvailableSkills` miss + `StatusText` undefined-status type) | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=1006`, `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `cases` (16) + 8 specs: production/inventory/queue/desk/procurement/import/landing/shell (88) + errors-i18n/locale/studio/ux-hardening/auth/delivery/dashboard (72) | **176 passed**, zero pageerrors. (Shipments/Members/Pricing UI areas covered via delivery/workspace/crm specs in the final gate.) | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **272 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 — final gate OVER this batch's fixes (incl. demandMeta hot-reload-safe: en text preserved; inventory.spec green). Baseline pre-fix run was 271+1 (cases journey, hot-reload + the two regressed assertions above, both fixed and re-proven focused before the final gate). | Same artifact location. |
| Regressions caught by specs en route | (1) Localized status pill vs journey test asserting raw `Submitted`: test ran in default fa locale with en-exact assertions (no init script — latent fragility). Kept the correct localized rendering; pinned test to en. (2) New `noFiles` hints tripled the canonical empty-state text (strict-mode): reverted — submit buttons already disable without a file, so no dead-end existed. cases.spec back to 16/16. | Focused re-runs. |

## G12-S2 skill-gated assignment 2026-10-22 — REQ-ORG-05/REQ-WKF-04 (HEAD `2df6edf`, tree dirty, no commit)

`ProductionTask.RequiredSkillId` (nullable Guid reference, ADR-0008, M33 additive `cases` column; Test DB applied, Dev untouched); `ProductionService` resolves the skill (blind 404 cross-org) and enforces live grants on create-with-assignee, rework-create-with-assignee, reassign/substitution and start; `SetRequiredSkillAsync` (tasks.update, non-terminal, assignee must hold the new requirement, null clears); rejection is Validation naming the skill (localized `errValidation` client-side via the shared interpreter); revocation never auto-unassigns; tasks without a requirement unaffected. API: `RequiredSkillId` on create DTO + both task DTO shapes, `POST /tasks/{id}/required-skill` (tasks.update). UI: create picker (renders when the users.read-gated catalog loads), row display, set/clear select; 2 keys ×4. No capacity/workload gating (no reliable data), no equipment authorizations (E-510-14).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend full | `dotnet test DentalLab.slnx` (repo root; API stopped for build — Windows DLL lock, own task process) | **30+4+221=255/255, 0 failed**, exit 0 (baseline 253 + 2 new TaskSkillGuardTests) | Console only. |
| Focused backend | `dotnet test tests/DentalLab.IntegrationTests --filter FullyQualifiedName~TaskSkillGuardTests` | **2/2**, exit 0 (gates on create/reassign/start + revocation semantics; set/clear/terminal/cross-org) | Console only. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=999` (997 + 2 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/production.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **8 passed** (6 + 2 new skill-gated), zero pageerrors. Journey: API skill+grant+invite → UI guarded create → row requirement → rejected reassign (alert + API state unchanged) → clear → assign succeeds → cross-org 404. One assertion fixed en route (option text contains member names — asserted via API state instead). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **272 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 | Same artifact location. |
| Defect found + fixed | `Result<T>.Ok(null)` throws by design — restructured to resolve-only-when-present (no new helpers, no semantics change). Real failure, trace-proven, green after fix. | Backend tests. |

## G14-S1 equipment registry + maintenance 2026-10-22 — REQ-EQP-01 first slice (HEAD `64e08c9`, tree dirty, no commit)

`Equipment` (Active/OutOfService/Retired, Retired terminal) + `MaintenanceOrder` (Open→Done|Cancelled terminal, mandatory close notes); `EquipmentService` (unique serial per org, reason 3–1000 required out-of-service, blind cross-org 404s); M32 `equipment` schema (2 tables, UX org-serial, RowVersion; Test DB applied, Dev untouched); 11 endpoints (`EquipmentEndpoints` + DTOs/validators + Program wiring); Equipment page (registry form, overdue section, expandable detail with schedule/complete/cancel dialogs, nav + route); 17 keys ×4 + StatusText map extended (OutOfService/Retired/Done). Reads `equipment.read`; registry writes `equipment.manage`; retire `equipment.retire`; closes `maintenance.execute`. Overdue = Open + due < server today (no recurrence, no SLA). Calibration (OQ-S6), downtime windows, assignment guards deferred (E-510-13).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend full | `dotnet test DentalLab.slnx` (repo root) | **30+4+219=253/253, 0 failed**, exit 0 (baseline 251 + 2 new EquipmentTests) | Console only. |
| Focused backend | `dotnet test tests/DentalLab.IntegrationTests --filter FullyQualifiedName~EquipmentTests` | **2/2**, exit 0 (registry lifecycle incl. retired-terminal + cross-org blind; maintenance close-terminal + overdue listing) | Console only. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=997` (980 + 17 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/equipment.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **2 passed**, zero pageerrors. Journey: API registry + 409 duplicate serial + 404 unknown id → UI register → out-of-service dialog → overdue schedule → complete dialog → overdue clears → retire dialog → terminal UI. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **270 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 (final gate over G14-S1 code) | Same artifact location. |
| Defects found + fixed | (1) `CloseNote` vs `ResolutionNote` config mismatch; (2) `Equipment` namespace/type collision → `DomainEquipment` alias in 3 files; (3) overdue-section locator collision (button-scoped rows); (4) unwrapped status text breaking exact match → status Pill; (5) `Europe/Berlin` option breaking a currency substring matcher (short city labels). All trace-proven, green after fix. | Backend build + specs. |
| Re-verified 2026-10-22 (post-commit `2df6edf`, clean tree) | EquipmentTests **2/2** fresh (`--no-build`; full rebuild blocked by live-API DLL lock, PID-identified own task process — no rebuild needed, binaries match committed source); `equipment.spec.ts` **2/2** fresh (both viewports, live :5199/:5173, zero pageerrors); `tsc` clean; i18n PASS; code re-audit: 11 endpoints, no calibration/downtime/notify/AI scope, 17 keys ×4 (68 locale hits), unique-violation 2601/2627→409 mapping confirmed in `EfUnitOfWork`, overdue predicate exact (`Open` + `DueDate < today`, server `IClock`). No ledger change (131–139 VERIFIED stands, 140 O stays NOT_STARTED). | Console only. |

## G31-R away-today strip 2026-10-22 — roster visibility without new endpoints (HEAD `64e08c9`, tree dirty, no commit)

`AwayTodayStrip` on the Members Time-off section: approved absences overlapping the device-local today, derived client-side from the already-fetched `GET leave-requests` list (managers see the roster, members their own rows — permission-aware by construction, never guessed). Empty state says "visible", never "everyone". 2 keys ×4. No backend change (frontend-only slice; backend 250/250 stands).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 (after fixing a missing `: null` branch) | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=980` (978 + 2 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/leave.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **6 passed** (4 + 2 new strip), zero pageerrors. Journey: member joins via real invite flow → API create/submit/approve over a 3-day window (always overlaps local today) → strip shows the member → empty text absent. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **268 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 (final gate over detector + strip + wizard code) | Same artifact location. |

## G07-F intake wizard 2026-10-22 — stepped intake, review-gated submit (HEAD `64e08c9`, tree dirty, no commit)

Single-form intake rebuilt as a 4-step wizard (clinic+patient → lines → schedule+notes → review), same draft state, same DTO, same endpoint, same server validation. Free navigation (step indicator + Back/Continue, no data loss); review carries the gap summary and gates submit (`disabled` while gaps exist). 7 keys ×4. No backend change (frontend-only slice; backend 250/250 stands).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=978`, `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/cases.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **16 passed** (14 + 2 new wizard), zero pageerrors. Covers: gap summary on review, wizard navigation without data loss, disabled submit with gaps, updated journey/validation flows. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **268 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 (final gate over detector + strip + wizard code) | Same artifact location. |
| Defect found + fixed | Stray submission in the first single-form wizard version: trace proved a browser POST 201 + form reset mid-navigation (step confusion, navigation timeouts). Exact dispatch unproven; eliminated structurally — only the review step is a `<form>` now, so navigation buttons and Enter outside review cannot submit. Journey green after the fix, full gate green. | Console + trace (git-ignored). |

## Open revision requests detector 2026-10-22 — G09→dashboard connection (HEAD `64e08c9`, tree dirty, no commit)

13th `ExceptionService` detector `open-revision-requests`: open G09-S3 requests with case-number/version titles + body snippets, deep-linked to cases, gated `cases.read`, no thresholds or SLA invented. `IDesignRevisionRequestStore.ListOpenAsync` + impl. Home label `excOpenRevisionRequests` ×4 (items auto-link via caseId, no group link needed).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.IntegrationTests --filter FullyQualifiedName~ExceptionTests` (repo root) | **5/5**, exit 0 (4 + 1 new: fires with case link, quiet after resolve, gated without cases.read, isolated cross-org). One test compile error fixed en route (local name collision — test-only). | Console only. API stopped for build (Windows DLL lock). |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/exceptions.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **12 passed** (10 + 2 new), zero pageerrors. Journey: API creates request → `Open revision requests` visible → first link lands on the real case. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **268 passed, 0 failed, 8 skipped (pre-existing), ~9 min**, EXIT 0 (final gate over detector + strip + wizard code) | Same artifact location. |

## G49 display prefs 2026-10-22 — font scale + timezone, no fake toggles (HEAD `64e08c9`, tree dirty, no commit)

`DisplayPrefsProvider` (font standard/large/xl + system/5-IANA-zones, `dl.font`/`dl.tz`, `data-font` on `<html>`, 112.5%/125% root rules) in the sidebar footer (desktop aside + mobile More drawer); timezone threaded through `formatDateTime`/`formatDate`/`formatDayLabel`; 5 keys ×4 (existing `timeZone` label reused). No backend, no migration (device-local by design — "persisted per device where supported").

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 (after fixing a `timeZone` key collision with the org form — reused the identical key) | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=970` (965 + 5 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/display.spec.ts --reporter=line` (`frontend/`; both viewports) | **2 passed**, zero pageerrors. Proves: invalid stored zone falls back to System; font applies + persists + clears; Tehran vs New York moves a real note timestamp; tz persists across reload. Three spec/product bugs fixed en route: (1) sync localStorage write needed before setState (effects run post-render — dates went stale); (2) date components must subscribe to the prefs context (documented in format.ts); (3) addInitScript re-runs on reload and poisoned tz asserts (restructured); mobile drawer scoping + dispatchEvent click (fixed bottom-nav never settles for synthetic clicks). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **264 passed, 0 failed, 8 skipped (pre-existing), 8.9 min**, EXIT 0. One REAL regression caught and fixed en route: `Europe/Berlin` option text contained `EUR`, breaking ux-hardening's currency substring matcher — zone labels are now short city names (values stay IANA); focused re-run 2/2 then full green. | Same artifact location. |

## G09-S3 revision requests 2026-10-22 — version-anchored lifecycle (HEAD `64e08c9`, tree dirty, no commit)

`DesignRevisionRequest` (case + asset + version snapshot + body + Open/Resolved/Rejected + resolution fields + RowVersion); M31 one new table, SQL reviewed, Test DB now **26 migrations, latest `..._M31_RevisionRequests`**, Dev untouched. `DesignRevisionService` (create/list/resolve/reject, `cases.update` authority, blind 404s, terminal lifecycle — second close → 409, `case.review-*` events + `review.*` audit). Endpoints `GET|POST /cases/{id}/revision-requests`, `POST .../{reqId}/resolve|reject` (422 vague, 404 blind, 409 terminal). UI RevisionSection (create form, status pills, ReasonDialog-gated resolve/reject; 9 keys ×4, `noRequests` reused).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **216/216 = 250/250**, exit 0 (214 + 2 new revision tests; DesignRevisionTests 2/2). API stopped for build (Windows DLL lock). One test-expectation bug fixed en route (unknown-id resolve checks existence before payload shape → 404, not 422 — service correct). | Console only. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=965` (956 + 9 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/design.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **4 passed** (2 + 2 new revision), zero pageerrors. Journey: 422 vague + 422 short-note + 201 create + 200 resolve + 409 re-close → UI form create → dialog-gated reject → Rejected pill → no buttons on closed row. One spec bug fixed en route (substring 'Rejected' matched pill + meta line — now exact). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | First run **259 passed / 1 failed / 8 skipped** (failing name unrecovered — log cleaned before capture); two immediate re-runs **260 passed, 0 failed, 8 skipped (pre-existing), ~9 min each**, EXIT 0. Transient flake, no recurrence. | Same artifact location. |

## G09-S2 pinned approvals 2026-10-22 — decisions bind versions, explicit pin (HEAD `64e08c9`, tree dirty, no commit)

`DesignApproval` (immutable rows: case + asset + version snapshot + Approved/Rejected + reason) + `CaseDesignPin` (one per case, unique `UX_CaseDesignPin_Case`, RowVersion); M30 two new tables, SQL reviewed, Test DB now **25 migrations, latest `..._M30_DesignApprovals`**, Dev untouched. `DesignApprovalService` (approve/pin/unpin/list, `cases.update` authority, blind 404s, `case.design-*` timeline events + `design.*` audit). Endpoints `GET|POST /cases/{id}/approvals`, `POST .../pin`, `POST .../unpin` (422 vague via validator+service, 404 blind). UI ApprovalsSection (pinned banner, approve form, history with pin buttons; 10 keys ×4).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **214/214 = 248/248**, exit 0 (212 + 2 new approval tests; DesignApprovalTests 2/2). API stopped for build (Windows DLL lock). Two test bugs fixed en route (fixture asserted v2 for an independent upload; long-lived test scope caused EF staleness) — product code was correct in both cases; tests rewritten to real-chain + fresh-scope discipline. | Console only. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=956` (946 + 10 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/design.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **2 passed**, zero pageerrors. Journey: 422 vague + 404 blind guards → UI approve v1 (no auto-pin) → pin → banner → API approve v2 (history intact, pin stays v1) → re-pin v2 → unpin → banner gone. Two spec bugs fixed en route (zero-GUID hits validator-422 not blind-404; option text collides with row text — rows now `li`-scoped). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **258 passed, 0 failed, 8 skipped (pre-existing), 8.2 min**, exit 0 | Same artifact location. |

## G09-S1 file versions 2026-10-22 — chain links + guards + badges (HEAD `64e08c9`, tree dirty, no commit)

`DigitalAsset.SupersedesAssetId` (nullable) + denormalized `Version`; filtered unique index `UX_DigitalAsset_Supersedes` (one successor — chains only); M29 additive SQL reviewed before apply (existing rows → Version 1). Upload takes `?supersedesAssetId=` as a query-string scalar (minimal APIs do not bind scalar multipart fields alongside IFormFile — same proven pattern as `caseId`). Guards: predecessor blind 404 (cross-org/deleted/unknown), identical-SHA → 409 with orphan-byte cleanup, second successor → 409, race backstop via UoW unique-violation → ConcurrencyConflictException path; no auto-attach. UI: `vN` pills + New-version-of picker (`newVersionOf`/`firstVersion` ×4).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Migration | `dotnet ef migrations script M28 M29 --idempotent` then `dotnet ef database update` (Test DB only; repo root) | SQL reviewed (ADD columns + CREATE UNIQUE ... WHERE NOT NULL); Test DB now **24 migrations, latest `..._M29_AssetVersions`**; Dev untouched | `src/DentalLab.Infrastructure/Persistence/Migrations/*M29_AssetVersions.cs` |
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **212/212 = 246/246**, exit 0 (211 + 1 new chain+guards test; M07AssetTests 6/6). API stopped for build (Windows DLL lock). | Console only. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=946` (944 + 2 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/files.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **4 passed** (2 + 2 new version), zero pageerrors. Journey: API v1→v2 (no auto-attach proven) → 409 identical → 409 fork → 404 ghost → attach v2 → UI picker creates v3 → `v3` badge. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **256 passed, 0 failed, 8 skipped (pre-existing), 8.1 min**, exit 0 | Same artifact location. |

## G18 anomaly flags 2026-10-22 — 3 rule-based detectors in G05 engine (HEAD `64e08c9`, tree dirty, no commit)

`unusual-consumption` (7d use vs prior-23d average, 2× rule), `rework-spike` (≥3 reworks in 7d), `odd-durations` (started >14d ago) — all in `ExceptionService` over existing ports, no schema change, same permission gates + blind cross-org as siblings. Home attention labels + links (3 keys ×4).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **211/211 = 245/245**, exit 0 (210 + 1 new anomaly test; ExceptionTests 4/4) | Console only. API stopped for build (Windows DLL lock). No failures en route. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=944` (941 + 3 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/exceptions.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **10 passed** (8 + 2 new spike), zero pageerrors. Journey: 3 API fails + reworks → `Rework spike` visible → first link lands on the real case. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **254 passed, 0 failed, 8 skipped (pre-existing), 7.8 min**, exit 0 | Same artifact location. |

## G50 release verification 2026-10-22 — install verifier + tamper drill (HEAD `64e08c9`, tree dirty, no commit)

A manifest nobody can verify is decorative: `deploy/windows/Verify-Installation.ps1` (new, ASCII-only PS 5.1, read-only) recomputes SHA256+bytes per manifest entry and reports missing/changed/extra with exact totals (exit 0/1). `Publish.ps1` step 4 now also copies the manifest into `stage/app/` (travels with the API binaries via Install.ps1) and re-runs the writer so the traveled copy is itself covered. No product code touched.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Self-check | `.../Verify-Installation.ps1 -TargetDir deploy/windows/stage` (repo root) | `VERIFY-OK`, **529 files, 0/0/0**, exit 0 (manifest `ee514c3`, 2026-10-21 build) | Console + script |
| Tamper drill | copy stage → `C:/DentalLabVerifyCopy`, modify `frontend/index.html`, delete `app/appsettings.json`, add `app/rogue.dll`, re-run verifier, delete copy | `VERIFY-MISMATCH` with **exactly** `MISSING app/appsettings.json` / `CHANGED frontend/index.html` / `EXTRA app/rogue.dll`, exit 1; temp removed, stage untouched | Console only |

## 509 backup/restore drill 2026-10-22 — procedure + isolated verify (HEAD `64e08c9`, tree dirty, no commit)

No mechanism existed (honestly recorded). Built: `deploy/windows/Backup-Database.ps1` (CHECKSUM+COMPRESSION+VERIFYONLY, prints path/bytes/SHA256; ASCII-only, PS 5.1-safe) and `deploy/windows/Restore-Verify.ps1` (refuses existing names — never overwrites; read-only source facts; RESTORE+MOVE; DBCC CHECKDB; migration count/latest/ONLINE compare; drops the copy unless `-Keep`). Procedure: `docs/operations/backup-restore.md` (prereqs, commands, explicit non-scope). Two defects fixed en route: instance Backup dir is service-ACL-only so hashing failed there → shared `C:\DentalLabOsBackups` with a Modify grant for `NT SERVICE\MSSQLSERVER`; FILELISTONLY column index for Type (2, not 1). Dev DB never touched; drill source was Test (read-only), restored copy dropped.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backup | `powershell -ExecutionPolicy Bypass -File deploy/windows/Backup-Database.ps1 -Server localhost -Database DentalLabOs_Test` (repo root) | `BACKUP-OK`: 2,690 pages, `DentalLabOs_Test-20261022-073730.bak`, **5,296,128 bytes**, SHA256 `3ecd3e6c…95d2e7`, VERIFYONLY "backup set valid" | `C:\DentalLabOsBackups\` (outside repo, retained for re-verify) + script |
| Restore drill | `.../Restore-Verify.ps1 -Server localhost -SourceDatabase DentalLabOs_Test -BackupFile 'C:\DentalLabOsBackups\...' -RestoreName DentalLabOs_RestoreCheck` | `RESTORE-VERIFY-OK`: source 23 migrations/latest `..._M28_Skills`; restored ONLINE, CHECKDB clean, 23/identical; copy dropped (only Dev+Test remain) | Console + procedure doc |
| Regression | — | No product code touched (deploy scripts + ops doc only); backend 244/244 + E2E 252/252 gates stand | — |

## G45 version comparison 2026-10-22 — net-change view across revisions (HEAD `64e08c9`, tree dirty, no commit)

RevisionsSection gains a from/to version comparison: each revision stores only its own step diff, so the UI chains step diffs across the selected range into net per-field changes (first-seen `from`, last-seen `to`), client-side over the already-fetched list — no new endpoint, no schema change. Degenerate ranges (same/reversed) render the guidance hint instead of a comparison. `compareVersions`/`compareFrom`/`compareTo`/`compareRangeHint` ×4.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=941` (937 + 4 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/cases.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **14 passed**, zero pageerrors. New test: two API revises (v1→v2→v3) → default r1→r2 range shows net v1→v3 → same-version selection shows the hint. First attempt failed environmentally (Vite :5173 down — all tests refused connection; restarted, re-ran green). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **252 passed, 0 failed, 8 skipped (pre-existing), 8.0 min**, exit 0 | Same artifact location. |

## G12 skills S1 2026-10-22 — catalog + capabilities + expiry facts (HEAD `ee514c3`, tree dirty, no commit)

`Skill`/`MemberSkill`/`MemberCredential` (`Domain.Identity`, levels are free-text labels, expiry is a fact flag) + M28 (`identity.Skills/MemberSkills/MemberCredentials`, org unique name, member indexes; applied to Test DB at API startup, Dev DB untouched). `SkillService` (`Application.Identity`): users.read lists/capabilities, users.manage writes, blind 404s, add/grant/revoke/remove audited. 7 endpoints (`GovernanceEndpoints` + credentials group). Members skill catalog + per-member capabilities UI (expiry pills, 11 keys ×4).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **210/210 = 244/244**, exit 0 (208 + 2 new `SkillTests`) | Console only. API stopped for build (Windows DLL lock). Two real defects fixed en route (tracked-entity delete conflict → key-based deletes; missing `IgnoreQueryFilters` on delete queries). |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=937` (926 + 11 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/workspace.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **20 passed**, zero pageerrors. Skills test: catalog create → grant with level → credential with past expiry (Expired pill) → revoke/remove round-trip; cross-org (empty catalog, blind capabilities 404, foreign create 403). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **250 passed, 0 failed, 8 skipped (pre-existing), 7.6 min**, exit 0 | Same artifact location. |

## G45 timeline view 2026-10-22 — audit as scannable timeline (HEAD `ee514c3`, tree dirty, no commit)

Audit page gains a table/timeline toggle persisted in `?view=` (survives filter commits via explicit preservation, reload, and pager; switching back clears it). Timeline view renders the same filtered page through the shared `Timeline` component (action + time/actor/outcome meta). `timelineView`/`tableView` ×4. Presentation-only: no backend change. G45-F stays IN_PROGRESS (version comparison beyond revisions still missing).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 (one `setParams` strictness error fixed en route with an explicit record builder) | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=926` (924 + 2 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/ux-hardening.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **14 passed**, zero pageerrors (toggle → URL → entries → reload → back to table). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **248 passed, 0 failed, 8 skipped (pre-existing), 7.5 min**, exit 0 | Same artifact location. |

## Security sweep 2026-10-22 — HTTP matrix over new routes (HEAD `ee514c3`, tree dirty, no commit)

`NewEndpointsSecurityTests` (3/3, real WAF host + JWT + route policies): anonymous 401 on all 13 new-route shapes (intel, audit export, home GET/PUT, leave list/create/submit, checklist list/create, demand, skills list/create, capabilities); least-privilege member (default Member role, users.read) reaches own home row + own leave list + skills list + own capabilities (200, no over-blocking) but 403 on every gated write and cross-member row, 404 on unknown ids; cross-org owner gets path-org 403s (leave list, audit export, demand, skills list/create) and blind 404s (home, intel, leave submit, checklist list/create, capabilities, skill grant). No product change required — every boundary held as designed. Three test-authoring defects fixed en route (org creation needs a memberless token; invites need an org-scoped client, not the shared memberless one; member invite needs the Member role or roster reads 403 vacuously).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.IntegrationTests` (repo root) | **210/210** (208 + 2 SkillTests), exit 0; full backend **30+4+210=244/244** | Console only. |

## Content slice 2026-10-22 — Governance/Pricing/Catalog empty states (HEAD `ee514c3`, tree dirty, no commit)

Final empty-state pass: Roles/Branches/Invitations/Audit, Pricing lists/prices, Catalog yet/match (`noRoles`/`noBranches`/`noInvitations`/`noAuditMatch`/`noListPrices`/`noCatalogYet`/`noCatalogMatch` ×4). Bare-`<Empty/>` backlog closed: 10 remaining sites are all documented defensive null-branches (Release 3, Ops 1, intel/onboarding/statement/price nulls, procurement intel, case fallback). Presentation-only: no backend change, backend gate 239/239 stands.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=924` (917 + 7 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/cases.spec.ts e2e/ux-hardening.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **26 passed**, zero pageerrors (catalog yet/match + audit no-match assertions added). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **248 passed, 0 failed, 8 skipped (pre-existing), 7.4 min**, exit 0 | Same artifact location. |

## 510 release package 2026-10-22 — version manifest (HEAD `ee514c3`, tree dirty, no commit)

`deploy/windows/Write-VersionManifest.ps1` (PS 5.1-safe, ASCII-only): records build UTC time, git HEAD, configuration + SHA256/bytes for every staged file into `stage/version-manifest.json`; wired as Publish.ps1 step 4/4 (step labels corrected 1–3→1–4). Two defects fixed en route: `utf8NoBOM` encoding name does not exist on PS 5.1 (BOM-less UTF-8 via `UTF8Encoding($false)`); relative `-StageDir` corrupted manifest paths (resolved to absolute first).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Release pipeline | `powershell -ExecutionPolicy Bypass -File deploy/windows/Publish.ps1` (repo root) | exit 0 end-to-end first pass except manifest step; after the two fixes, manifest step exit 0: **529 files**, HEAD `ee514c3`, ~164 MB stage, paths verified `app/...` + `frontend/...`, zero `rce/`-prefix corruption, `stage/` git-ignored so the tree stays clean | `deploy/windows/stage/` (git-ignored, local only) + `deploy/windows/Write-VersionManifest.ps1` |
| Regression | — | No product code touched (deploy scripts only); backend 239/239 + E2E 248/248 gates stand from the G19/content slices | — |

## Content slice 2026-10-22 — CaseDetail/ClinicDetail empty states (HEAD `ee514c3`, tree dirty, no commit)

Third empty-state pass: CaseDetail history/lines/files/revisions, ClinicDetail dentists/overrides/statement-lines (`noHistory`/`noCaseLines`/`noFiles`/`noRevisions`/`noDentists`/`noOverrides`/`noStatementLines` ×4). Intentionally untouched: defensive `!data` null-branches + the unreachable case fallback (specific text could lie about transient states; documented in the guide). Bare-`<Empty/>` backlog 25→18. Presentation-only: no backend change, backend gate 239/239 stands.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=917` (910 + 7 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/cases.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **12 passed** (10 + 2 new detail-states), zero pageerrors. New test builds clinic + accepted case via API, asserts all 6 new texts across both detail pages. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **248 passed, 0 failed, 8 skipped (pre-existing), 7.4 min**, exit 0 | Same artifact location. |

## Content slice 2026-10-22 — Home/Finance/Members empty states (HEAD `ee514c3`, tree dirty, no commit)

Second empty-state pass: Home activity/actions/commercial/prices, Finance forecast (both bare sites), Members roster — each names its own emptiness (`noActivityYet`/`noTopActionsYet`/`noCatalogMix`/`noPriceLists`/`noForecast`/`noMembers` ×4). Bare-`<Empty/>` backlog 32→25 (guide updated). Presentation-only: no backend change, backend gate 239/239 stands.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=910` (904 + 6 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/dashboard.spec.ts e2e/finance.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **16 passed**, zero pageerrors (fresh-org empty texts asserted in the setup test). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **246 passed, 0 failed, 8 skipped (pre-existing), 7.3 min**, exit 0 | Same artifact location. |

## G19 demand outlook 2026-10-22 — honest projection, no auto-purchase (HEAD `ee514c3`, tree dirty, no commit)

`DemandOutlookService` (`Application.Inventory`): per active item (cap 50, disclosed), trailing-window consume+waste average (new bounded `ListSinceAsync` port, cap 5000) × explicit lead-time default 7d (param 1–90, echoed) vs live on-hand (all locations) + open PO inflow (Sent/PartiallyReceived, cap 100, `IncomingCapped` disclosed); shortfall flagged only when coverage < 0; no scores/ETAs/predictions (asserted). `GET /api/v1/orgs/{orgId}/inventory/demand` (inventory.read, path-org re-check → blind 403). Inventory "Demand outlook" section (committed window/lead inputs, assumption labeled, shortfall pills, math line per row, 6 keys ×4). Movement types migrated to shared `StatusText` (9 keys ×4, filter options + both movement lists). No schema change, no migration.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **205/205 = 239/239**, exit 0 (203 + 2 new `DemandOutlookTests`) | Console only. API stopped for build (Windows DLL lock). One failure en route (non-generic `Result` overload — added, same pattern as TaskChecklistTests). |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=904` (889 + 9 movement + 6 demand), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/inventory.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **8 passed**, zero pageerrors. New outlook test: 90/100 consumed → shortfall pill + labeled assumption → open PO inflow → flag clears on reload; cross-org → 403. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **246 passed, 0 failed, 8 skipped (pre-existing), 7.4 min**, exit 0 | Same artifact location. |
| Regression note | `e2e/inventory.spec.ts` (Journey I, fa-default) | My movement-`StatusText` migration broke 5 raw-code row assertions (`Receipt`, `Reserve`, …); fixed test-side to locale-aware matchers — product correct in every case (same class as the earlier HandedOver/PartiallyPaid churn). | — |

## G46 setup checklist 2026-10-21 — progressive onboarding (HEAD `ee514c3`, tree dirty, no commit)

Home setup strip replaced by a 4-step checklist (clinic, catalog, team, first case) with per-step done/todo derived from persisted totals (new total-only `allCases` query; team done when a second active member exists); section hides only when all steps done; `setupCasesBody`/`setupDone` ×4 (setupHint updated 3→4 steps). Presentation-only: no backend change, backend gate 237/237 stands.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=889` (887 + 2 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/ux-hardening.spec.ts e2e/dashboard.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **24 passed**, zero pageerrors. Dashboard setup test re-cut to progressivity (4 links, 0 Done → clinic+catalog via API → 2 Done). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **244 passed, 0 failed, 8 skipped (pre-existing), 7.9 min**, exit 0 | Same artifact location. |
| Regression note | `e2e/ux-hardening.spec.ts` (ops-independence premise) | Caught a real regression: the new cases-total query first joined the blocking load set, hiding ops placeholders behind the skeleton during delayed loads. Fixed product-side (query moved to the independent ops set + explicit `casesReady` gate). | — |

## G13 checklists 2026-10-21 — task steps + completion guardrail (HEAD `ee514c3`, tree dirty, no commit)

`TaskChecklistItem` (`Domain.Cases`, positioned steps + done timestamps) + M27 (`cases.TaskChecklistItems`, org/task index; applied to Test DB at API startup, Dev DB untouched). `ProductionService` checklist CRUD (tasks.read list; tasks.update mutations on non-terminal tasks only; add/remove audited, done-toggles are progress); `CompleteTaskAsync` refuses completion with open items (conflict, server-enforced). 4 endpoints (list/add/set-done/remove with tasks.read/tasks.update route perms). CaseDetail expandable per-task checklist (lazy load, local `useMutation` runner + 3 keys ×4). Two real defects fixed en route: (1) `useMutation().run` returns `Promise<void>` — success side-effects (clear input, refresh list) must live inside the action closure + refresh callback (the established Members/Governance pattern), never `.then` on its result (always undefined); found via trace forensics (POST 201 + GET 200 with the item, yet no checkbox — the refresh never ran). (2) Checklist mutations must avoid the parent runner: the case-body `detail.loading` gate unmounts the whole tree on refresh, wiping the open panel (found via scratch-DOM dumps: panel length shrank after add). Also fixed test-side: history `<li>` collision (section scoping), controlled-checkbox `.check()` race (click + retrying assert), guard message asserts the stable conflict code text (UI never renders raw detail, by design).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **203/203 = 237/237**, exit 0 (201 + 2 new `TaskChecklistTests`) | Console only. API stopped for build (Windows DLL lock). Two failures en route, both honest: non-generic `Result` overloads (added); audit assert before relay drain (established pattern). `dotnet ef migrations add M27_TaskChecklist` clean. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=887` (884 + 3 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/production.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **6 passed** (4 + 2 new checklist), zero pageerrors. Journey: add 2 steps → complete refused (stable conflict text, stays In progress) → check both → Completed → reload persists checked; blind cross-org 404. | `frontend/test-results/` (git-ignored). Trace + scratch-DOM forensics above. |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **244 passed, 0 failed, 8 skipped (pre-existing), 7.4 min**, exit 0 | Same artifact location. |

## G31 time off 2026-10-21 — leave/sick requests with approval (HEAD `ee514c3`, tree dirty, no commit)

`LeaveRequest` (`Domain.Identity`, inclusive `DateOnly` range, no balances) + M26 (`identity.LeaveRequests`, org + org/member indexes; applied to Test DB at API startup, Dev DB untouched). `LeaveService` (`Application.Identity`): Draft→Submitted→Approved/Rejected, Cancel from Draft/Submitted; self or `users.manage` act; reviewers need `users.manage` and can never decide their own request (SoD, owner included); overlapping Submitted/Approved ranges rejected (integrity); blind 404s; every transition audited. 6 endpoints (`GovernanceEndpoints`): create/list/submit/approve/reject/cancel. Members "Time off" section: own create/submit/cancel, approve/reject only on server-computed `canReview`, localized kind/status/dates (`timeOff`/`timeOffHint`/`kindLeave`/`kindSick`/`leaveFrom`/`leaveTo` ×4; statuses via shared `StatusText`).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **201/201 = 235/235**, exit 0 (199 + 2 new `LeaveTests`) | Console only. API stopped for build (Windows DLL lock). One failure en route (audit assert before relay drain — fixed test-side with the established `OutboxRelay` pattern; flow itself was green). `dotnet ef migrations add M26_LeaveRequests` clean. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=884` (878 + 6 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/leave.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **4 passed**, zero pageerrors. Journey: owner UI create→submit (no Approve on own row) → API self-approve 409; member via real invite/accept API → API create+submit → owner UI approve with note → Approved; overlap → 409; blind cross-org (empty list, foreign submit 404). One stale-list failure en route (UI fetched before member API submit; fixed test-side with reload). | `frontend/test-results/` (git-ignored). Server telemetry confirmed the leave routes live. |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **242 passed, 0 failed, 8 skipped (pre-existing), 7.3 min**, exit 0 | Same artifact location. |

## G07 intake gap summary 2026-10-21 — pre-submit draft review (HEAD `ee514c3`, tree dirty, no commit)

Cases create form shows a live pre-submit gap summary computed from the local draft (missing clinic / lines / catalog item / tooth / shade, one entry per kind, `role=status`; hidden when complete; the server still validates on submit). `intakeGaps`/`intakeGapMissing` ×4. Presentation-only: no backend change, backend gate 233/233 stands. G07-F stays IN_PROGRESS (multi-step wizard + conditional fields still missing).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=878` (876 + 2 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/cases.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **10 passed**, zero pageerrors. New test: 4-gap summary → complete draft → summary clears. Two strict-mode failures en route (duplicate clinic-name text via onboarding overview; fixed test-side with section scoping). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **238 passed, 0 failed, 8 skipped (pre-existing), 7.1 min**, exit 0 | Same artifact location. |

## Content slice 2026-10-21 — specific empty states, Cases filter labels (HEAD `ee514c3`, tree dirty, no commit)

Cases/Clinics lists distinguish "nothing yet" from "no filter match" (`noCasesYet`/`noCasesMatch`/`noClinicsYet`/`noClinicsMatch` ×4, each naming the next step — the create form above / clearing filters); Cases status filter options moved to `StatusText` (missed in the earlier migration); terminology-guide backlog updated (32 bare sites left, Procurement intel branch documented as defensive). Presentation-only: no backend change, backend gate 233/233 stands.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=876` (872 + 4 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/cases.spec.ts -g "empty states"` (`frontend/`; Test DB :5199, both viewports) | **2 passed**, zero pageerrors. One strict-mode failure en route (two `Search` inputs on /cases; fixed test-side with section scoping). | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **236 passed, 0 failed, 8 skipped (pre-existing), 7.1 min**, exit 0 | Same artifact location. |

## G41 home shortcuts 2026-10-21 — per-member layouts + role defaults (HEAD `ee514c3`, tree dirty, no commit)

`MemberHomeLayout` (`Domain.Identity`, one row per membership, shortcut ids as validated catalog strings) + M25 (`identity.MemberHomeLayouts`, PK membership, org index; applied to Test DB at API startup, Dev DB untouched). `HomeLayoutService` (`Application.Identity`): self-service or `users.manage`, blind 404 for foreign/unknown memberships, unknown-id and over-cap (>12) rejected, active-members only, updates audited (`home-layout.updated`). `GET/PUT /api/v1/memberships/{id}/home` (authenticated, no route perm — the service is the authority; data authZ untouched by construction). Home "My shortcuts" section: Administrator vs Member first-run defaults, quick-link pills, customize checkboxes + explicit save (`myShortcuts`/`myShortcutsHint`/`customizeShortcuts` ×4; unknown server ids ignored, never rendered). One naming fix en route (`cases-new` → `cases`: no such route exists; shortcuts link only to real routes).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** + Arch **4/4** + Integration **199/199 = 233/233**, exit 0 (197 + 2 new `HomeLayoutTests`) | Console only. API stopped for build (Windows DLL lock). `dotnet ef migrations add M25_HomeLayouts` clean (first attempt failed on the lock, not the code). |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=872` (869 + 3 new), `I18N AUDIT: PASS`, exit 0 | Console only. |
| Focused E2E | `npx playwright test e2e/workspace.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **18 passed** (16 + 2 new shortcuts), zero pageerrors. New test: admin defaults → customize (add desk) → save → reload persists; API unknown-id → 422, foreign → 404. | `frontend/test-results/` (git-ignored). Server telemetry confirmed `GET /memberships/{id}/home` ×124 during the run. |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **234 passed, 0 failed, 8 skipped (pre-existing), 7.0 min**, exit 0 | Same artifact location. |

## G45 server-side audit export 2026-10-21 — audit.export wired (HEAD `ee514c3`, tree dirty, no commit)

`AuditExportService` (`src/DentalLab.Application/Audit/AuditExportService.cs`) pages the existing `IAuditReader` port (no new tables) through the full filtered history up to a hard 2000-row cap (200/page × 10), returning CSV with the stable 10-column header plus the shared formula-injection guard. `GET /api/v1/orgs/{orgId}/audit/export` (`GovernanceEndpoints.cs`) requires `perm:audit.export` (route + service defense-in-depth; previously defined but unused — the default admin role holds only `audit.read`, owners bypass via `Has`) and rejects path orgIds disagreeing with the caller; `X-Export-Total/Rows/Truncated` headers state the bound honestly; streamed via `Results.Stream` (attachment). AuditPage "Download full history" button uses bearer `apiDownload` + blob (`exportFullHistory` fa/en/ar/de). Two real defects fixed en route: (1) `IAuditReader` was registered in Api/Program.cs only, so the test host (built from Infrastructure DI) could not resolve it — moved into `DependencyInjection.cs`; (2) `EfAuditReader` relied on ambient tenant scope instead of the sibling-store convention — now `IgnoreQueryFilters() + Where(TenantId)` (the old comment's "structurally impossible" claim was false without it).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` + `.../ArchitectureTests` + `.../IntegrationTests` (repo root) | Unit **30/30** (26 + 4 new `AuditExportServiceTests`) + Arch **4/4** + Integration **197/197** (195 + 2 new `AuditExportIntegrationTests`), exit 0 | Console only. Three failures en route, all fixed honestly: CRLF vs `Split('\n')` in two header asserts (test-side trim, product `AppendLine` correct); `IMembershipStore` has no `InviteAsync` (resolve `MembershipService`); empty export because org creation emits no audit event (seed via `InviteAsync`, proven pattern) — plus the two real product fixes above. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=869` (868 + `exportFullHistory`), `I18N AUDIT: PASS`, exit 0; new key verified wired (absent from unused list) | Console only. |
| Focused E2E | `npx playwright test e2e/workspace.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **16 passed** (37.5 s), zero pageerrors. Extended audit-export test: page CSV + full-history download (`audit-*-full.csv`) + header assert + blind cross-org export → 403. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **232 passed, 0 failed, 8 skipped (pre-existing), 7.0 min**, exit 0 | Same artifact location. |

## G30 supplier intel 2026-10-21 — counted facts, no scores (HEAD `ee514c3`, tree dirty, no commit)

`SupplierIntelService` (`src/DentalLab.Application/Procurement/SupplierIntelService.cs`) aggregates persisted M19 purchase rows: order counts by status, ordered/received quantities, spend per currency (priced lines only), receipt + discrepancy-note counts, 5 recent orders, rule-fired warnings (`receipt-discrepancies`, `closed-short`), 50-order cap with `truncated` flag. `GET /api/v1/suppliers/{id}/intel` (`procurement.request`, blind 404 cross-org), DI wired. Expandable `SupplierIntel` UI in `Procurement.tsx` suppliers tab (9 `supplierIntel`/`intel*` keys ×4 locales). No new tables. No scores/ratings/ETAs anywhere (asserted in tests).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test tests/DentalLab.UnitTests` → `dotnet test tests/DentalLab.ArchitectureTests` → `dotnet test tests/DentalLab.IntegrationTests` (repo root) | Unit **26/26** + Arch **4/4** + Integration **195/195 = 225/225**, exit 0 (prior 223 + 2 new `SupplierIntelTests`) | Console only. Two test-authoring defects fixed en route (async `Intel()` helper; `StockMovementDetails` has no `.Value`). API stopped for build (Windows DLL lock), restarted after. |
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=868`, `I18N AUDIT: PASS`, exit 0 (859 + 9 new intel keys; all 9 wired — verified zero intel keys in the unused list) | Console only. |
| Focused E2E | `npx playwright test e2e/procurement.spec.ts --reporter=line` (`frontend/`; Test DB :5199, both viewports) | **4 passed** (8.4 s), zero pageerrors. New intel assertions: expand supplier row → `Orders: 1`, `Fill: 100/100`, `Receipts: 1 (1)`, `Receipt discrepancies: 1`, `no scores` hint; API intel payload contains no `score`/`rating`; blind cross-org intel → 404. One strict-mode failure en route (`getByText(name)` matched button + span; fixed test-side to `getByRole(button, name)`). Post-gate: two heading labels added (`supplierIntel`, `intelRecent` — the audit caught them unwired); tsc clean, audit PASS 868×4, focused spec re-run 4/4 green. | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **232 passed, 0 failed, 8 skipped (pre-existing), 6.9 min**, exit 0 | Same artifact location. |

## Content slice 2026-10-21 — shared status labels + terminology guide (HEAD `ee514c3`, tree dirty, no commit)

`StatusText` (`ui.tsx`: code→key map incl. reused task*/ticket*/cat*/normal/rush keys, raw-code fallback) replaces raw enum text on 11 pages (Shipments incl. filter options, Cases, Queue incl. task pills, Finance forecast lines, CaseDetail invoices/lines/shipments/tickets, Inventory incl. option labels, Procurement request/order pills, Desk, Ops incl. backup hint, Import job/outcome pills, ClinicDetail recents); ticket `statusLabel`/`categoryLabel` duplication removed. New: 32 `st*` keys ×4 + `docs/product/CONTENT_AND_TERMINOLOGY.md` (verified term table, status map, arrow/error conventions, 3 tracked limitations incl. ar cases/file ambiguity).

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 (one `Dict`-indexing error fixed en route with a safe cast) | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=859`, `I18N AUDIT: PASS`, exit 0; `st*` keys list as unused (inherent to data-driven lookup — runtime-verified, documented in the guide) | Console only. |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; both viewports) | **232 passed, 0 failed, 8 skipped (pre-existing), 6.8 min, zero pageerrors**, exit 0 | `frontend/test-results/` (git-ignored). 10 failures en route — all specs asserting raw codes (`HandedOver`, `Draft`, `Active`, …) in fa-default/en runs; fixed test-side to locale-aware matchers (delivery/finance/inventory specs), product correct in every case. |
| Backend | — | **No backend change** (presentation + copy only). | — |

## Case lifecycle negatives 2026-10-21 — assignment authorization (HEAD `3acf5ae`, tree dirty: +2 test files, no commit)

New `CaseAssignmentTests` (1/1): foreign/unknown member ids rejected with `validation` (never adopted), foreign cases blind (`not-found`), missing `cases.assign` forbidden, success path persists and survives refetch, closed (cancelled) cases reject assignment with `conflict`. `AssignAsync` implementation re-verified (perm + writable + case-org + closed-guard + active-member-of-org + concurrency + event + audit) — no product change.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx --no-build` (repo root) | Unit 26/26 + Arch 4/4 + Integration **193/193 = 223/223**, exit 0 (prior 222 + 1 new) | Console only. One test-authoring defect fixed en route (non-generic `Need` overload, same pattern as prior suites). |
| E2E clinic regression | `npx playwright test e2e/crm.spec.ts e2e/intelligence.spec.ts e2e/onboarding.spec.ts` (both viewports) | **14/14**, zero pageerrors (after restarting a dead API background job — environmental, no product change) | Same artifact location. |
| Frontend | — | **No frontend change.** | — |

## Batch D 2026-10-21 — clinic tenant-isolation negatives (HEAD `3acf5ae`, tree dirty: +1 test file, no commit)

New `ClinicIsolationTests` (2/2) over real persisted records: org B gets blind `not-found` on A's clinic detail/update/deactivate/reactivate, dentist list/detail/create, price overrides, statement, onboarding progress; case creation under a foreign clinic rejected; exact-name search from B yields zero (no existence oracle); A's records verified untouched; unknown IDs blind; permission gates (`forbidden` without `crm.read`/`pricing.read`) hold with no fallback. No vulnerability found — services already enforce `OrgId` re-checks; no product change, no broad edits.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Backend | `dotnet test DentalLab.slnx --no-build` (repo root) | Unit 26/26 + Arch 4/4 + Integration **192/192 = 222/222**, exit 0 | Console only — no `.trx` configured. New: `ClinicIsolationTests` 2/2. Two test-authoring defects fixed en route (stale-API DLL lock cleared; non-generic `Need` overload). |
| E2E clinic regression | `npx playwright test e2e/crm.spec.ts e2e/intelligence.spec.ts e2e/onboarding.spec.ts` (`frontend/`; both viewports) | **14/14**, zero pageerrors | Same artifact location. One environmental stall en route (API background job had died → all-`ECONNREFUSED`; restarted, re-ran green — no product change). |
| Frontend/backend | — | **No product change** (test-only addition + this ledger entry). | — |

## UI polish Batch C 2026-10-21 — home onboarding + members/invitations (HEAD `3acf5ae`, tree dirty, no commit)

Home empty-workspace strip (fresh orgs get three real next actions; derived from persisted state, hides after the first clinic); member status pills localized with status-appropriate suspend/reactivate actions; invitation state pills localized with real expiry timestamps; hardcoded `token` label localized (`inviteToken`). Backend invitation semantics re-verified from code (TTL expiry, single-use, revoke, duplicate-active conflict, audit) — no backend change; no resend endpoint exists, so none claimed.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=827`, `I18N AUDIT: PASS`, exit 0; 809/827 used, 18 unused pre-existing keys (unchanged set) | Console only. New keys: memberActive/memberSuspended/memberRemoved/invitePending/inviteAccepted/inviteRevoked/inviteExpires/inviteToken/setupTitle/setupHint/setupClinicsBody/setupCatalogBody/setupTeamBody. |
| E2E | `npx playwright test e2e/dashboard.spec.ts e2e/workspace.spec.ts e2e/auth.spec.ts` (both viewports) | green (dashboard 10/10 incl. 2 new tests; workspace+auth 30/30), zero pageerrors | New: fresh-workspace strip with real hrefs + hide-after-first-clinic; localized member/invite status/state/expiry. One test-side fix en route (mobile/desktop roster DOM order — viewport-scoped locator, product correct). |
| Backend | — | **No backend change** (presentation + already-verified invitation semantics). | — |

## UI polish Batch C 2026-10-21 — direction-aware arrows + pager labels (HEAD `887289a`, tree dirty, no commit)

Shared `FwdArrow`/`BackArrow` in `ui.tsx` (`rtl:rotate-180`, decorative aria-hidden) replace hardcoded progress/back arrows in Login/Register/Org/ConfirmEmail/Home/ClinicDetail/CaseDetail and the Landing/Queue/Shipments pagers (which also gain `prevPage`/`nextPage` accessible names; Governance pager already correct). LTR date/value ranges and comments intentionally untouched.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `I18N AUDIT: PASS`, exit 0 (no key changes — existing labels reused) | Console only. |
| Focused E2E | `npx playwright test e2e/auth.spec.ts e2e/landing.spec.ts e2e/queue.spec.ts e2e/desk.spec.ts e2e/cases.spec.ts e2e/crm.spec.ts e2e/dashboard.spec.ts` (both viewports) | **68/68**, zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; desktop-1280 + mobile-390) | **228 passed, 0 failed, 8 skipped (pre-existing skips), 7.0 min, zero pageerrors** | Same artifact location. |
| Backend | — | **No backend change** (presentation-only batch). | — |

## UI polish Batch A+B 2026-10-21 — shell foundation + dialog focus (HEAD `887289a`, tree dirty, no commit)

Source: `UI_COPY_REWRITE_DIRECTIVE.md` + `UI_POLISH_NOTES.md` refinement package (Temp attachment). Verified first that only `layout.tsx` + `index.css` differ from the repo (all other attached files byte-identical; package predates the G50 release page, so repo files were merged — never overwritten).
Batch A (shell): route-surface transition (opacity/y, 180ms, `mode="wait"`, reduced-motion aware) with shell kept mounted; conservative scroll reset preserving hash + history restoration; translated topbar breadcrumb with safe `t.home` fallback (never raw slugs/UUIDs); `release` route registered in all nav maps; `sidebar-link`/`bottom-nav-link` active hooks; theme-aware slim scrollbars (Firefox + WebKit, non-hover-only); focus-ring token; interaction feedback tokens; opt-in page/table/pill/skeleton/form-feedback primitives; RTL-aware nav motion; mobile scrollbar fallback. Batch B (primitives): dialog focus entry (autofocus descendant or panel) + focus return to trigger on close.

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| Production build | `npx vite build` (`frontend/`) | `✓ built in 2.17s`, exit 0 (pre-existing chunk-size warning only) | `frontend/dist/` (git-ignored). |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `I18N AUDIT: PASS`, exit 0 (no key changes — breadcrumb reuses existing keys) | Console only. |
| Focused E2E | `npx playwright test e2e/shell.spec.ts e2e/workspace.spec.ts e2e/cases.spec.ts e2e/desk.spec.ts e2e/import.spec.ts` (both viewports) | green after the fix below; zero pageerrors | `frontend/test-results/` (git-ignored). |
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; desktop-1280 + mobile-390) | **228 passed, 0 failed, 8 skipped (pre-existing skips), 7.2 min, zero pageerrors** | Same artifact location. |
| Regression found + fixed | mobile dialog confirm buttons intercepted by the bottom nav | Root cause: the package's `.route-surface { isolation: isolate }` trapped fixed dialog overlays inside main's stacking context, so the `z-40` bottom nav painted above `z-50` dialogs on mobile (desktop unaffected). Verified the flakier hypothesis first (`motion` transform is `none` post-animation — probe spec, then deleted). Fix: `isolation` removed (documented in CSS); `min-width: 0` kept. Re-ran desk+import mobile green; existing mobile dialog coverage is the guard. | `frontend/src/index.css` `.route-surface` note. |
| Backend | — | **No backend change** (presentation-only turn; no API/routes/contracts/migrations touched). | — |

## Verification 2026-10-21 — G50 release page (HEAD `56cf76f` + uncommitted session work)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=814`, `I18N AUDIT: PASS`, exit 0; 796/814 used, 18 unused pre-existing keys (unchanged set) | Console only. New keys: release/releaseHint/releaseVersion/releaseChanges/releaseChangesHint/releaseApplied/releasePending/releaseUpdate/releaseUpdateHint/releaseUpdateBody/releaseRollback/releaseRollbackHint/releaseRollbackBody/releaseTroubleshoot/releaseTroubleshootHint/releaseTroubleshootBody. |
| E2E release | `npx playwright test e2e/release.spec.ts` (`frontend/`; both viewports) | **4/4** (2 tests ×2), zero pageerrors | `frontend/e2e/release.spec.ts`. Covers live version/change-count/entry match against the APIs, backup-first + troubleshooting text, anonymous info source. One honesty fix en route (second test renamed to what it proves — no non-auditor UI run claimed). |
| E2E regression | `npx playwright test e2e/release.spec.ts e2e/cases.spec.ts e2e/workspace.spec.ts e2e/shell.spec.ts e2e/desk.spec.ts e2e/crm.spec.ts e2e/ops.spec.ts` (both viewports) | **68/68** | Same artifact location. Nav gains `release` — shell/workspace green. |
| Backend | — | **No backend change.** Version + migration state reuse `/api/v1/info` and `ops/health` (G50 A stays IN_PROGRESS — no dedicated release API). | — |
| DB migration | — | **No migration.** | — |

## G45 slices 2026-10-21 — revision diff view + audit CSV export (frontend-only, no status change)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=798`, `I18N AUDIT: PASS`, exit 0 | Console only. New keys: changedBy/revisionNoChanges. |
| E2E | `npx playwright test e2e/workspace.spec.ts e2e/cases.spec.ts` (both viewports) | **22/22**, zero pageerrors | Covers revision who/what/why with expandable field diffs from a real revise, and audit CSV download filename. One environmental stall en route (vite had died; restarted, re-ran green — no product change). |
| Backend | — | **No backend change.** Revision actor + structured diffs were already exposed by `ListCaseRevisions`; no new endpoint, no migration. | — |

## Full gate 2026-10-21 — post-G37 checkpoint (HEAD `56cf76f` + uncommitted session work)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; desktop-1280 + mobile-390) | **220 passed, 0 failed, 8 skipped (pre-existing skips), 7.6 min, zero pageerrors** | `frontend/test-results/` + `frontend/playwright-report/` (git-ignored, uncommitted). Validates G37+G39 together with all prior work; no new interactions (the two G39-overview roster ambiguities were already fixed in the focused runs). |
| Frontend unit tests | — | **No runner configured.** Stated explicitly. | — |

## Verification 2026-10-21 — G37 service desk (HEAD `56cf76f` + uncommitted session work)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 (one stale-`DentalLab.Api` DLL lock hit and cleared first — environmental pattern) | Console only (re-runnable). |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 190/190 = **220/220**, exit 0 | Console only — no `.trx` configured. New: `SupportDeskTests` 3/3 (full lifecycle Open→Closed with measured response/resolution stamps + audit/case-history trail; validation/ownership/shipment-pairing/illegal-transition guards; search filters + permission gates + cross-org blind). Three test-authoring defects fixed en route (missing `EFCore` using; `CancelAsync` reason arg; `WaitAsync` reason-length only reachable in-progress) plus one wrong test filter (create-audit filed under `case` resource per `task.created` precedent). Product untouched except the intended feature. |
| DB migration | `dotnet ef migrations add M24_SupportTickets` + `dotnet ef database update` (Dev + Test connection strings) | `Done` all; `cases.SupportTickets` live in both DBs; additive only (table + 3 indexes, no FK per ADR-0008) | `src/DentalLab.Infrastructure/Persistence/Migrations/*M24_SupportTickets*` (+Designer, snapshot). |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 (one missing `ReasonDialog` import fixed en route) | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=796`, `I18N AUDIT: PASS`, exit 0; 778/796 used, 18 unused pre-existing keys (unchanged set) | Console only. New keys: desk/deskHint/tickets/newTicket/ticketTitle/ticketDescription/ticketCategory/ticketPriority/ticketStatus/ticketOwner/ticketDue/ticketAssign/ticketStart/ticketWait/ticketResume/ticketResolve/ticketResolution/ticketClose/ticketCancel/catRequest/catComplaint/catCorrection/catDeliveryFollowUp/ticketOpen/ticketInProgress/ticketWaiting/ticketResolved/ticketClosed/ticketCancelled/noTickets/responseTime/resolutionTime. One typo fixed en route (de `ticketWait` leading space). |
| E2E desk | `npx playwright test e2e/desk.spec.ts` (`frontend/`; both viewports) | **4/4** (2 tests ×2), zero pageerrors | `frontend/e2e/desk.spec.ts`. Covers UI create→assign→start→wait→resume→resolve→close with measured times, desk-page filter + reload persistence, 422/409/401/403/404 API guards. |
| E2E regression | `npx playwright test e2e/desk.spec.ts e2e/cases.spec.ts e2e/queue.spec.ts e2e/timeline.spec.ts e2e/notes.spec.ts e2e/delivery.spec.ts e2e/files.spec.ts e2e/preflight.spec.ts` (both viewports) | **26/26** | Same artifact location. Genuine interaction (G39 overview duplicates clinic names on the roster) hit `cases.spec` twice — both roster-scoped (test fixes, product correct). |
| Frontend unit tests | — | **No runner configured.** Stated explicitly; no unit-test success claimed. | — |

## Verification 2026-10-21 — G39 clinic onboarding (HEAD `56cf76f` + uncommitted G38/G44/G48/G39 work)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 (one stale-`DentalLab.Api` DLL lock hit and cleared first — environmental pattern) | Console only (re-runnable). |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 187/187 = **217/217**, exit 0 | Console only — no `.trx` configured. New: `OnboardingTests` 3/3 (name-only clinic 0/5 → stepwise completion from persisted records → 5/5 after real file on real case; files-step gating without assets.read; overview gap list; permission gates + cross-org blind + empty foreign overview). Two test-authoring defects fixed en route (non-generic `Need` overload shadowing; sync locals missing `await`) — product untouched. |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=764`, `I18N AUDIT: PASS`, exit 0; 746/764 used, 18 unused pre-existing keys (unchanged set) | Console only. New keys: onboarding/onboardingHint/onboardingOverview/onboardingOverviewHint/stepInfo/stepUsers/stepOrderMethod/stepFiles/stepSettings/onboardingComplete/onboardingIncomplete/missingContactName/missingContactReach/missingDentist/missingOrderMethod/missingCaseFile/missingAgreedSettings/missingPermission/noGaps. One honesty fix en route (`noGaps` added-then-unused → overview renders an explicit empty state instead of hiding). |
| E2E onboarding | `npx playwright test e2e/onboarding.spec.ts` (`frontend/`; both viewports) | **4/4** (2 tests ×2), zero pageerrors | `frontend/e2e/onboarding.spec.ts`. Covers roster create → 0/5 + overview gap, inline edit → 3/5, dentist add → 4/5, real case+upload via API → reload-persistent 5/5 complete, 401 anonymous, 404/403 cross-org. Two real product defects fixed en route: overview and checklist went stale after create/dentist-add (independent fetches) → refresh signal + remount key. |
| E2E regression | `npx playwright test e2e/onboarding.spec.ts e2e/crm.spec.ts e2e/intelligence.spec.ts` (both viewports) | **14/14** | Same artifact location. One genuine interaction: the overview strip duplicates clinic names on the roster page → `crm.spec` roster-scoped (test fix, product correct). |
| Frontend unit tests | — | **No runner configured.** Stated explicitly; no unit-test success claimed. | — |
| DB migration | — | **No migration.** G39 derives progress from existing clinic/dentist/case/asset rows (B aspect verified as no-change-required). | — |

## Reassessment 2026-10-21 — G44 vs P2728 and G48 operational honesty (no code changes)

- **G44:** mapped every P2728 clause to the implementation (see PHASE_STATUS G44 note). CSV-only + catalog-only stand with recorded justification; O stays NOT_STARTED.
- **G48:** re-verified without rebuilding — health reads `DatabaseFacade` + live per-org counts + `DigitalAsset` sums + assembly/config (no invented dependencies); tenant scoping + `audit.read` gate proven by `OpsTests`; serialized payload proven secret-free; backup stays `unverified`/mechanism `none` (509 NOT_STARTED). No doc inflation: OPERATIONAL_READINESS unchanged for G48.

## Full gate 2026-10-21 — post-G48 integration checkpoint (HEAD `56cf76f` + uncommitted G38/G44/G48 work + preflight test fix)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Full E2E | `npx playwright test --reporter=line` (`frontend/`; desktop-1280 + mobile-390) | **212 passed, 0 failed, 8 skipped (pre-existing skips), 7.3 min, zero pageerrors** — after a test-side fix below | `frontend/test-results/` + `frontend/playwright-report/` (git-ignored, uncommitted). First full-suite run since before G10; validates G10/G24/G38/G44/G48 together. |
| Genuine cross-test interaction found and fixed | `e2e/preflight.spec.ts` `arch.stl` exact-text match | Strict-mode violation (2 elements): G10 attach dropdown lists case files, so the uploaded `arch.stl` matches both the Files row and the note-form `<option>` — same interaction class as the earlier `files.spec` fix. Scoped to the Files section (test fix, product correct); re-ran 2/2 green. | `frontend/e2e/preflight.spec.ts` (filesSection locator, same pattern as `files.spec.ts`). |
| Frontend unit tests | — | **No runner configured.** Stated explicitly. | — |

## Verification 2026-10-21 — G48 reliability center (HEAD `56cf76f` + uncommitted G38/G44/G48 work)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 (one stale-`DentalLab.Api` DLL lock hit and cleared first — environmental pattern) | Console only (re-runnable). |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 184/184 = **214/214**, exit 0 | Console only — no `.trx` configured. New: `OpsTests` 2/2 (live migration state non-empty-applied/empty-pending, live outbox depth >0 after org creation, zero dead-letters/jobs/failures/storage on fresh org, version non-empty, serialized payload has no connection-string/signing-key/password, backup always unverified-mechanism-none with 509 path; audit.read gate + tenant isolation). One test-authoring defect fixed en route (fresh org legitimately has pending outbox rows — assertion corrected, product untouched). One design defect fixed en route (`IHostEnvironment` unresolvable in test host — store now reads environment from config with Production default). |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=745`, `I18N AUDIT: PASS`, exit 0; 727/745 used, 18 unused pre-existing keys (unchanged set) | Console only. New keys: ops/opsHint/opsOverall/opsDatabase/opsConnected/opsPending/opsQueues/opsOutboxPending/opsOutboxDead/opsJobsQueued/opsJobsDead/opsStorage/opsVersion/opsWindowsService/opsFrontend/opsBackup/opsFailures/noFailures. |
| E2E ops | `npx playwright test e2e/ops.spec.ts` (`frontend/`; both viewports) | **4/4** (2 tests ×2), zero pageerrors | `frontend/e2e/ops.spec.ts`; local run outputs under `frontend/test-results/` (git-ignored, uncommitted). Covers live sections, backup-unverified honesty text, 200 with backup.unverified via API, 401 anonymous, 403 cross-org. One test-side locator defect fixed en route (mobile `getByText('Queues')` matched a hidden node — section headings via `getByRole`, product correct). |
| E2E regression | `npx playwright test e2e/ops.spec.ts e2e/import.spec.ts e2e/intelligence.spec.ts e2e/crm.spec.ts e2e/shell.spec.ts e2e/workspace.spec.ts` (both viewports) | **60/60** | Same artifact location. Nav gains `ops` under organization — shell/workspace green. |
| Frontend unit tests | — | **No runner configured.** Stated explicitly; no unit-test success claimed. | — |
| DB migration | — | **No migration.** G48 is a read-only aggregation over existing tables plus `DatabaseFacade` migration-state reads (B aspect verified as no-change-required). | — |

## Verification 2026-10-21 — G44 catalog import (HEAD `56cf76f` + uncommitted G38/G44 work)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 | Console only (re-runnable). |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 182/182 = **212/212**, exit 0 | Console only — no `.trx` configured. New: `ImportTests` 3/3 (preview-without-persistence + execute outcomes + idempotent replay + safe re-upload; bad-file/mapping/boundary rejections with zero persistence; tenant isolation + permission gates + audit). |
| DB migration | `dotnet ef migrations add M23_ImportJobs` + `dotnet ef database update` (Dev + Test connection strings) | `Done` all; `import.ImportJobs` live in both DBs; additive only, file bytes never stored | `src/DentalLab.Infrastructure/Persistence/Migrations/*M23_ImportJobs*` (+Designer, snapshot). |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=727`, `I18N AUDIT: PASS`, exit 0; 709/727 used, 18 unused pre-existing keys (unchanged set) | Console only. New keys: imports/importHint/uploadCsv/templateCsv/mapping/preview/executeImport/importLimits/noImports. |
| E2E import | `npx playwright test e2e/import.spec.ts e2e/crm.spec.ts` (`frontend/`; both viewports) | **10/10** (import 2×2 + crm 3×2), zero pageerrors | `frontend/e2e/import.spec.ts`; local run outputs under `frontend/test-results/` (git-ignored, uncommitted). Covers upload→mapping→preview counts, preview non-persistence via API, confirmed execute with row outcomes, reload-persistent summary via reopen, xlsx/extension/mapping rejections, cross-org blind 404s. One real defect fixed en route: minimal APIs do not bind scalar multipart fields alongside IFormFile — mapping read explicitly from the form (probe spec used for diagnosis, then deleted). One test-side fix: reload needs job reopen (persisted-job UX, product correct). |
| Frontend unit tests | — | **No runner configured.** Stated explicitly; no unit-test success claimed. | — |

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 | Console only (re-runnable). One real namespace error fixed en route (`Crm.` prefix resolving to `DentalLab.Api.Crm` instead of `DentalLab.Application.Crm` — unqualified name used, matching `CrmService` precedent). |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 179/179 = **209/209**, exit 0 | Console only — no `.trx` configured. New: `M05CrmCatalogTests.Clinic_Intelligence_Aggregates_Real_Records_With_Permission_Gates` (4/2/2 cases, 1/1/1 deliveries, 2/3.5/1 feedback, 100/100 USD balances, 4 warnings, recent lists, truncation false; no-cases.read forbidden; missing shipping/finance sections gated; cross-org blind). Two test-authoring defects fixed en route (void-`Ok` shadowing, overload resolution) — product code untouched. |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=718`, `I18N AUDIT: PASS`, exit 0; 700/718 used, 18 unused pre-existing keys (unchanged set) | Console only. New keys: intelligence/intelligenceHint/completedCases/onTimeCount/failedCount/outForDeliveryCount/feedbackCount/unhappyCount/recentCases/recentFeedback/warningsTitle/noWarnings. Four speculative keys added then removed unwired (asOf/avgScore/deliveredCount/returnedCount) — dictionary kept honest. |
| E2E intelligence | `npx playwright test e2e/intelligence.spec.ts e2e/crm.spec.ts` (`frontend/`; both viewports) | **10/10** (intelligence 2×2 + crm 3×2), zero pageerrors | `frontend/e2e/intelligence.spec.ts`; local run outputs under `frontend/test-results/` (git-ignored, uncommitted). Covers aggregated figures, warning labels, drill-down to case list, CSV-less view (no export claimed), cross-org 404. |
| Frontend unit tests | — | **No runner configured.** Stated explicitly; no unit-test success claimed. | — |
| DB migration | — | **No migration.** G38 is a read-only aggregation over existing tables (B aspect verified as no-change-required). | — |

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 | Console only (re-runnable). One stale-`DentalLab.Api` DLL lock hit and cleared first (environmental pattern). |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 178/178 = **208/208**, exit 0 | Console only — no `.trx` configured. New: `FinanceTests.Cash_Forecast_Buckets_Overdue_Collected_And_Guards` (130/70/100/100/270 figures, bucket + overdue drill-down, draft/paid/undated exclusions, clinic filter, inverted/oversized window validation, unknown-clinic + cross-org blind 404s, permission gate). |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=706`, `I18N AUDIT: PASS`, exit 0; 688/706 used, 18 unused pre-existing keys (unchanged set) | Console only; dictionary `frontend/src/i18n/strings.ts`. New keys: finance/forecast/forecastHint/forecastLimits/collectedInPeriod/expectedInPeriod/overdueOutstanding/outstandingTotal/undatedOutstanding/weekStarting/periodFrom/periodTo/allClinics. |
| E2E forecast | `npx playwright test e2e/forecast.spec.ts e2e/finance.spec.ts` (`frontend/`; both viewports) | **10/10** (forecast 2×2 + finance 3×2), zero pageerrors | `frontend/e2e/forecast.spec.ts`; local run outputs under `frontend/test-results/` (git-ignored, uncommitted). Covers bucket drill-down to real invoice, overdue clinic link, CSV download filename, clinic filter, 422 windows, cross-org 403/empty-blind. |
| Frontend unit tests | — | **No runner configured.** Stated explicitly; no unit-test success claimed. | — |
| DB migration | — | **No migration.** G24 is a read-only aggregation over M16 billing tables (B aspect verified as no-change-required). | — |

## Verification 2026-10-21 — G10 timeline slice (HEAD `15c0715` + uncommitted G10 work)

| Gate | Exact command (workdir) | Real result | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 | Console only (re-runnable). One stale-`DentalLab.Api` DLL lock hit and cleared first (environmental, documented pattern). |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 177/177 = **207/207**, exit 0 | Console only — no `.trx` configured. New: `DentalChartTests.Timeline_Kinds_Replies_And_Attachments` (kinds incl. default Message, bad-kind 422-class validation, same-case threading + cross-case/ghost blind 404s, linked-file refs + unlinked-asset validation + ghost-asset 404, list order/count). Pre-existing `Notes_Append_List_Validate_And_Isolate` unbroken (backward compat). |
| DB migration | `dotnet ef migrations add M22_CaseNoteTimeline` + `dotnet ef database update` (Dev connection string) | `Done` both; `20261021130522_M22_CaseNoteTimeline` present in Dev `__EFMigrationsHistory`; additive columns `Kind` (default `Message`), `ReplyToNoteId`, `AttachmentAssetId` on `cases.CaseNotes` | `src/DentalLab.Infrastructure/Persistence/Migrations/20261021130522_M22_CaseNoteTimeline.cs` (+Designer, snapshot). Test DB migrates via test setup (suite green). |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `fa=en=ar=de=693`, `I18N AUDIT: PASS`, exit 0; 675/693 used, 18 unused pre-existing keys (unchanged set) | Console only; dictionary `frontend/src/i18n/strings.ts`. New keys: noteKind/kindMessage/kindDecision/kindApproval/reply/replyTo/noAttachment (existing `attachFile` reused — duplicate-key defect caught by tsc and fixed). |
| E2E timeline | `npx playwright test e2e/timeline.spec.ts` (`frontend/`; both viewports) | **4/4** (2 tests × desktop-1280 + mobile-390), zero pageerrors | `frontend/e2e/timeline.spec.ts`; local run outputs under `frontend/test-results/` (git-ignored, uncommitted). Covers Decision post + kind pill, reply thread + snippet, real PNG upload + attach-dropdown reference, reload persistence, 422 bad kind, cross-case reply 404, cross-org blind 404s. Three test-side locator defects fixed en route (hidden `<option>` exact-text match, `Attach a file` label wording, post-reload duplicate-text strictness) — product code was correct in all three cases. |
| E2E regression | `npx playwright test e2e/files.spec.ts e2e/cases.spec.ts e2e/timeline.spec.ts` (both viewports) | **10/10** | Same artifact location. One genuine cross-test interaction found and fixed: G10 attach dropdown lists case files, so `files.spec` page-wide `intraoral.png` exact-text match became ambiguous → section-scoped to Files (test fix, product correct). |
| Frontend unit tests | — | **No runner configured.** Stated explicitly; no unit-test success claimed. | — |

## Verification 2026-10-21 (inventory response; docs-only changes since full gate, no code touched)
| Gate | Exact command (workdir) | Real result (this response unless noted) | Reviewable artifact |
|---|---|---|---|
| Build | `dotnet build DentalLab.slnx -v q --nologo` (`Dental Lab Management/`) | `0 Warning(s), 0 Error(s)`, exit 0 | Console only — no log file saved in repo (re-runnable). DLL-lock flakes (stale `DentalLab.Api` process) are environmental; stop process, rebuild. |
| Backend | `dotnet test DentalLab.slnx --no-build` (same workdir) | Unit 26/26 + Arch 4/4 + Integration 176/176 = **206/206**, exit 0 | Console only — no `.trx` configured, no artifact in repo (re-runnable). Covers ShipmentTests 6/6, ExceptionTests 3/3, ProcurementTests 4/4, FinanceTests incl. statement fact, InventoryTests incl. lot fact, ProductionTests incl. quality fact, FeedbackTests 1/1. |
| Frontend typecheck | `npx tsc --noEmit` (`frontend/`) | clean, exit 0 | Console only. |
| i18n audit | `node scripts/check-i18n.mjs` (repo root) | `keys per language: fa=en=ar=de=686`, `I18N AUDIT: PASS`, exit 0; 668/686 used, 18 unused pre-existing keys listed (not yet wired — no fake wiring) | Console only; dictionary `frontend/src/i18n/strings.ts`. |
| E2E full suite | `npx playwright test` (`frontend/`; desktop-1280 + mobile-390) | **192/192, 6.6 min, zero pageerrors — last full run this session (G15+G40 gate), NOT re-run in this response.** No code changed since (only `docs/execution/` docs added), so the result still represents the tree. No fresh E2E is claimed here. | Local-only: `C:\Users\sydev01\AppData\Local\Temp\1\full4.log` + converted `full48.txt` (both outside repo, uncommitted, machine-local); in-repo run outputs `frontend/playwright-report/` + `frontend/test-results/.last-run.json` (uncommitted). |
| Frontend unit tests | — | **No runner configured** (no vitest/jest). Stated explicitly; frontend is verified via tsc + i18n audit + Playwright E2E only. No unit-test success claimed. |

Independent phases 509/510 (separate from group counts; no evidence invented):
- **509 backup/restore: NOT_STARTED.** No backup procedure, no restore drill, no RPO/RTO record, no artifact. Nothing to attach; nothing claimed.
- **510 release package: IN_PROGRESS.** Release docs exist; no checksum/version-manifest artifact, no install/upgrade guide artifact yet. Nothing attached; not claimed VERIFIED.
- 508 `IMPLEMENTED_NOT_VERIFIED` (service install path needs admin; no upgrade procedure) — same honesty rule applies.

## Baseline (session start, re-verified)
- `dotnet build DentalLab.slnx` → 0 warnings, 0 errors (after stopping the stale
  API process that locked DLLs; lock is environmental, not a code defect).
- `dotnet test DentalLab.slnx --no-build` → 26 + 4 + 159 = **189/189**.
- HEAD `cc80fc4`, tree clean, no remote. Test DB `DentalLabOs_Test` at M17
  (additive history intact). Frontend `tsc` + E2E re-verified per milestone below.

## Milestone evidence (appended as work lands)
- G15 quality stats: ProductionTests quality fact · exceptions.spec quality test
  ×2 (100% fail rate + defect + case link) · i18n 681×4 PASS · backend 205/205.
- G40 feedback: FeedbackTests 1/1 · exceptions.spec feedback test ×2
  (2★ submit + unhappy-customers flag) · M21 applied Dev+Test · i18n 686×4 PASS.
- FULL GATE 2026-10-21 (G15+G40): backend 26+4+176=206/206 · E2E 192/192 both
  viewports (6.6m, zero pageerrors) · tsc clean · i18n 686×4 PASS · build 0/0.
  G01/G05/G15/G23/G26/G27/G36/G40 marked VERIFIED (10/10 aspects each).
- G27 procurement slice: backend ProcurementTests 4/4 · `e2e/procurement.spec.ts`
  2/2 ×2 (incl. no-double-count balance proof) · M19 applied Dev+Test
  (stale-M19 Test-DB reset documented) · caught real defects en route
  (unflushed-txn evaluation, 17-char status vs 16-char column).
- G23 statements: FinanceTests statement fact · finance.spec statement+CSV test
  ×2 (240/100/140 figures + download filename) · i18n 671×4 PASS.
- G26 traceability: InventoryTests lot fact · inventory.spec lot journey ×2
  (ghost-lot rejection, -25 inheritance, case-linked recall) · M20 applied
  Dev+Test · opKey/idempotencyKey defect fixed (7 sites) · i18n 671×4 PASS.
- FULL GATE 2026-10-21 (G27): backend 26+4+172=202/202 · E2E 184/184 both
  viewports (6.0m, zero pageerrors) · tsc clean · i18n 667×4 PASS · build 0/0.
  G01/G05/G27/G36 marked VERIFIED (10/10 aspects each).
- G36 delivery slice: backend 195/195 (ShipmentTests 6/6) · `e2e/delivery.spec.ts`
  3/3 ×2 viewports · M18 applied to Dev DB (12 prior + dispatch) · problem+json
  preserved through hosted fallback (verified pattern, Track D).
- G05/G01 attention: ExceptionTests 3/3 · `e2e/exceptions.spec.ts` 2/2 ×2 ·
  dashboard.spec 3/3 ×2 unbroken.
- Flake root-caused (not re-run-to-green): delivery 'Ready' assertion matched
  dialog title+button+row (3 elements, timing-dependent) → status Pills +
  `{ exact: true }` locators; 16/16 twice after fix.
- Standing: full E2E 170/170 (both viewports), i18n audit 644×4 PASS,
  pwa.spec 8/8 vs preview (verified last session; re-run at release gate).
- 2026-10-24 3D showcase replacement (real anatomy, licensed asset): BodyParts3D
  dentition (Wikimedia Commons, DBCLS, CC-BY-SA-2.1-jp, attribution rendered +
  ATTRIBUTION.md). 28 scan-derived shells (FDI 11-17/21-27/31-37/41-47, no wisdom
  teeth), 39,728 tris; triangles byte-identical to published file, reordered by
  tooth. Mapping verified offline: 14 upper / 14 lower via z-profile taper,
  angular arch order, midline split, mirror-FDI consistency OK; 2 degenerate
  shells (<50 tris) excluded as noise. Runtime: per-tooth meshes, welded smooth
  normals (positions untouched), upper/lower/both toggles, bounds-driven camera
  with portrait-aspect compensation, full disposal, fetch-failure fallback.
  Supersedes prior procedural generators (removed from active path).
- 2026-10-24 PLY case-attachment support (minimal backend change, tested):
  model/ply allowlisted + SniffPly structural validation (magic/format/vertex/
  end_header) + .ply key/type mapping. Closes proven gap: preflight copy and
  Studio registry advertised PLY while server could never accept it.
  New test Ply_Upload_Is_Sniffed_Not_Extension_Trusted (spoofed PNG + text
  rejected, minimal ASCII PLY accepted+typed). Frontend: .ply declared type +
  upload accept filter. Backend 224 integration (incl. new PLY test) + 30 unit
  + 4 arch = 258/258 (HEAD commit recorded 257/257 before the +1).
- 2026-10-24 re-verification after above: tsc 0 errors, vite build ok,
  landing.spec 18/18 desktop-1280 + showcase/journey/mobile-390 solo-green
  (two combined runs hit Playwright trace-teardown ENOENT flakes; each red
  test passed solo on identical code), zero console pageerrors, i18n audit
  1011/1011 x4 PASS (was 1007; +4 keys jawBoth/jawUpper/jawLower/sampleCredit,
  used 947->953), roadmap VALID 5000 phases.
- Stale-doc flag: snapshot-era claim "PLY is local-preview only" (master
  prompt 2.6) is SUPERSEDED by the verified backend support above. Journey
  marker curve now derives from the real upper arch (14 pts).
- 2026-10-24 landing modernization (section 2 demo board + FAQ, E-UX-01, no phase
  flip, no new keys): CasePreview rebuilt as premium card (midnight status bar,
  cyan demo badge, pulsing live dot, gradient tooth chips, stat tiles, file row
  with icon, railed timeline, dark glowing studio viewport with glass chips);
  FAQ rebuilt as animated cards (grid-rows expand, motion-safe, plus-to-close
  rotation, open teal highlight). All e2e-critical texts/attributes preserved
  (Demo preview, Case C-2026-0142 exact, aria-expanded/controls, hidden-state).
  Gates: tsc 0, vite build ok, landing.spec 19/19 desktop-1280 (incl. new
  fallback test), screenshots desktop/mobile inspected, no overflow.
  NOTE: full-E2E background gate launched before this slice now also covers
  HMR-changed landing code; its landing-spec portion is SUPERSEDED by the
  post-change 19/19 above — non-landing results remain valid baseline.
- 2026-10-24 FULL E2E GATE (post 3D+PLY+landing-modernization tree): 280 passed +
  8 skipped + 8 teardown-flakes in 16.3m, zero console pageerrors. All 8 reds
  are Playwright trace-teardown ENOENT (browserContext.close, artifacts dir),
  NOT product assertions: auth session-persist, cases intake-validation, design
  pin, equipment registry, import replay, landing hero-reduced-motion,
  delivery Journey D, files upload/tenant-isolation - each re-ran solo GREEN
  on identical code. Effective 288/288. files.spec green = CaseDetail .ply
  accept/declared-type change is safe. Landing scope additionally verified
  post-change 19/19 desktop (incl. modernized demo+FAQ).
- 2026-10-24 landing sample-dentition verification (this session, no backend
  changes): vendored bytes numerically validated (binary STL 39,728 tris,
  mapping covers exactly all ranges; upper centroid y +10.4 vs lower -10.4;
  11(-4.2)/21(+4.4); lower labels 3x<->4x swapped after proving a mirror bug,
  now 31(-2.6)/41(+2.5); midline gaps 8.5/5.1; spread 50.4; asymmetry 0.71mm).
  Browser: iso/front/top/left/right/upper/lower/close-up inspected desktop +
  mobile + fa RTL + reduced-motion; selection pills 11/33/37/44/47 sampled,
  Esc clears, wire toggles, jaw isolate refits, asset-failure shows fallback
  with zero canvas (new E2E). landing.spec + studio.spec 39/40 (1 font-load
  flake, green solo), workspace 20/20, tsc clean, vite build clean, i18n
  1011x4 PASS (no new keys). Full gate 298 = 289 passed + 8 skips + 1
  delivery-Journey-D load flake (waitForURL 60s desktop-only, mobile green,
  3/3 green solo). Effective 290/290. Full-suite count wobbled 286 in one run
  (concurrent worktree edits during collection); clean re-run reconciles 298.
- 2026-10-24 full E2E gate (other worker's run, 298 tests): 289 passed + 8
  skipped + 1 flake in 11.6m, zero console pageerrors. Single failure =
  mobile onboarding login waitForURL timeout; re-ran solo green in 3.3s
  (environmental, not a regression; my Landing edits mid-run noted as HMR
  confound for landing specs, separately re-verified post-change).
- 2026-10-24 slices A-D (post-gate, verified): (A) ModelViewport theme sync
  via useTheme resolved + --bg re-read, no remount (temp spec: dark/light
  screenshots differ, stats intact); (B) calibrationHint key x4 locales +
  pending-box guidance, i18n 1012x4 PASS; (C) text-start/end logical props in
  Studio; (D) PLY vertex colors render: uchar colors normalized to fresh
  Float32 attribute (in-place mutation proven ineffective in browser path) +
  vertexColors:true with white base; verified by RGB-triangle screenshot
  (red/green/blue corners, smooth gradients). studio.spec 2/2 desktop +
  2/2 mobile-390 post-change. tsc 0, vite build ok.
- 2026-10-25 landing marketing batch (master prompt): 7 docs under
  docs/marketing/ (claims registry with 30+ rated claims, research log,
  positioning, copy inventory, conversion funnel, 3D art direction, content
  decisions). Code: SeoHead (title/meta/OG/JSON-LD SoftwareApplication w/o
  offers-ratings + FAQPage verbatim, no new keys), SectionMotif CSS-3D system
  (layers/orbit/stack/grid, aria-hidden, static under reduced-motion) in 7
  sections, PLY claim corrections (intNote/faq2A/sc3Body/j4Body x4 locales +
  integrations row Available; intImport key removed), robots.txt, og-cover.png
  (real 1200x630 hero capture), new metadata e2e test.
  Gates: tsc 0, vite build ok, i18n 1011x4 PASS, landing.spec 20/20 desktop +
  20/20 mobile-390, screenshots EN/FA-RTL/DE/mobile inspected, zero console
  errors. Known: Google dev docs 403 to fetcher (limitation recorded, no
  citation); no absolute canonical/OG domain (documented); no sitemap (single
  public route); no hreflang (no locale URLs).
- 2026-10-24 corrective UX pass (workflow-first): WORKFLOW_MATRIX.md
  (personas x journeys with code/test evidence; clinic-login verdict: dentist
  = CRM record, no login identity, no clinic-scoped membership; G06 stays
  NOT_STARTED), R-05 vendor verdict (3Shape Dental System / exocad DentalCAD /
  Medit Link official pages: CAD = indications + articulator + model builder +
  manufacturing export + licensed seats; web viewers = view/comment/share;
  Studio = review-only, recorded), CTA/anchor audit test added to landing.spec
  (all hrefs resolve, no dead links), claim registry + inventory unchanged
  (305/108/30/36/30/1 reconciled earlier).
  Gates: tsc 0, vite build ok, i18n 1011x4 PASS (calibrationHint x4 added, dead
  intImport x4 removed after the PLY row fix; audit green), landing.spec
  21/21 desktop (incl. new metadata + CTA tests), zero console pageerrors.
- 2026-10-24 corrective batch (workflow-first, no cosmetics-only): WORKFLOW_MATRIX.md
  (personas x journeys with evidence; dentist=CRM record, no clinic login;
  G06 stays NOT_STARTED; Studio=review-only verdict with vendor evidence);
  R-05 vendor research (3Shape Dental System / exocad / Medit Link official
  pages); CTA/anchor audit test added to landing.spec (all hrefs resolve,
  no dead links); Studio toolbar grouped (Camera views / Display & measure)
  with native tooltips, duplicate fit button removed; empty state now shows
  registry-driven formats (STL - OBJ - PLY); empty-state contrast defect fixed
  (was dark-on-dark unreadable; computed-color proof: title #fff, body 70%).
  Gates: tsc 0, vite build ok, i18n 1013x4 PASS, landing.spec 21/21 desktop +
  21/21 mobile-390, studio.spec 2/2 both viewports, zero console pageerrors.
- 2026-10-24 critical rework batch 1 (forensic + vertical slice): WORKFLOW_MATRIX.md
  (personas x journeys; dentist=CRM-only, no clinic login, G06 stays NOT_STARTED;
  Studio=review-only verdict with 3Shape/exocad/Medit vendor evidence);
  Studio properties panel now surfaces real asset metadata (v-badge, upload
  date via formatDateTime, v1->v2 supersede link from existing AssetDetails;
  no backend change); grouped toolbar with native tooltips (duplicate fit
  button removed); empty-state formats line from FORMATS registry; empty-state
  contrast defect fixed (was dark-on-dark; computed-color proof title #fff).
  CTA/anchor audit test added (all hrefs resolve, no dead links).
  Gates: tsc 0, vite build ok, i18n 1011x4 PASS, landing.spec 21/21 desktop,
  studio.spec 3/3 desktop + 3/3 mobile-390 (incl. new version-chain test),
  zero console pageerrors. Screenshots inspected: versions panel, RGB PLY,
  toolbar, empty state (desktop + mobile).
- 2026-10-26 corrective batch 2 (forensic-first, no cosmetics-only): journey
  section rebuilt as operational workspace (sticky step rail, taller stage,
  expand-viewer overlay with Esc + focus return + scroll lock, reduced
  tour-mode control row iso/front/left/right/top + fit; jaw toggles +
  wireframe stay in the full Studio showcase); Studio clip/section tool
  (real three.js clipping plane, position slider, visual-only disclaimer,
  case-switch cleanup, survives geometry swaps); grouped Studio toolbar +
  tooltips; empty-state formats line; empty-state contrast fix (computed-color
  proof); committed version-chain + section-view tests in studio.spec.ts;
  CTA/anchor audit test in landing.spec.ts.
  Gates: tsc 0, vite build ok, i18n 1018x4 PASS, landing 21/21 desktop,
  studio 4/4 desktop + 4/4 mobile-390, zero console pageerrors. Screenshots:
  journey desktop/expanded/mobile, section clip on/off, toolbar, RTL.
  Regression scare root-caused: my own PowerShell Set-Content round-trip
  corrupted studio.spec.ts encoding (proven by byte dump); restored pristine
  from git (only my changes were in it) and re-applied via UTF-8-safe edit
  tool. No product regression.

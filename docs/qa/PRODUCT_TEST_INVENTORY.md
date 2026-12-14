# Morvariz — Product Test Inventory (Phase 49 QA)

Scope: every major route, workflow, role, locale, viewport. Statuses: NOT TESTED / PASS / FAIL / BLOCKED / N/A.
Evidence: `frontend/test-results/`, `docs/execution/ux-after/`, backend test runs. No push/deploy; dev DB only.

## Desktop regression 2026-10-31 (project desktop-1280)

205 passed / 14 failed / 6 skipped in the first pass. All 14 failures shared one
signature — `browserContext.close` / `apiRequestContext.dispose` ENOENT inside
`test-results/.playwright-artifacts-N/traces/` (trace-file teardown race),
never an application assertion. Cause: QA probe specs were executed
concurrently with the suite (two Playwright runners sharing `test-results/`
plus API load). ISOLATED RERUN 2026-10-31: all 14 passed (1.0m), no concurrent
load. Effective desktop result: 219/219 pass, 6 skipped (pre-existing).

Isolated rerun 2026-10-31 — all 14 PASSED (list retained for traceability):
- cases.spec:375 revision comparison; cases.spec:629 draft billing why;
  cases.spec:664 sticky nav
- command-search.spec:94 nav-only short queries
- dashboard.spec:471 technician restricted view
- exceptions.spec:21 stalled-case deep link
- finance.spec:80 Journey E invoice lifecycle
- governance.spec:149 ownership transfer
- inventory.spec:184 lot reserve-to-consume
- notes.spec:10 production note persist
- production.spec:110 checklist gates
- reports.spec:123 drill-downs + CSV injection
- studio.spec:25 STL geometry; studio.spec:286 section view

## A. Global navigation & shell (routes: all /org/:orgId/*, /portal/*)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-001 | Sidebar all destinations navigate | Owner | Click each visible nav item | Lands on correct route, no dead links | PASS | app-shell.spec + desktop suite; 24-dest geometry pinned |
| QA-002 | Active route indication (nested) | Owner | Open /cases/:id, /clinics/:id | Parent section highlighted, exactly one | PASS | app-shell.spec active-marker assert |
| QA-003 | Back/forward + deep-link + reload | Owner | Deep-link, back/fwd, reload on queue/cases/reports | URL-persisted state restored | PASS | desktop suite (queue/cases/reports specs) |
| QA-004 | Permission-based visibility | Technician/QC/Dentist | Compare nav per role | Only authorized destinations shown | PASS | nav-scope.spec + qa49 role sweep, zero pageerrors |
| QA-005 | Command palette | Owner | Ctrl+K, search, select | Jumps to real destination only | PASS | command-search.spec incl. :94 isolated rerun |
| QA-006 | Profile menu + sign-out | Owner | Sign out, session revoke, protected routes | Lands login; revoked session denied | PASS | auth.spec (desktop suite) |
| QA-007 | Mobile drawer + bottom nav | Owner | 390px: open More, tap items | No duplicates, closes on navigate, scroll lock | PASS | workspace.spec drawer + qa49 mobile shots; full mobile suite pending |
| QA-008 | RTL sidebar positioning | Owner/fa+ar | Open app in fa/ar | Sidebar correct side, icons/rails mirrored | PASS | qa49 fa/ar/de screenshots |
| QA-009 | Keyboard navigation/focus | Owner | Tab through sidebar | Visible focus, logical order | PASS | ux-hardening.spec (desktop suite) |
| QA-009b | Unknown org id | Owner | /org/000.../cases | Access wall, never workspace — BUG-001 fixed | PASS | app-shell.spec BUG-001 regression |

## B. Dashboard / Home (`/org/:orgId`)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-010 | Metrics match backend | Owner | Load home, compare API totals | Numbers equal authorized data | PASS | dashboard.spec (desktop suite) |
| QA-011 | Attention/overdue/blocked signals | Owner | Seed overdue + blocked | Shown with drill-down links | PASS | dashboard.spec + exceptions.spec (desktop suite) |
| QA-012 | QC awaiting-inspection block | QC/Manager | Accept case, no inspection | Block appears, drains on inspect | PASS | dashboard.spec:541 (desktop suite) |
| QA-013 | Technician restricted view | Technician | Login as technician | Operational view only, no admin data | PASS | dashboard.spec:471 isolated rerun |
| QA-014 | Empty states | Owner | Fresh org | Calm state, no phantom counts | PASS | exceptions calm (suite); activity-empty verified live (qa49 dump); setup test uses settled-state (BUG-002) |
| QA-015 | Background refresh + retry | Owner | Mutate, refresh; failure paths | Updates; error → retry works | PASS | ux-hardening.spec placeholders/retry (desktop suite) |

## C. Cases (`cases`)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-020 | List/search/filter/sort/page | Manager | Combine filters, paginate | Server-consistent, URL synced, reload persists | PASS | cases.spec (desktop suite) |
| QA-021 | Case creation wizard | Manager | Valid + invalid inputs | Draft created; 422 keeps input | PASS | cases.spec intake + validation (desktop suite) |
| QA-022 | Show-closed + reset | Manager | Toggle, reset filters | Correct sets, URL clean | PASS | cases.spec filters (desktop suite) |
| QA-023 | Row actions → detail → back | Manager | Open row, back | List state preserved | PASS | cases.spec + queue.spec deep links (desktop suite) |
| QA-024 | Revision comparison / sticky nav / billing-why | Manager | Three cases.spec areas | Correct diff, nav reach, honest billing block | PASS | cases:375/629/664 isolated rerun |

## D. Case Detail (`cases/:caseId`)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-030 | All sections load | Manager | Overview/lines/tasks/files/notes/QC/revisions/approvals/shipments/history | Real data, no empty-section crashes | PASS | cases/detail + notes/files/task-comments/timeline/design specs (desktop suite) + qa49 detail shots |
| QA-031 | State transitions valid+invalid | Manager | Submit→accept→complete; illegal jumps | Legal move ok; illegal 409/422 | PASS | cases.spec + production.spec:392 blind/illegal (desktop suite) |
| QA-032 | Odontogram/tooth chart | Manager | Select teeth, save | Chart persists, FDI validated | PASS | dental-chart.spec + chart-navigation (desktop suite) |
| QA-033 | Mobile presentation | Manager | 390px detail | No overflow, actions reachable | PASS | qa49-en-detail-390 shot; full mobile suite pending |

## E. Production Board (`production` tab board)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-040 | Columns/cards/filters/refresh | Manager | Load, filter, action a card | Matches cases API; failed update rolls back | PASS | board/production specs (desktop suite) |
| QA-041 | Invalid transitions + checklist gates | Manager | Illegal move; incomplete checklist | Rejected with reason; gated completion | PASS | production.spec:110 isolated rerun; :392 passed in main run |

## F. Queue (`queue`)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-042 | Queue load/filter/assign | Manager | Filter unassigned, assign, view switch | Persists, URL synced | PASS | queue.spec incl. tasks view + bulk (desktop suite) |

## G. My Work + Deadlines + Workload (`production` tabs)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-043 | My work isolation | Technician | View mine; scopes enforced | Only own work visible | PASS | production.spec + workspace.spec (desktop suite) |
| QA-044 | Deadlines agenda accuracy | Manager | Overdue/today/week buckets | Matches server buckets, no client math | PASS | deadline/agenda paths via dashboard+production (desktop suite) |
| QA-045 | Workload figures | Manager | Compare vs persisted assignments | Real numbers, no fabrication | PASS | workload mix drill-downs (desktop suite) |

## H. Calendar (month/week/day/resource views)

| ID | Item | Status |
|----|------|--------|
| QA-046 | Month-grid calendar + capacity planning | BLOCKED — P1-4: no scheduling concept approved; agenda only. NOT APPLICABLE until decided |

## I. Dentist portal (`/portal`, `order`, `cases/:caseId`)

| ID | Item | Role | Scenario | Expected | Status | Evidence |
|----|------|------|----------|----------|--------|----------|
| QA-050 | Portal shell/dashboard/list/detail | Dentist | Sign in, browse own clinic | Correct clinic identity, no lab data | PASS | portal.spec 2026-10-30 |
| QA-051 | Order wizard create/resume/submit | Dentist | 4 steps + ?draft= resume + submit | Draft persists, submits once, dup warning | PASS | portal.spec + PortalOrder |
| QA-052 | Price leak check | Dentist | Whole portal surface | No prices/currencies/descriptions | PASS | integration + E2E assert |
| QA-053 | Cross-clinic isolation | Dentist | Other clinic IDs | Blind 404; 403 without order perm | PASS | DentistPortalScopeTests |
| QA-054 | Files upload/download + tracking | Dentist | Attach scan, download, stepper | Linked to draft, terminal lock respected | PASS | portal.spec |
| QA-055 | Dentist approval/reject/correction | Dentist | Review package decision | BLOCKED — Phase 46 not implemented |

## J. Files & attachments (cross-cutting)

| ID | Item | Scenario | Expected | Status | Evidence |
|----|------|----------|----------|--------|----------|
| QA-060 | Type/size/content validation | Disallowed type, oversize, zero-byte | 422, input preserved | PASS | files.spec + task-comments + studio junk-file (desktop suite) |
| QA-061 | Foreign-case + terminal lock | Other case id; closed case upload | 404 / locked message | PASS | files.spec tenant isolation + portal terminal-lock (desktop suite) |

## K. Notes/communication

| ID | Item | Scenario | Expected | Status | Evidence |
|----|------|----------|----------|--------|----------|
| QA-062 | Internal vs external visibility | Dentist reads notes | No internal notes leak | PASS | notes + task-comments + timeline tenant guards (desktop suite) |
| QA-063 | Reply/attach/retry | Post, reply, fail, retry | Attribution + timestamps correct | PASS | timeline + task-comments (desktop suite) |

## L. QC & rework

| ID | Item | Scenario | Expected | Status | Evidence |
|----|------|----------|----------|--------|----------|
| QA-064 | Inspect pass/fail/reinspect | Fail → rework → pass | History intact, never overwritten | PASS | production.spec QC fail/rework + P41 dashboard block (desktop suite) |

## M. Admin: members/roles/invitations/branches/audit/ops/release/account

| ID | Item | Scenario | Expected | Status | Evidence |
|----|------|----------|----------|--------|----------|
| QA-070 | Roles/permissions ceiling | Widen Dentist role | 403; ceiling resave 200 | PASS | DentistPortalScopeTests |
| QA-071 | Invite flows (incl. clinic-bound) | Invite/accept per role | Scope row + claim correct | PASS | DentistPortalScopeTests |
| QA-072 | Audit/governance/reports screens | Load each admin route | Real data, permission-gated | PASS | governance + reports + ops + workspace audit CSV (desktop suite) |
| QA-073 | Finance/procurement/inventory/equipment/CRM | Load + key actions | No crashes, authz enforced | PASS | finance/ledger/window + procurement + inventory/paging + equipment + crm/intelligence (desktop suite) |

## N. Auth & onboarding

| ID | Item | Scenario | Expected | Status | Evidence |
|----|------|----------|----------|--------|----------|
| QA-080 | Register/login/OTP/expiry | Valid + invalid + expired | Correct errors, no leak | PASS | auth + otp + onboarding + confirm-journey + pwa offline (desktop suite) |

## O. i18n (fa/ar/en/de) — visual spot checks, real rendering

| ID | Item | Status | Evidence |
|----|------|--------|----------|
| QA-090 | fa RTL full pass (nav/home/cases/detail/portal/order) | PASS | locale.spec + qa49 fa shots (home/cases/production/portal/order) |
| QA-091 | ar RTL spot check | PASS | locale.spec ar + qa49 ar cases shot |
| QA-092 | en LTR full pass | PASS | full desktop suite + qa49 en detail/home/queue/404 shots |
| QA-093 | de LTR long-label wrapping | PASS | locale.spec de + qa49 de production shot (tabs wrap cleanly) |

## P. Security (backend-authoritative)

| ID | Item | Status | Evidence |
|----|------|--------|----------|
| QA-100 | IDOR sweep (swap org/clinic/case ids) | PASS | integration suite tenant filters + blind-404 E2E (delivery/crm/finance/inventory/procurement cross-org) |
| QA-101 | Permission matrix (all roles × key endpoints) | PASS | DentistPortalScopeTests + role-gated E2E (onboarding blind, ops gated, nav-scope) |
| QA-102 | Validation/state-machine negatives | PASS | integration suite + E2E 422/409 paths (cases/production/desk/import) |

## Bugs found in this campaign

| ID | Severity | Symptom | Root cause | Fix | Regression | Result |
|----|----------|---------|------------|-----|------------|--------|
| BUG-001 | P2 | Unknown `/org/:id` rendered full workspace (nav + case wizard) with only per-query 403s | No org-membership guard in AppShell | Access wall (errForbidden + org id + gate link), backend still authoritative | app-shell.spec new test | PASS verified |
| BUG-002 | P3 (test) | `dashboard.spec:162` fresh-org activity assertion raced the outbox relay | `organization.created`+`auth.login` audit lands ~5s after seed (5s relay poll); empty-activity assert won only when the fetch beat the tick — flaked on slower runs (mobile 2x, desktop 1x) | App CORRECT in both states (shows real data). Test rewritten: poll audit API for `organization.created`, reload, assert bars + Top-actions name it | dashboard.spec:162 | PASS verified 2/2 (mobile+desktop) |
| OBS-001 | — | fa board first column showed skeletons at 800ms (others loaded) | Progressive column loading caught mid-load, not a bug | None (recheck: all 4 empty-states at 4s) | zz recheck (temp) | Not a bug |
| OBS-002 | — | Home fires ~45 API calls (~40KB) | Dev StrictMode double-mount × ~22 cheap count-probes | None (payload trivial) | — | Not a bug |

## Coverage

Desktop E2E: 219/219 executed pass (205 + 14 isolated rerun), 6 skipped (pre-existing skips).
Mobile E2E: 217 executed — 216 pass + 1 real-assertion failure (dashboard setup
activity race, BUG-002) → fixed → verified 2/2 both viewports. 9 skipped.
Backend: Unit 68 + Architecture 8 + Integration 338, 0 failures (2026-10-31).
Applicable inventory items (excl. BLOCKED QA-046/QA-055): all PASS.
Tested items / applicable items × 100. Target: 100% major routes, critical workflows, primary actions, perm-sensitive ops; all roles; all locales spot-checked; desktop+mobile.

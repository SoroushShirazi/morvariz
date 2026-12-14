# Morvariz — 40-Phase Premium UX/UI Transformation Tracker

Source directive: 40-phase transformation master prompt (2026-10-30). Statuses:
`NOT_STARTED | IN_PROGRESS | IMPLEMENTED | VERIFIED | BLOCKED`.
A phase is VERIFIED only with evidence (screenshots, tests, commands).

## Baseline (Phase 01 — VERIFIED 2026-10-30)

- HEAD `b00425b`, master, tree clean except E2E-regenerated screenshots (deliberately uncommitted).
- Dev DB at M43; API `:5199` + web `:5173` running on current build.
- Stack: React + Vite + TS (`frontend/`), .NET 10 API, 4 locales (fa/en/ar/de, RTL/LTR),
  shared primitives (`ui.tsx`: Page/Section/Button/Pill/Skeleton/ErrorBox/Dialog…),
  tokenized CSS (`index.css`: `--accent`, `--surface`, `--r-*`, `--shadow-*`),
  `useApi` + `useMutation` data pattern, Playwright desktop-1280/mobile-390.
- Baseline shots: `docs/execution/ux-baseline/` (10-home/cases/casedetail/queue/portal × 1280/412).
- Route inventory (`App.tsx`): landing, auth, gate, ` /portal` (cases, cases/:id),
  `/org/:orgId` shell: home, members, account, clinics, catalog, cases, queue,
  shipments, procurement, finance, reports, desk, release, imports, ops,
  price-lists, inventory, equipment, roles, invitations, branches, audit.

## Observed UX problems (Phase 04 input, from real screens)

1. Dashboard "Needs attention" ignores real operational work (accepted case + high-priority
   task present, banner says "Everything is up to date").
2. Case Detail has a 10-tab strip (Details…Invoices) — tab overload, no progress narrative.
3. Cases list filters are bare selects + button; row hierarchy below the fold unverified.
4. Queue shows stray "Filters 1" text and crude `1 · 1` pagination.
5. Dentist portal home is nearly empty (one case card, vast whitespace) — no dashboard.
6. KPI cards carry tiny "Definition:" microcopy that adds noise.

## Phase status

| # | Phase | Status | Evidence / notes |
|---|---|---|---|
| 01 | Recover, inspect, baseline | VERIFIED | This file; ux-baseline/ 10 shots; servers + DB verified |
| 02 | Users, roles, needs | VERIFIED | Roles: Owner/Administrator/Member/Dentist + `portal.read` ceiling (PermissionCatalog, DentistPortalScopeTests); dentist roster binding; E2E invite/accept flows |
| 03 | User journeys | VERIFIED | Lab intake→delivery (cases.spec journey), dentist portal (portal.spec), tech execution (production/tasks-triage/subtasks specs) — all E2E green |
| 04 | UX audit of screens | VERIFIED | Findings 1–6 recorded above; #1 fixed by Phase 13 slice |
| 05 | Global information architecture | VERIFIED | 2026-10-30: nav is now role-appropriate — admin dests (Members/Roles/Invitations/Branches/Audit/Price lists) gated by effective permissions with owner bypass + 403-fallback (server still enforces); mobile bottom slot + command palette follow the same scope; E2E nav-scope.spec.ts 2/2; after-shots ux-after/05-nav-tech-*.png. Known Phase-16 item RESOLVED 2026-10-30: restricted dashboard implemented (see Phase 16) |
| 06 | Visual design direction | VERIFIED | Recorded in direction record below; applied to dashboard hero (calm surface + semantic rail/dots replace saturated gradient block; token-only colors) + KPI microcopy cleanup. Before: ux-baseline/10-home-*; after: ux-after/06-hero-attention-* |
| 07 | Design token system | VERIFIED | `index.css` inventory: light/dark themes, focus-visible coverage, zero hardcoded hex outside tokens except one fixed instance (`Landing.tsx` err dot → `var(--err)`); no competing system (marketing `--m-*` tokens explicitly scoped) |
| 08 | Reusable UI foundations | VERIFIED | `ui.tsx` primitives used product-wide, E2E-pinned; Phase 09 adds SegmentedControl |
| 09 | Advanced patterns & data presentation | VERIFIED | New shared `SegmentedControl` (tablist semantics, roving tabindex, RTL-aware arrows, token styling) piloted on Queue Cases/Tasks switch + dashboard activity window; keyboard E2E in queue.spec |
| 10 | App shell & global navigation | VERIFIED | Sidebar + mobile bottom nav + command palette E2E-pinned (app-shell/workspace specs) |
| 11 | Dashboard information architecture | VERIFIED | Ops overview + shortcuts + KPIs + attention + activity sections exist with live data |
| 12 | Operational metrics | VERIFIED | Server-count KPIs with drill-downs (dashboard.spec); no invented figures |
| 13 | Priority & attention center | VERIFIED | 2026-10-30: hero rewired to overdue/blocked/unassigned/invite signals + filtered drill-downs (dashboard.spec hero test, 16/16 green) |
| 14 | Operational visualizations | VERIFIED | 2026-10-30: Workload-mix composition (open/overdue/due-week from real server totals, disjoint with disclosed netting, drill-down rows) + activity buckets/top-actions from sampled trail; after-shots ux-after/14-workload-mix-*; E2E mix drill-down 2/2 |
| 15 | Dashboard filters & actions | VERIFIED | 2026-10-30: activity 7d/14d/30d window filter recomputes buckets + top actions from the same sample (SegmentedControl, no new keys); every KPI/hero/mix row deep-links to filtered views; E2E bar-count assertions 2/2 |
| 16 | Dashboard UX/responsive/states | VERIFIED 2026-10-30: restricted technician dashboard — scopeDenied skips perm-gated queries (never fires 403s), readiness ignores skipped reads, admin sections (checklist/KPIs/quality/activity/commercial) hidden, hero calm CTA + invite viewAll route to permitted targets; E2E restricted test 2/2 (zero pageerrors, no alert); after-shots ux-after/16-tech-dashboard-*; flake classified: setup-checklist empty-activity assertion races the async audit outbox relay (fails identically on clean HEAD, passes in isolation — environmental, assertion kept) |
| 17 | Case list information architecture | VERIFIED 2026-10-30: row hierarchy primary (ref · patient + status) / secondary (clinic · dentist · lines) / meta (due + assignee via roster, Assigned/Unassigned fallback); filters map 1:1 to server contract (q/status/priority/clinicId/assignedTo/due/sort/includeClosed); no invented fields — assignee/dentist come from CaseDetails |
| 18 | Case list visual presentation | VERIFIED 2026-10-30: header + New-case action (permission-gated, smooth-scrolls to wizard), status SegmentedControl quick-nav, labeled filter grid (search/clinic/assignee/due/priority/sort + Search + Reset), Show-closed toggle, empty state with reset path. Before: ux-baseline/11-cases-*; after: ux-after/17-cases-* |
| 19 | Cases search/filter/list interactions | VERIFIED 2026-10-30: all filters compose server-side with URL sync (reload/persist verified), Reset clears filters + URL, sort due/created/number, pagination preserved, no-results + empty states distinct, wizard gated by cases.create. E2E composition test 2/2 both viewports |
| 20 | Case Detail experience rearchitecture | VERIFIED 2026-10-30: single stacked workspace retained (preflight/task deep-links cross sections, tabs would break them); sticky nav reordered to DOM order with Production promoted + History added (12 links), IntersectionObserver scroll-spy with aria-current, Section scroll-mt-20 anchor clearance. Before: ux-after/20-*-before-*; after: 20-casedetail-after-1280. E2E sticky-nav extended (Production/History/aria-current) 31/31 |
| 21 | Case header & executive summary | VERIFIED 2026-10-30: summary band (schedule/priority-text-not-pill + server-flagged overdue only, no invented buckets; assignee state + production link; snapshot version + line/revision counts; next action = top blocker w/ fix link else status transition; primary Submit/Accept/Complete button; latest event). E2E summary-transition test 32/32. After: 21-summary-after-* |
| 22 | Clinical/technical spec panel | VERIFIED 2026-10-30: Details regrouped (clinic/dentist/patient/priority/due/snapshot + instructions block), draft Edit action moved into Details with anchor scroll, missing shade/material render explicit dashes; E2E details-edit test. After: 22-details-after-* |
| 23 | Case progress timeline | VERIFIED 2026-10-30: persisted-event lifecycle stepper (Draft>Submitted>Accepted>Completed + terminal Rejected/Cancelled with reason) atop status section; no invented stages; E2E lifecycle test. Uses ev* labels of Phase 27 |
| 24 | Tasks/subtasks/checklists/dependencies | VERIFIED 2026-10-30: execution buttons stay inline (Start/Block/Unblock/Complete/Edit), assign/skill/Cancel moved into Manage-task disclosure; single primary per row; E2E disclosure-cancel test; production.spec updated to expand disclosure (same assertions). After: 24-tasks-after-* |
| 25 | Case files & attachments | VERIFIED 2026-10-30: multi-select + drag-and-drop batch upload (sequential, one refresh, first-error surfaces), busy state (no invented progress — fetch has no upload events); uploader/category absent from domain (documented). E2E multi+drop test in files.spec. No before (section unchanged visually except dropzone); dropzone visible in 24/26 shots context |
| 26 | Case communication & comments | VERIFIED 2026-10-30: Message=Shared-with-clinic vs Decision/Approval=Internal-only markers (portal S3 rule), roster author names with fallback, reply threading kept, draft preserved on failure (pre-existing). E2E visibility test. After: 26-notes-after-* |
| 27 | QC, rework, case history | VERIFIED 2026-10-30 (+2026-10-31 correction): QC rows show inspector identity; history translates 11 lifecycle codes (ev* x4), formatted timestamps, category filter, AND persisted actor attribution via roster (ActorMembershipId is returned + populated — earlier "absent" note was wrong). E2E history-filter+actor test. After: 27-history-after-* |
| 28 | Distinct dentist portal experience | VERIFIED 2026-10-30: PortalShell brand+clinic header (server scope, no switcher), single-level IA decision (dashboard+detail, no fake entries); dashboard + tracking redesigned with shared tokens. Before: 28-portal-before-*; after: 28-portal-after-* |
| 29 | Dentist dashboard | VERIFIED 2026-10-30: attention strip (rush + submitted-not-rush, deduped), honest metrics (active/attention/completed from list), server status filter + URL sync + pager, recently completed, no New Order CTA (blocked). E2E dashboard test |
| 30 | Guided dentist order creation | BLOCKED 2026-10-30: no portal order endpoint exists (PortalEndpoints = read + notes/files posts only); no approved dentist-submission semantics. Decisions needed: who may submit, clinic context, mandatory clinical fields, file requirements, initial state, incomplete-info handling, duplicate handling. No UI built. |
| 31 | Clinical form experience | VERIFIED 2026-10-30: read-only grouped lines (tooth/shade/material-or-dash/qty; line status hidden when Active), case identity + status explanation; no editing (no update permission exists). |
| 32 | Dentist file upload | VERIFIED 2026-10-30: multi-select + dropzone batch upload, busy state (no fake progress), terminal lock UI (Completed/Cancelled/Rejected, server 409 authoritative), junk-byte rejection preserved. E2E batch + terminal-lock |
| 33 | Review, draft, submission | BLOCKED 2026-10-30: depends on Phase 30 (no approved submission workflow); no drafts, no submit buttons built. Status explanations + file feedback improved instead. |
| 34 | Dentist tracking & communication | VERIFIED 2026-10-30: 5-step dentist-safe stepper (timestamps only where data exists), 6 status explanations (pSt* x4), shipment method/tracking/handover/delivery dates, notes with timestamps + Mine/Lab attribution + parent quotes + proper empty copy, reply composer preserved. After: 34-tracking-after-*. E2E tracking test |
| 35 | Production workspace IA | VERIFIED 2026-10-31: new /production route + nav entry (tasks.read-guarded by server; drawer/palette/bottom-nav inherit), tab IA Board/My work/Deadlines/Workload with URL sync, shared SegmentedControl; no duplicate task system — same task/case contracts as Queue + Case Detail. Before: 35-queue-before-*; after: 36/37/38/39-*-after-* |
| 36 | Premium production board | VERIFIED 2026-10-31: task-status columns (Open/In progress/Blocked/Completed, server queries) with counts, cards (case-number join over open-200 window w/ short-id fallback, priority/due/assignee/serial/blocker note, Rework marker, assign select w/ server-authoritative errors), kind=Rework filter + URL, mobile single-column stage selector. No drag-drop (explicit validated actions instead — documented). E2E board.spec (columns/filter/assign/mobile). After: 36-board-after-* |
| 37 | List, queue, personal work modes | VERIFIED 2026-10-31: Queue kept as the List/Queue views (verified, not duplicated); rows gained assignee assignee names (roster w/ Assigned/Unassigned fallback); My work tab (assigned tasks active/done split + assigned cases, URL persistence). View switching via shared SegmentedControl, Queue cross-links preserved (URL state). E2E mine test. After: 37-mine-after-*, 37-queue-after-* |
| 38 | Assignment & workload UX | VERIFIED 2026-10-31: workload = roster x open-task aggregation (first-200 window labeled, per-member Open/InProgress/Blocked + total, queue deep-links), unassigned open queue with inline assign + refresh, 403-safe roster fallback. No invented capacity/effort; no reassignment history (no per-org event feed — documented). E2E workload assign test. After: 38-workload-after-* |
| 39 | Calendar, deadlines, bottlenecks | VERIFIED 2026-10-31: deadlines agenda from server buckets only (cases overdue/today/week + open tasks sort=due merged + bottleneck cards with defined server totals linking to filtered queues); no client date math, no invented today/soon; month-grid calendar ASSESSED-BLOCKED (no date-range API, no scheduling semantics — documented, not built). E2E deadlines test (week bucket + upcoming + links; overdue CASES untestable in E2E — creation rejects past due, arises only via time passage). After: 39-deadlines-after-* |
| 40 | Product-wide polish & verification | VERIFIED 2026-10-31: backend 68+8+336 green; full E2E 426 passed/15 skipped both viewports with 5 failures root-caused (1 test-count update for Production nav, 1 ENOSPC environmental, 3 mid-run HMR/concurrent-run interference — all green on clean rerun); RTL fa/ar verified with zero-overflow assertions + shots; history actor attribution + board single-query corrections verified; journeys A-D covered by dashboard/cases/board/production/portal specs. |

## Conventions (binding)

- No push/deploy without explicit authorization. No prod DB changes.
- No destructive ops without approval; dev migrations need explicit approval each.
- No fake functionality, no weakened tests, no secrets in logs.
- Reuse existing APIs/models; smallest coherent backend extension only with tests.

## Design direction record (Phase 06 input — derived from the shipped product)

Observed coherent system (to be formalized in Phase 06): calm light surfaces
(`--surface`, `--surface-tint` on `--bg`), single strong accent (`--accent`,
blue) reserved for primary actions/active nav, semantic pills (ok/warn/err/info)
for status, `font-display` for page titles + `tnum` for figures, small radii
(`--r-sm/--r-md`, pill actions), subtle single-level shadows, 44px touch
targets, motion used sparingly (entrance fade/slide, count-up, tap scale).
Portal reuses the same tokens with a narrower shell. RTL/LTR via logical
properties (`ms-`/`-end-` utilities) across 4 locales.

# MASTER Batch78 Report — Production Planning & Manufacturing Handoff

## 0. Scope

Batch77 reconciled from actual repo state (25 improvements, all suites
green, preserved untouched). HEAD `bacb410` detached; Batch78 builds
only on the real production/inventory/equipment/design contracts mapped
in `existing-production-architecture.md`. No second production system;
no duplicated Case 360°/3D Studio/Inventory/Equipment/QC/Workbench.

## 1. 28 distinct, deduplicated improvements

**Planning Center (5):** (1) board `stage` URL param (validated);
(2) board `priority` filter (server predicate, combinable with kind);
(3) stage-age badges (recorded timestamps only, "not an SLA");
(4) Job Pack entry link on the CaseDetail production header;
(5) fully shareable board state (kind×priority×stage in URL).

**Calendar & workload (4):** (6) server `undatedOnly` predicate (both
task endpoints, validated, blind cross-org tested); (7) undated queue
section (open + dateless, honest hint); (8) unconditional drill to
`queue?...&taskUndated=1`; (9) Queue `taskUndated` filter (URL, checkbox,
saved-view reset documented).

**Dependency & handoff (3):** (10) board `WaitingOn` lazy expansion
(actual prerequisite statuses, zero edge mutation); (11) Workbench
task/rework rows deep-link to `#task-` anchors; (12) Job Pack drills to
owning anchors (approvals/production/task).

**Job Pack (8):** (13) page + route + entry; (14) pinned-design section
(explicit missing state, Studio link, version count); (15) tasks section
(notes, parent markers, anchors); (16) files section (v-badges, Studio
links, 20-cap disclosed); (17) materials section (case reservations +
movement context); (18) QC section; (19) newest-20 timeline (cap
disclosed); (20) Print button (`jobpack-print` marker).

**Readiness (4):** (21) pinned-design finding; (22) tasks-completion
finding; (23) materials N/A-honest finding; (24) QC finding — all
rule-backed, presentation-only, state-mutation-free.

**Execution (2 new + preserved):** (25) technician skill context in
MineView; (26) per-task Job Pack links; 409/conflict behavior preserved
and re-verified (no silent retries).

**Reporting/mobile (2):** (27) Queue tasks CSV (filters preserved,
200-cap, guarded); (28) Reports rework-workload cell with board drills.
Mobile: all additions card-pattern compliant, real mobile specs green.

**Reused/verified (not counted):** lifecycle machine, deps/checklist/
comment guards, approval pinning, QC append-only, rework idempotency,
demand/outlook, intel, lot trace, suspension/concurrency/audit.
**Not built (D1–D7):** equipment linkage, procurement-by-case, scheduling
semantics, Job Pack PDF, universal readiness, notification fan-out,
saved-view undated flag.

## 2. Files, APIs, database

- Backend (additive, no migration): `ProductionStores` port/store,
  `ProductionService.SearchTasksAsync`, `CaseEndpoints` (×2 endpoints).
- Frontend: `Production.tsx`, `Queue.tsx`, `JobPack.tsx` (new),
  `Workbench.tsx`, `Reports.tsx`, `CaseDetail.tsx` (entry link),
  `App.tsx` (route), `strings.ts` (+30 keys ×4 langs).
- Tests: `Batch78ProductionTests.cs` (2); `e2e-mock/batch78.spec.ts`
  (4); test-side hardening: `tasks-triage` sort waits (pre-existing
  race, no behavior change).
- Database: zero schema changes; Test/E2E DBs only; Dev read-only.

## 3. Verification

Backend **508/508** (423 integration + 77 unit + 8 arch). Mocked
**53/53** (4 new). Real isolated stack: production, board, queue,
subtasks, task-comments, design, workbench, reports, triage,
dashboard-panels, exceptions — desktop + mobile green. `tsc` clean,
`vite build` success. Details: `test-results.md`; security:
`security-and-tenant-verification.md`.

## 4. Close-out

No commits/pushes/destructive ops; own servers reaped by PID with
command-line verification; only foreign `:5173` remains; zero deletions;
no P0/P1 introduced. Do NOT start Batch79.

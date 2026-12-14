# MASTER-BATCH-83-REPORT — Unified Case Lifecycle 4.0

## A. Execution Baseline

- Start HEAD `bacb410` (detached) / end HEAD `bacb410` (detached). No
  commits, pushes, resets, cleans, restores, or checkouts.
- Git status: 250 dirty → 258 dirty entries. Delta is Batch83 additions
  (service, store methods, DI, 3 endpoints, Workbench +2 buckets, CaseDetail
  2 sections + nav, Studio/Workbench/i18n edits, 2 test files, 23 docs);
  zero user-work deletions.
- Foreign `:5173` (PID 17168, calm-wolf) verified by command line, never
  touched. Own servers reaped at end (`:5199`, `:5190`, `:5299/:5290`);
  post-reap only `:5173` listens.
- Databases: Dev read-only always; Test (xUnit, auto-migrated, no model
  change — zero migrations in Batch83); Test_E2E (real browser, migrated
  once in Batch82 for M76, untouched schema since). Synthetic users only.
- Active duration: ~4h of executed verification + implementation. Not
  padded to 6h.

## B. Previous Batch Verification

- Batch79/80/81: MASTERs present; Batch82 artifacts re-verified with
  substance (domain, service, 8 HTTP tests, mocked + real specs all
  present and sized).
- Batch82 regression in this batch: backend still 441 incl. its 8,
  mocked batch82 3/3 (part of the 68), real `handoff.spec` 2/2 re-run
  green on the isolated stack.

## C. Existing Architecture (audited, §2)

Modules with real CaseId links: invoices, movements/reservations
(optional), shipments (required, 1 live), tickets (required), assets,
measurements/notes, approvals/reviews, handoffs, tasks, inspections.
Without: procurement (none), notifications (anchor only), audit (string
refs). Search stays federated (palette, no backend endpoint). Portal
boundary clean and untouched. No overview endpoint existed.

## D. Unified Case Lifecycle

Diagram + source-of-truth rules in `existing-case-lifecycle-map.md` and
`case-operational-state-contract.md`. Stage derivation order documented
(Intake → Closed → Done → Rework → QualityAttention → Production →
ReadyForProduction → Logistics → Design). No master status invented;
every subsystem keeps its state; missing data renders as missing.

## E. Case360

- `case-operations` (first nav slot): stage pill, writes-suspended note,
  blockers (severity + message + record link), next actions (allowed →
  link, else label + reason), unavailable-sections footnote. Failed fetch
  → ErrorBox + retry, never partial fabrication.
- `case-handoffs` (after reviews): version/status/task links, cancel for
  Active (existing endpoint), Studio deep link for creation.
- Navigation: same-case anchors + existing routes; handoff entries carry
  `vN`; workbench handoff items land on `#case-handoffs`.
- Evidence: mocked 2 section tests + real CaseDetail render (overview,
  blocker, handoff link, team bucket) all green.

## F. Operations Control Tower

- 2 new buckets (`handoff-incoming`: org Active+unlinked, cap 100;
  `rework-team`: Open rework all assignees, native paging), both
  `tasks.read`-gated; overview counts extended (nullable, backward
  compatible — old mocks unaffected).
- Refused with reasons: designs-ready-for-handoff (per-case fan-out),
  org-wide unshipped scan, failed-QC queue (covered by blockers instead).
- Actions navigate to owning sections; execution stays in existing
  transitions (no double state machines, RowVersion paths intact).

## G. Portal Visibility

Contract doc only, zero portal code changed. Visible vs protected
enumerated from source; no internal state mapped 1:1 to portal state;
Control Tower not exposed to portal principals.

## H. Search and Metrics

- Search: federated palette preserved; no global endpoint (decision
  recorded with the information-hiding rationale).
- Metrics: `operations/metrics` with per-unit counts only (cases/tasks/
  rework/handoffs/pending-QC/invoices by status; null when forbidden).
  Bounded `pageSize=1` totals + 3 store counts; observed fast on the
  isolated stack (full page incl. seed+auth in ~4–5s real E2E).

## I. Security

Matrix in `security-and-tenant-review.md`: 401/404/403 + empty (never
leak) + limited-ctx `unavailable` + suspended reads-preserved — 7 HTTP
facts green. No new permissions, no orgId trust, blind-404 preserved,
portal untouched.

## J. Testing (exact Batch83 results)

- `dotnet test IntegrationTests` → **441/441** (434 + 7 new), 0 failed
- Unit 77/77, Arch 8/8, geometry unit 27/27 (unchanged), `tsc` clean,
  `vite build` success
- Mocked full → **68/68** (65 + 3 new batch83, telemetry green)
- Real `:5299/:5290` → studio+design **12/12**, handoff **2/2**,
  operations **1/1**
- Bugs found by tests and fixed: field name (`nextActions`), stage-order
  expectation vs documented rule, 7 mock-shape gaps (chart
  `unmappedLines`, preflight `findings`, skills, query-string globs,
  task-link convention, blocker text with reason, `handoffIncoming`
  naming). No product logic bug survived to green — the one real defect
  class (shape assumptions in new UI) was caught before merge-to-green.
- Blocked: full 47-spec gate, physical devices, parallel-race proof.

## K. Database

Zero migrations, zero model changes, snapshot untouched. Test/Test_E2E
targets verified; Dev/Production never contacted.

## L. Remaining Work

- P0: none. P1: none (all P0/P1 acceptance items 1–22 evidenced except
  the stated 17/19 below).
- P2: large-case overview timing (R1); R-shell stall (R6, pre-existing).
- P3: rework-team scope note (R2); device pass (R3); portal projection
  (R4, human decision); global search (R5, deliberate); FA/AR/DE review
  (R7).
- Acceptance items 17 (mobile/desktop: desktop verified, mobile not run
  this batch) and 19 (no DB changes — trivially satisfied, documented).

## M. Readiness Assessment

**Internal-review candidate** (held, not raised): the operations picture
is truthful, bounded, and tested end-to-end, but large-case performance,
device coverage, and human/operational approvals remain open. No pilot
or production claim. No clinical/manufacturing/regulatory meaning
attached to any derived label (stated in UI copy, docs, and code).

## N. Next 10 Engineering Actions

1. Large-case overview timing (100+ tasks/inspections) — reason: only
   unbounded-scale risk left; modules: CaseOperationsService;
   outcome: p95 budget or paging; verify: isolated-stack timing.
2. Physical-device pass (CaseDetail sections + workbench buckets) —
   reason: touch/layout reality; verify: device checklist + screenshots.
3. FA/AR/DE linguistic review of `ops*`/`wb*` keys — reason: translations
   unreviewed; verify: native-speaker pass.
4. Human decision: portal progress projection — modules: PortalService;
   outcome: separate read model or documented no; verify: portal tests.
5. Human decision: handoff-created/rework-completed notifications —
   modules: NotificationService; verify: dedupe tests.
6. Parallel-race test for duplicate handoff (Batch82 R1 carryover).
7. Team InProgress/Blocked rework visibility — modules: WorkbenchService;
   verify: bucket tests.
8. Newer-version badge on tasks (data rule exists) — verify: mocked UI.
9. Real-GPU repro of R-shell stall (pre-existing, shell-owned).
10. Pilot-readiness checklist with human sign-offs (environment, ops,
    training) — external dependency.

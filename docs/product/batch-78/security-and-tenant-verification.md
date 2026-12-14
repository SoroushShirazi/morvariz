# Batch78 — Security & Tenant Verification

## Backend (`undatedOnly`)

- Read-only predicate on the existing org-scoped task query; no new
  endpoint auth (both wired endpoints keep `perm:tasks.read`; case
  endpoint keeps blind-404 for foreign cases).
- Validation: `undatedOnly` parsed via `Query.BoolQuery` like
  `overdueOnly` (invalid → `validation`); pagination/sort validation
  untouched; no state-machine, concurrency, or audit path touched.
- Tenant isolation: predicate composes inside the `OrgId ==` query;
  proven by `Undated_Filter_Is_Blind_Cross_Org` (foreign caseId →
  `not-found`, never empty-masquerading).
- No API→EF shortcut, no new service, no migration. Architecture tests
  8/8 green.

## Frontend

- No new permissions; Job Pack reuses the case/task/approval/asset/
  reservation/movement/inspection/event endpoints with their existing
  policies. A denied section shows ErrorBox, never fabricated content.
- Job Pack is mutation-free (no POST/PUT/DELETE in the component).
- CSV export renders already-authorized list data, 200-cap, guarded
  builder. Deep links carry filter state only; server re-authorizes.
- Print button uses `window.print` on the current authorized view; no
  data leaves the session.

## Evidence

- Backend 423 integration (incl. 2 new) + 77 unit + 8 arch: 508/508.
- Real isolated-stack runs: production, board, queue, subtasks,
  tasks-triage, task-comments, design, workbench, reports, exceptions,
  dashboard-panels — desktop + mobile green.
- Dev DB untouched; no manual SQL; no retained-artifact deletions.

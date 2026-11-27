# Batch 69 Baseline & Plan

HEAD `bacb410` detached, 96 entries (Batch68 end state). `:5173` foreign (untouched), `:5199`/`:5190` free.
No commits/push/clean; narrow patches; Dev read-only; Test via isolated harness. Batch68 docs (12 files) preserved.

## Batch68 reconciliation (verified, not assumed)
- `MASTER-BATCH-68-REPORT.md` + 11 companions present and consistent with source.
- **1.1 Permission compatibility**: Administrator/Member seeds carry `notifications.read` for NEW orgs only.
  Existing orgs keep old role sets — no automatic upgrade exists. Established precedent:
  `EnsureDentistRoleAsync` (idempotent, additive-only backfill on the privileged invite path).
  Fix mirrors it: `EnsureMemberNotificationAccessAsync` on `InviteAsync` + roles-UI fallback.
- **1.2 Mark-as-unread**: fully supported end-to-end (service `ReadAtUtc=null`, endpoint `{read:false}`,
  both UI buttons, nullable persistence). Gap: no backend round-trip assertion → added.
- **1.3 Dedupe race**: unique index + `GlobalExceptionHandler` (2601/2627 → 409 conflict, never raw).
  Residual simultaneous-commit race yields a controlled 409 whose retry finds the existing row.
  Targeted overlapping-save test added as proof (1 row + Conflict classification).

## Workbench plan (read-only aggregation, no state machine changes)
- Backend: `WorkbenchService` composing EXISTING stores (tasks/tickets/cases/reviews/inspections/
  notifications) with per-module permission gates, recipient pins, bounded page sizes, and a
  unified `WorkItem` DTO (source record + reason + deep link). No new tables; no writes.
- Frontend: `/org/:orgId/work` page (tabs: actions/assigned/progress/waiting/recent/all; module+search
  filters; URL-persisted; role-appropriate sections; team view for `users.read` holders), bell-count
  reuse, 409-safe actions via existing endpoints only.
- Tests: service isolation/permission/tab tests + mocked interaction specs (filter/tab/expand/RTL).
- Docs: 13 files (list in MASTER). No Batch70.

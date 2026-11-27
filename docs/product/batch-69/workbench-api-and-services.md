# Workbench API and Services

## `WorkbenchService` (`src/DentalLab.Application/Workbench/WorkbenchService.cs`)
- `GetOverviewAsync(ctx)`: 9 personal buckets + 2 team buckets + unread count. Each bucket
  checks its module perm first (`tasks.read`, `support.manage`, `cases.read`,
  `notifications.read`, `tasks.assign`/`support.assign` for team) → null when unauthorized.
  All counts are `pageSize=1` totals from the real searches (single review-list call, capped).
- `GetItemsAsync(ctx, bucket, page, pageSize)`: bucket allowlist (11 values, else `validation`);
  paging clamped (`page<=0→1`, `1..200→50`); per-bucket module perm else `forbidden`.
  Returns `WorkbenchItemPage(Items, Total)` of `WorkItem(kind,id,title,status,caseId,
  caseNumber?,createdAtUtc,dueDate?,reason)`.
- Reason codes (presentation only): `assigned|action-required|in-progress|blocked|waiting|
  review-open`. Kinds: `task|ticket|case|review|rework`. Case number only when the source
  DTO carries it (cases); otherwise null → client lazy-resolves.

## Buckets (each exactly one server query except the two documented merges)
`task-open|task-progress|task-blocked` (kind=Standard, assignee=me),
`ticket-open|ticket-progress|ticket-waiting` (owner=me),
`cases-mine` (Accepted+Submitted merge), `reviews-mine` (open-on-my-cases join, cap 200),
`rework-mine` (kind=Rework × 3 statuses merge, reason varies by status),
`task-unassigned|ticket-unassigned` (Open, assign-perm gates).
Rework is EXCLUDED from task buckets (kind=Standard pin) — proven by test (no double count).

## DI + endpoints
- `WorkbenchService` registered scoped (`DependencyInjection.cs`); no new store registration
  (all stores pre-existing).
- Endpoints return camelCase records + `{items,total}`; consistent problem+json errors.

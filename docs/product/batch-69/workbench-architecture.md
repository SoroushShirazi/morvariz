# Workbench Architecture

## Decision: bounded backend composition, no new tables, no state changes
The workbench is a read-only lens. `WorkbenchService` (`Application/Workbench`, new) calls
EXISTING service searches (Case/Production/SupportDesk/Notification) with recipient-pinned
params — permission checks, tenant pins, and validation are inherited, never re-implemented.
One new store method exists: `ListOpenForCaseAssigneeAsync` (org-wide review search cannot
express "open reviews on MY cases"; the join is the minimal honest query).

## Endpoints (`Api/Endpoints/WorkbenchEndpoints.cs`, `MapWorkbench`)
- `GET /api/v1/workbench/overview` → per-bucket counts (pageSize=1 searches + capped review
  list + unread count). Buckets without permission return null (section hidden, never 403 —
  the workbench adapts; clinic users get an honest empty state, never staff data).
- `GET /api/v1/workbench/items?bucket=&page=&pageSize=` → one bucket's page (bucket allowlist,
  paging clamps). No org/user id in the path; recipient is the server context.
- Route group is authenticated-only with NO module perm gate (a gate would lock out
  legitimately scoped users); every bucket enforces its own module permission.

## Freshness contract (documented, not hidden)
Counts are per-query snapshots, not a global transaction — sections may differ by seconds.
No polling, no SignalR claim. Item pages are natively paged with exact totals except the two
bounded merges (cases-mine: Accepted+Submitted; rework-mine: 3 statuses; cap 100/source) and
the capped review list (200) — totals exact within caps. Case numbers resolve lazily on row
expand through the existing authorized case endpoint (no N+1 fan-out on load).

## Frontend composition rules
- One overview call + one bucket call at a time (+ one lazy case fetch per expanded row).
- Mutations (task/ticket start) use EXISTING endpoints; success refreshes items + overview.
- 409 → error + refresh, never false success (established pattern, mocked-test proven).
- Module visibility is a per-user device pref (`workbench` base in `theme/prefs.ts`,
  local-only, documented); permissions stay server-side and always win.

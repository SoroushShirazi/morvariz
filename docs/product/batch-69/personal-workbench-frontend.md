# Personal Workbench Frontend (`frontend/src/pages/Workbench.tsx`)

## Modes (URL-persisted: `?view=&page=&size=`)
- **Overview** (`/work`): section cards (My tasks/tickets/cases/reviews/rework, Team queue,
  Notifications) with per-bucket counts + view-all buttons; customize toggles (device-local
  pref); notifications card links to the inbox; honest empty state when nothing applies.
- **Focus** (`?view={bucket}`): one bucket's paged list (Batch67 pager pattern), back button,
  per-row expand (lazy case number/status + open link, unavailable fallback), Start buttons
  on actionable buckets.

## Actions (no second workflow engine)
- `POST /tasks/{id}/start`, `POST /tickets/{id}/start` (existing contracts, existing
  permissions). Success → refresh + `dl:notifications-changed` broadcast; 409 → error +
  refresh, no false success (mocked-test proven for both paths).
- Case links deep-link to Case 360°; review rows link their case (resolve/reject live on
  the case page — never duplicated here).

## Copy (`25 keys ×4`, `wb*` + section keys)
Kind labels, reason labels, section titles, empty/customize/start/back strings in FA/EN/AR/DE.
Unknown kinds/reasons fall back to the raw value (never crash).

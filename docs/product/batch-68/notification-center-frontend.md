# Notification Center Frontend

## Shell entry (`frontend/src/components/layout.tsx` + `frontend/src/notifications.ts`)
- `NotificationBell` in `ShellControls` (desktop topbar + mobile drawer row): unread badge
  (`{n}` / `99+`, `aria-label` via `unreadBadge`), `Popover` (Escape/outside close, focus
  return, keyboard reachable) with 5 most recent + empty state + `View all` deep link.
- **Self-gating**: without `notifications.read` the count endpoint 403s and no bell renders —
  the server stays the authority (established shell philosophy); no permission prop threading.
- Refresh: `dl:notifications-changed` CustomEvent after inbox mutations + `visibilitychange`
  return-to-app refresh. No polling, no fake realtime.
- Nav: `notifications` dest (perm-gated like assets), bell icon path, commercial group after
  desk, breadcrumb key registered. Route `/org/:orgId/notifications` (`App.tsx`).

## Inbox (`frontend/src/pages/Notifications.tsx`)
- URL-persisted filters (read-state all/unread/read, category, from/to dates), one-click clear,
  total-based pager (Batch67 pattern), newest-first (server order; no fake sort options).
- Rows: unread accent border + dot + semibold title; category · actor · localized time;
  `Read` pill when read; per-row Mark-as-read/unread; expandable detail.
- Detail: full hint, actor (roster, id-prefix fallback), timestamps; lazy case resolution
  (`GET /cases/{caseId}` only when expanded) with case number/status + `Open record` link;
  failed lookup → `recordUnavailable` status, no link. Inbox rows never carry resource labels.
- Mark-all-read + mutation/loading/empty (`noNotifications`)/error-with-retry states;
  `?open={id}` deep link from the bell (preserved across filter commits).

## Copy (`frontend/src/notifications.ts`)
Per-type title+hint templates, category labels, `tx`-based unread label, unknown-type fallback
(`Notification` + raw type in muted text — never a crash, never raw HTML). 44 keys ×4 locales.

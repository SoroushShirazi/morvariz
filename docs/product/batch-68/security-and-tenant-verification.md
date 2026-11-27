# Security and Tenant Verification (Batch 68)

## Recipient isolation (proven by `NotificationCenterTests`, 7/7)
- Inbox list/count pin `(OrgId, ctx.UserId)` server-side; org A never sees org B; user A
  never sees user B (no user/org id in any path to tamper with).
- Foreign notification id on read transitions → blind 404 (`not-found`), never a leak.
- Permissionless caller (`pleb` ctx) → `forbidden` on list even with valid membership.
- Anonymous HTTP → 401; unknown category → 422 (never silent empty page).
- Removed membership → middleware denies everything upstream (no active membership, no inbox).
- Suspended org: list allowed (scoped reads), `SetRead`/`MarkAllRead` blocked (403).

## Notification ≠ permission grant
- Inbox rows carry NO resource labels/titles — only event type + references.
- Detail expansion fetches the record live through its existing authorized endpoint
  (`GET /cases/{id}`); 403/404 → `recordUnavailable`, no action link, no leaked fields.
- Actor shown as roster display name (or id-prefix without `users.read`) — no PII beyond
  what the roster already exposes.

## Injection/validation
- Event/category allowlists (unknown → `validation`); date-range validation; paging clamped
  (`page<=0→1`, `1..200→50`); `DedupeKey` length-capped (200); no raw HTML rendering
  anywhere (`eventCopy` templates only); `dangerouslySetInnerHTML` absent.

## Process safety
- `DentalLabOs_Dev` read-only (never migrated/written); Test writes via isolated harness
  (`DentalLabOs_Test` + Respawn) with synthetic `notif*` users; no prod/customer data.
- No destructive git ops, no commits/pushes; Batch65–67 docs and code preserved (only narrow
  additive hunks; four Batch67 recovery sites re-verified intact before editing).
- Only Batch68-owned background servers stopped at the end; foreign PIDs/`:5173` untouched.

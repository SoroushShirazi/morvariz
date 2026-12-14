# Batch75 — Equipment Issues & Downtime (T5)

## What exists and is now visible
- Out-of-service machines ARE the issue records: `Status=OutOfService` +
  mandatory `StatusReason` (3–1000 chars, enforced). Registry pills count them;
  reason renders under the row; queue/schedule show linked open orders.
- Terminal states are explicit: Retired machines hide all transition buttons;
  retired blocks scheduling (`Validation`) and status changes (`Conflict`).

## What was NOT built (no data, no invention)
- Downtime statistics/uptime %: no start/end timestamps exist — forbidden.
- Production impact: no equipment↔task relation exists — no fake links.
  (If a future domain links tasks to equipment, the queue rows already carry
  `equipmentId` and can join.)
- New incident/failure states: refused (would bypass the state machine).
- `downtime.record` permission: still defined-but-unused; not wired to anything
  to avoid inventing semantics.

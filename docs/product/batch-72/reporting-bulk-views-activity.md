# Batch 72 — Reporting, Bulk Preview, Device Views, Clinic Activity (T2/T4/T5/T6)

## Reporting additions (`Reports.tsx`)
- `Tickets by status` section (Open/InProgress/WaitingOnClinic/Resolved/
  Closed) reusing `GET /tickets?status=…&pageSize=1` totals with deep links to
  `/desk?status=…`. Without `support.manage` the cells show "unavailable"
  (same pattern as every other section) — never zero-filled.

## Bulk eligibility preview (`Queue.tsx`, tasks tab)
- Computed from the loaded page only (no extra request): eligible counts per
  action mirroring `ProductionService` guards — start=Open, block=Open/
  InProgress, unblock=Blocked, complete=Open/InProgress/Blocked,
  cancel=Open/Blocked, assign=any loaded row. Unknown ids count as ineligible.
  Selection still resets on every new server query, so cross-page ids cannot
  occur; the preview is an estimate, the server remains authoritative
  (per-item success/failure already reported by the endpoint).

## Device-local saved views (`FilterViews.tsx` + Cases/Desk/Finance)
- Server-persisted views already exist for the task queue (M38); these are the
  lightweight counterpart for URL-filter pages. Storage: per-device
  localStorage, namespaced per account exactly like display prefs
  (`dl.views:{sub}:{scope}` via `prefsUserSuffix`), 20-view cap, 60-char name
  cap, private-mode failures degrade to non-persistence (no throw).
- Applying a view only rewrites local filter state + URL; listings re-run with
  the same permission gates as manual filtering. No backend, no schema.

## Clinic activity timeline (`ClinicDetail.tsx`)
- Merges the three timestamped intel sections (recent cases, feedback, open
  tickets) newest-first, capped at 8. Pure presentation over already-fetched
  data — no new request. Dates use `formatDateTime` + `useDisplayPrefs`
  (timezone-correct like Audit).

# Feature 37 — LIMITATIONS.md

## Event sources

- **Case transitions** are fully covered (`CaseEvent` whitelist). Internal
  actions (task-created, line-added, handoffs, tickets, design pin/unpin) are
  intentionally excluded from the customer timeline; staff see them in
  internal diagnostics.
- **Production history is aggregate**: the domain has no persisted per-task
  transition history, so the timeline shows the real started/completed/blocked
  facts plus the append-only `case.operation-*` events, not a task title list
  (titles are internal and deliberately hidden).
- **Quality**: record and review approval/fail events are real; NCR/investigation
  details never appear (owned by Feature 34). Hold events appear only while a
  hold is active (released holds are history in the Quality domain, not
  re-projected here).
- **Shipment**: `TrackingRef` is operator-entered manual tracking; no carrier
  integration exists, so no carrier events are claimed.
- **Legacy cases**: rows created before event collection simply show fewer
  timeline entries; `CaseRevision` rows fill obvious gaps only. No history is
  invented.

## ETA

- Only Level A (published schedule). No calculated estimate algorithm exists
  (Level B); “unavailable” is returned honestly otherwise. Level C wording is
  used for the UI.
- ETA history comes from published schedule versions only; there is no
  separate persisted estimate history.

## Delay

- Detection sources: due-date passage, published plan beyond due date,
  shipment failure/return. Blocked tasks appear as status `Paused`, not as a
  delay episode. Material/equipment shortage delay sources are not projected
  (those domains publish no customer-safe event consumed here).
- Resolution notifications are materialized when the source condition
  disappears and the monitor/read evaluates the case.
- Notification channel: in-app only (no email/SMS provider configured); no
  provider delivery evidence is claimed.

## Realtime

- In-process SSE broker: single API instance. Multi-instance deployments need
  a shared backplane; the REST snapshot remains the reconciliation path so
  missed hints are always healed by refetch.
- Bounded buffers drop oldest hints under burst; refetch still reconciles.

## Timeline scale

- Source events are loaded per case and capped at 2000 in memory before
  cursor pagination; response pages are bounded (≤100). A DB-level per-source
  cursor is not implemented.

## Item-level production

- `ProductionTask` has no `CaseLineId` in this domain, so production progress
  is case-level; per-item production milestones are not fabricated (the UI
  says so explicitly).

## Multi-clinic membership

- A portal membership is scoped to exactly one clinic (`DentistPortalScope`).
  A practitioner in two clinics needs separate memberships and switches
  through the normal org/selection flow; per-clinic visibility is enforced
  per request regardless.

## Portal case list

- The portal case list still uses the internal Case status (Feature 36
  contract) plus attention flags; the full tracking summary (milestone, ETA,
  delay) is computed on the detail projection. A bulk list projection is not
  implemented.

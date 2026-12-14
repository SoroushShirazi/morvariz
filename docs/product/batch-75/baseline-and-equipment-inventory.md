# Batch75 — Baseline & Equipment Inventory (Phase 0)

## Batch74 reconciliation
`docs/product/batch-74/` does not exist in this worktree: Batch74 was never
executed here. Reconciliation outcome: nothing to preserve, no conflicts
possible. Portal-integration points in this batch therefore build only on
pre-existing portal contracts (verified separate `/portal/*` scope) or are
deferred with reasons. This is recorded, not assumed.

## Starting state
HEAD `bacb410` (detached), ~200 dirty entries (Batch72/73 intact), `:5173`
foreign (PID 17168, untouched). Batch73 delivered: isolated E2E stack,
85 real-E2E green, Kestrel repro, 499 backend tests green.

## Equipment domain (verified, not assumed)
- Entities: `Equipment` (Name/Model/Serial[UQ per org]/Location/Status/
  StatusReason/CreatedBy/RowVersion), `MaintenanceOrder` (EquipmentId logical
  Guid ref, no FK per ADR-0008; Title/Notes/DueDate real; Status Open→Done|
  Cancelled terminal; CloseNote mandatory 3–1000; ClosedBy/ClosedAt).
- Statuses: Equipment Active↔OutOfService→Retired(terminal); same-target
  transitions are no-ops; retired is terminal in every direction.
- Permissions: equipment.read/manage/retire, maintenance.execute;
  `downtime.record` defined but unused. Suspended org blocks all writes.
- Blind-404 cross-org; audit on every mutation; concurrency → 409.
- Deferred by design: calibration/OQ-S6, downtime windows, assignment guards,
  skill-gated assignment (comments only, no code).

## Capability classification (gap column = Batch75 work)
| Capability | Backend | UI | Tests | Gap → Batch75 |
|---|---|---|---|---|
| Registry list | ListAsync full list, Name-ordered | plain list, no filters | EquipmentTests + e2e | server q/status/location + UI filters/sort |
| Equipment detail | GetAsync | expandable card | e2e | creator/closer attribution, audit deep-link, copy-link |
| Status transitions | full state machine | dialogs | covered | keep; surface 409 honestly (already), no change |
| Maintenance schedule/complete/cancel | full + overdue cap 50 | per-machine forms | covered | keep; upcoming/calendar needs org-wide query (new) |
| Overdue worklist | ListOverdueAsync | section | covered | reuse in command center |
| Org-wide maintenance queue | MISSING | missing | missing | NEW bounded query (status/due range/cap) |
| Maintenance calendar | missing (DueDate real) | missing | missing | upcoming + month grid from DueDate only |
| Equipment↔production/inventory/assets/workbench/notifications | VERIFIED ABSENT | absent | n/a | document; navigation-only, no invented relations |
| Equipment files | no link mechanism | absent | n/a | check asset generic link; else defer with reason |
| QR access | no dependency | absent | n/a | check deps; else copy-link + mobile detail |
| Reports | none | none | none | status counts + CSV export |
| Global search | no q param | nav dest only | none | q param + palette group |
| Responsible user | CreatedBy/ClosedBy only | not shown | n/a | roster-resolved attribution |
| Downtime stats | no timestamps | n/a | n/a | forbidden (no data); document |
| Recurring/preventive | no policy | n/a | n/a | forbidden; document missing decision |

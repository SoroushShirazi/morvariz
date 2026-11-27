# Phase 33 Stage 6 — Cycle count and reconciliation

Status: **implemented and verified** on top of the existing movement ledger.

## Scope delivered

- `InventoryCountSession` and `InventoryCountLine` domain records.
- Location-wide, single-item and single-lot count scope.
- Expected-quantity snapshot derived from physical `StockMovement` rows.
- Draft → Counting → Review → Completed / Cancelled lifecycle.
- Blind count: API hides expected quantity and variance until review.
- Per-line counted quantity and variance reason.
- Submission requires every line to be counted.
- Approval requires `inventory.count.approve` and revalidates current on-hand
  against the snapshot. Any stock movement after the snapshot returns `conflict`
  and posts nothing.
- Each non-zero approved variance posts exactly one `Adjust` movement with an
  idempotency key and line link. Zero variance posts nothing.
- Read/list API with paging and status/location filters.
- Real frontend workspace tab with create/start/count/save/submit/approve/cancel
  and responsive variance table.
- Migration `M109_CycleCount`; no balance table added.

## Security

- `inventory.count.perform` for create/start/record/submit/cancel.
- `inventory.count.approve` for approval (separation from counting).
- `inventory.read` for reads.
- Service resolves tenant from membership; location/item/lot references are
  revalidated against the caller's organization.
- Tenant-isolation test verifies cross-tenant get/create denial and empty list.

## Tests and evidence

- Unit suite unchanged and passing.
- Integration `CycleCountTests` (4 passing):
  - full location count with -2/+2 variances → two `Adjust` movements → on-hand 8/7;
  - blind count hides ledger quantity until review;
  - stale snapshot after a late receipt returns `conflict` and posts no adjustment;
  - tenant isolation.
- Browser E2E `mp33-count-evidence.spec.ts`: UI create → start → count 8 of 10 →
  save → submit → review → approve → Completed; API balance returns 8.
- Screenshots: `inventory-count-create-en.png`, `inventory-count-variance-en.png`,
  `inventory-count-completed-en.png`.

## Remaining count gaps

- Count planning/templates and assigning multiple counters.
- Counting zero-stock items with no movement history.
- Live-operation cut-off/merge strategy (stale snapshots are rejected instead).
- Stored reconciliation projection/monitor (ledger remains authoritative).
- Count across multiple locations in one session.

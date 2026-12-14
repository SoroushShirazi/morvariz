# Phase 33 — Authorized lot disposal

Status: **implemented and verified** on top of the existing movement ledger.

## Scope delivered

- `InventoryDisposal` record with item/lot/location, quantity, base unit,
  reason, process reference, notes, movement link, actor and idempotency key.
- `POST /inventory-center/lots/{lotId}/dispose` with `inventory.adjust`.
- `GET /inventory-center/lots/{lotId}/disposals` with `inventory.read`.
- Disposal posts exactly one negative `Waste` `StockMovement` in the existing
  ledger. No balance field is edited.
- Quantity is converted through the approved item conversion rules and cannot
  exceed unreserved on-hand for that lot at that location.
- Reserved stock blocks disposal.
- Partial disposal keeps the lot usable; disposing the total remaining on-hand
  changes lot status to `Disposed`.
- `opKey` returns the existing disposal on replay; no duplicate movement.
- Lot detail UI section with location, quantity, reason, process reference,
  notes, disposal history and permission gating.
- Migration `M110_InventoryDisposal`.

## Security and authority

- `inventory.adjust` is required to dispose; `inventory.read` to list history.
- Tenant/lot/location references are revalidated server-side.
- Disposal does not release a quality hold or recall; those remain separate
  authorities.
- A normal user cannot dispose reserved stock or bypass the available-quantity
  guard.

## Tests and evidence

Integration `InventoryDisposalTests` (4 passing):

1. partial disposal keeps the lot with reduced on-hand; full disposal marks it
   `Disposed` and creates two negative Waste movements;
2. reserved stock cannot be disposed beyond unreserved availability;
3. `opKey` replay returns the same disposal and posts one movement;
4. disposal list is tenant-isolated.

Browser E2E: the lifecycle test disposes 5 pc from the accepted lot, sees the
recorded disposal row, and captures `inventory-disposal-en.png`; subsequent
quarantine/release/impact steps still pass.

## Remaining disposal gaps

- No separate multi-step disposal approval (request → approve → execute).
- No external destruction manifest/document asset link.
- No scrap/reclamation or recyclable-offcut model.
- No dedicated disposal analytics beyond lot trace/history.

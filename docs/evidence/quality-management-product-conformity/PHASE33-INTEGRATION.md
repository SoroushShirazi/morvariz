# Phase 33 — Inventory integration

Status: **operational for holds/lots; release does not yet evaluate Case material
lot holds.**

Phase 33 owns stock, lots, reservations, issues, consumption, returns, waste,
disposal and lot provenance. Quality owns lot acceptance/rejection/quarantine and
quality holds scoped to `InventoryLot`.

Existing integration:
- Lot quarantine creates an active QualityHold for the lot.
- Lot release requires `quality.override`.
- Phase 34 material readiness reads accepted/unexpired/unblocked lots.

Phase 35 does **not** directly change stock. Product release readiness currently
checks Case/Task holds, not every material Lot consumed by the Case; that
cross-domain check is a continuation item.

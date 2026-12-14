# Phase 33 — Quality and recall foundation

## Authority model

| Decision | Permission | Enforced in |
|---|---|---|
| Accept an incoming lot | `quality.inspect` | `InventoryIntelligenceService.AcceptLotAsync` |
| Reject a lot | `quality.inspect` | `RejectLotAsync` |
| Quarantine a lot | `quality.inspect` | `QuarantineLotAsync` |
| Release a quality hold | `quality.override` | existing `QualityHoldService.ReleaseAsync` |
| Re-release a lot for use | `quality.override` | `ReleaseLotAsync` |
| Return issued material to quarantine | `inventory.consume` + `quality.inspect` | `RecordIssueDispositionAsync` |
| Read lots, trace, impact | `inventory.read` | all read methods |

Inventory administration (`inventory.item.manage`) does **not** grant quality
authority. A quality officer does not automatically gain inventory
administration. Warehouse users cannot release a lot by editing status: the API
only exposes explicit accept/quarantine/reject/release commands with separate
permissions.

## Inspection and acceptance

- `InventoryItem.RequiresInspection` causes new lots to start
  `AwaitingInspection`.
- While awaiting inspection, the lot is physically on-hand but availability is
  zero and issue is rejected with `conflict`.
- Accepting requires `quality.inspect` and no active hold; it sets `Accepted`
  and appends the reviewer note to lot notes.
- Rejecting requires a 3–1000 character reason and sets `Rejected`.
- Awaiting-inspection lots cannot receive additional stock.

## Quarantine

Quarantine:

1. Requires `quality.inspect` and a reason.
2. Sets `InventoryLotStatus.Quarantined`.
3. Creates an `InventoryLot`-scoped `QualityHold` if none is active.
4. Leaves all physical movements and quantities intact.
5. Forces lot availability to zero.
6. Blocks issue, reservation, transfer and normal restock.

## Release

Release is intentionally split into two authoritative steps:

1. The Quality workflow releases the `QualityHold` (`quality.override`).
2. Inventory re-releases the lot (`quality.override`).

If the hold is still active, step 2 fails with a conflict. If another
independent restriction remains (rejected/recalled/disposed/expired), release
does not make the lot available.

## Expired and rejected material

- Expiry is evaluated at read and issue time using `ExpiryDate`.
- Rejected lots cannot receive stock or be issued.
- Restoring rejected material to available stock through a generic adjustment
  is not possible: lot-tracked items are blocked from generic adjustments.
- Disposal is **not implemented**; there is no disposal command, so rejected or
  expired lots cannot yet be formally disposed through the application.

## Recall foundation

Implemented:

- Lot-grain quality holds.
- Recall-impact read model (current stock, reserved, issued, consumed, returned,
  wasted, locations, issues, cases/tasks, holds, completeness notes).
- Immediate eligibility block when a lot is quarantined/held.
- Inventory report distinguishes reserved from consumed.

Not implemented:

- A `Recall` entity, recall number, initiating authority, source document,
  affected serial/lot range, risk classification, required action or approval.
- Recall workflow states (draft/submitted/approved/active/investigating/
  contained/disposition/closed/reopened).
- Automatic containment of in-transit stock (no in-transit model).
- Notifications to affected roles.
- Automatic production cancellation or product-defect decisions (intentionally
  outside inventory).

The impact endpoint is a truthful foundation: it reports what is known and
labels missing links as unknown. It must not be presented as a complete recall
case management system.

# Phase 32 integration — Equipment Intelligence Center

Status: **partial real integration already exists in the current worktree.**
Phase 32 was implemented before this Phase 33 slice (contrary to the phase prompt's
historical report). Phase 33 did not create a second equipment maintenance model.

## Existing integration

`EquipmentCenterService.AddMaintenancePartAsync`:

- requires `maintenance.execute` and `inventory.read`
- loads the inventory item in the caller's tenant
- loads an existing `StockMovement`
- accepts only movements of type `Consume` or `Waste`
- verifies item, unit, lot and movement quantity
- stores `EquipmentMaintenancePart` with `StockMovementId`, item, quantity, unit,
  lot and note
- prevents the same movement from being referenced twice by a work order

This means Phase 32 references the authoritative inventory movement; it does not
maintain its own stock balance.

## Phase 33 gap

Phase 33 material issue uses the new `Issue` movement and a `MaterialIssue`
record. Phase 32 currently accepts only legacy `Consume`/`Waste` movements, so it
cannot yet reference an `Issue`/`MaterialIssue` produced by the new workspace.

## Future contract (not implemented)

Add a nullable `MaterialIssueId` to maintenance part usage and allow:

```
Maintenance work order → MaterialIssue (Issue/Return/Waste) → StockMovement
```

The maintenance order should reference the issue, not recompute stock. Unused
parts must be returned through the Phase 33 return workflow; waste through the
waste disposition. Equipment must never create a parallel balance.

No maintenance-order table was added for this purpose; the existing Phase 32
work order is authoritative.

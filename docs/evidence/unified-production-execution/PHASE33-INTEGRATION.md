# Phase 33 — Inventory integration

Status: **partial read integration; material readiness is operational and tested.**

Verified: Phase 33 item catalog, lots, conversions, issue/consumption/return/
waste, disposal, counts and traceability exist (M108–M110).

## Operational behavior

- Phase 34 displays actual material movements only when an existing
  `ProductionOperation.MovementId` resolves to an `inventory.StockMovement`.
- It never labels a reservation or issue as consumption.
- It does not post receipts, reservations, issues, consumption, returns, waste,
  disposal or counts.
- Material readiness now reads the production-owned `ProductionMaterialRequirement`
  source and the authoritative Inventory APIs: balances, lots, reservations and
  issues. Shortage and ineligible lots block readiness.
- No requirement recorded → Preparation NotApplicable; Execution Unknown.
- The workspace shows required/available/reserved/issued quantities, eligible lot
  count and reservation/issue identities. A reservation is never shown as
  consumption.

## Requirement source

The planned requirement is owned by production/planning (`ProductionMaterialRequirement`,
M111), not Inventory. It carries item, quantity, unit, lot policy, task/case and
status. There is no BOM explosion, operation-level quantity, substitution model
or automatic reservation yet.

## Not implemented

- No material reservation/issue command from the workbench.
- No automatic consumption link.
- No Phase 33 event consumer; readiness re-reads live source facts.



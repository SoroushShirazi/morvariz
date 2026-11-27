# Business Rule Ownership Map

Classification: VERIFIED (single owner each; Api/Domain enforce nothing)

- Case transitions: `CaseService` alone (Draft→Submitted→Accepted/Rejected→Completed/Cancelled + line cancel + assign; post-accept immutable revisions). Api: zero status enums. Domain: zero transition logic (enums only).
- ProductionTask: `ProductionService` alone (Open→InProgress→Blocked→Completed/Cancelled + reassign/bulk guards + parent/subtask rules). Cross-service `CaseStatus` reads (shipment/inventory/finance/asset/preflight/chart/portal) are preconditions, not duplicate transitions.
- Design handoff/approval: `DesignApprovalService` (immutable version snapshot + explicit pin) + `DesignRevisionService` (Open→Resolved/Rejected terminal). Status never changes case workflow.
- Rework: `ProductionService.CreateReworkAsync` (Fail-only, idempotent per `SourceInspectionId`).
- QC: `ProductionService.RecordInspectionAsync` (Accepted-only, Fail-needs-reason, append-only) + `QualitySummary`/`PendingInspections` reads. Checklist/version/override/pin rules live in the same service; no second QC engine.
- Asset version selection: `DigitalAssetService` (supersedes chain, identical-SHA reject, successor-exists conflict) + `StudioService`/`DesignApprovalService` link-requirement checks.
- Manufacturing prerequisites: `ShipmentService.TransitionAsync` single funnel (one-live-per-case UQ); equipment maintenance Open→Done/Cancelled in `EquipmentService`.
- Inventory reservation: `InventoryService` serializable allocation (OpKey, race re-read, ledger with `ReservationId`); reservation ≠ consumption preserved (Consume/Waste separate, receipt-match never posts stock).
- Subscription/entitlement: no rules exist (no engine) — correctly absent.
- Automation permissions: no engine — correctly absent.
- Organization suspension: `EnsureWritableAsync` in 15 original + 5 Batch-52 + 1 Batch-57 (`AddNoteAsync`) guarded services; reads preserved; HR/identity admin intentionally unguarded (recovery rationale documented).

Batch 57 fix: `CaseService.AddNoteAsync` was the single mutating gap in an otherwise fully guarded service — fixed + regression test (same REQ-ORG-01 pattern).

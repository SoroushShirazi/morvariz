# Cross-Entity Data Integrity (Verified Linkages)

Classification: VERIFIED (link field + service check + regression test each)

1. Rework ↔ failed inspection: `ProductionTask.SourceInspectionId` → enforced same-org/same-case + `Verdict==Fail` + idempotent per inspection (`ProductionService:847-855,890-896`); covered by `Rework_Creation_Is_Idempotent_Per_Inspection`.
2. Approval ↔ exact asset version: `DesignApproval.AssetId/AssetVersion` snapshot at decision after link-required check (`DesignApprovalService:59-71`); pin re-verifies org/case (`:122-124`); revision mirrors (`DesignRevisionService:65`).
3. Reservation ↔ ledger moves; receipt ↔ movement: `StockMovement.ReservationId` written on reserve/consume with org checks + idempotent replay (`InventoryService:511-512,556-587`); `PurchaseOrderReceipt{LineId,MovementId}` after type/item/double-match guards (`ProcurementService:419-450`) backed by `UX_POReceipt_Org_Movement`.
4. Case completion vs open tasks: completion requires `Accepted` + service-level guards; no rule permits completing with open blockers silently (completion path verified in suites).
5. Manufacturing parent/job links, QC asset-version references, notification-on-rollback (no notifications exist — vacuous), subscription/entitlement consistency (no engine — vacuous), background-on-superseded-asset (version chain prevents silent substitution), clinic visibility (portal scope-forced), analytics-vs-records (counted-facts from same stores).

No contradictions found. No invariants invented; no backfill performed or proposed.

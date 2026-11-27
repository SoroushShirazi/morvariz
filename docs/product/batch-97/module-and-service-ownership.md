# Module & Service Ownership (Batch97)

Single owner per operation (verified by endpoint→service→store chains):

- Cases: CaseService (lifecycle), ProductionService (tasks, 28 methods — largest, flagged for future split but cohesive: task lifecycle + assignment + bulk transition), ManufacturingService (traveler ops), DesignHandoffService, QualityObservationService, CaseOperationsService (overview composition), Preflight/Chart (read models).
- Finance: FinanceService (quotes/invoices/payments/forecast) — invoice immutability enforced (Issued rows never mutated; credit/refund paths separate).
- Inventory/Procurement: InventoryService (ledger + reservations), ReceivingService (match-only receipts), SupplyServices (governance/maps), DemandOutlook (estimates labeled).
- Quality: Template (versioned), NCR (grounded in Failed inspections), Investigation/CAPA (SoD: different person verifies), Hold (export gate), Genealogy (read-only).
- Identity: Auth (credentials), Membership (status/roles), Organization (org/branch + EnsureWritable), Role (permission catalog gate).
- Integration/Partners: PartnerService (lifecycle), PartnerApiService (+entitlement gate), Subscription/Delivery/Callback (webhooks, simulated dispatch), Exchange/Job services (file-based connectors).
- SaaS: Tenant (registry/lifecycle), Subscription (revisions), Entitlement (plan+override), Usage (live meters), Export (manifests).
- Cross-cutting: Audit (redacted outbox writer), Ops (read-only health), Notification (recipient-pinned), Enterprise (overview composition), Workbench/Overview (read-only compositions).

Dependency direction: Api → Application → Domain; Infrastructure → both (stores). No cycles detected (arch tests 8/8). Transaction ownership: service per use-case with single `uow.SaveChangesAsync` + audit in same UoW where domain events matter.

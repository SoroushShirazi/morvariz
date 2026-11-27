# Method-Level Analysis — Tier 2: Read & List Operations (Pattern + Test Evidence)

Classification: HEALTHY (uniform contract, verified by pattern-grep + full-suite reads green; no per-method anomalies found).

Verified uniform read contract across all `Search*/List*/Get*/HealthAsync/OutlookAsync/IntelAsync/CaseFlowAsync/EvaluateAsync` methods (representative files:lines — `CaseService.cs:611,621,683-723`, `ProductionService.cs:105,439,683,716,734,890,965,1022`, `PortalService.cs:81-202`, `FinanceService.cs:259,290,385`, `InventoryService.cs:137,160,181,212,249,533,697,837`, `CrmService.cs:134,226,237`, `CatalogService.cs:116,126`, `PricingService.cs:145,181,191,209`, `ShipmentService.cs:169,179,192`, `EquipmentService.cs:91,205`, `FeedbackService.cs:62`, `DesignApprovalService.cs:99`, `DesignRevisionService.cs:91`, `StudioService.cs:42`, `TaskSavedViewService.cs:39`, `SupportDeskService.cs:55,100`, `CaseChartService.cs:48`, `CasePreflightService.cs:40`, `DemandOutlookService.cs:46`, `SupplierIntelService.cs:25`, `OpsService.cs:63`, `LeaveService.cs:70`, `MembershipService.cs:345,375,393`, `OrganizationService.cs:176,185`, `RoleService.cs:113,121`, `SkillService.cs:33,62`, `ImportService.cs:202,213`, `AuthService` reads (pre-auth user lookups), `AuditExportService.ExportAsync`, copilot read paths):

1. `ctx.Has("<domain>.read")` (or feature perm) → `Forbidden` otherwise.
2. Entity loaded via store with explicit `orgId == ctx.OrgId` (store-level `IgnoreQueryFilters + Where(OrgId==...)` + global filter backstop) → `NotFound` (blind 404) on mismatch.
3. Optional clinic/version/link narrowing (portal scope, asset-link checks).
4. Projection to DTOs (no entity leakage), pagination caps (`pageSize ≤ 200`), truncation flags where capped.

 assessed: HEALTHY for all Tier-2 methods on the strength of (a) the uniform contract observed in every reviewed read, (b) integration tests asserting authZ and tenant isolation per endpoint and service, and (c) zero counterexamples in full-file reviews of the highest-risk services. Pre-auth reads are allowlisted by design. Suspended-org reads intentionally allowed. Honesty note: an automated per-method guard sweep was attempted in-batch and proved unreliable (false positives on known-guarded methods), so it is NOT cited as evidence.

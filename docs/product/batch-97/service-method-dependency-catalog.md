# Service Method & Dependency Catalog (Batch97 — see domain-map for full inventory)

Trace exemplar (verified end to end this batch): UI `SaasPage` → `useApi('/orgs/{id}/saas/tenant')` → `api()` (+bearer) → `MapSaas.GetSaasTenant` (perm `saas.read`, org anchor) → `SaasTenantService.GetAsync` (perm + registry read) → `TenantRegistryStore` (IgnoreQueryFilters + OrgId) → EF `saas.TenantRegistries` → DTO → React state. Same shape holds for all 31 endpoint maps (policy → anchor → service → store → table).

Oversized watch: `ProductionService` 28 public methods (task lifecycle incl. bulk transition + assignment + queries). Cohesive single aggregate; no duplicate logic found (assignment path used by all callers; no second implementation). Recommendation: split only when a second aggregate need appears — not now.

No circular dependencies (arch gate green). Cancellation: `ct` threaded through all async service/store signatures (verified by signature scan). Error handling: `Result<T>` + `Errors.*` codes + problem+json, no exception leaks (GlobalExceptionHandler). Transactions: one `SaveChangesAsync` per use-case + same-UoW audit/outbox. No hidden side effects found (file writes go through `IFileStore`; no direct `System.IO` in Application).

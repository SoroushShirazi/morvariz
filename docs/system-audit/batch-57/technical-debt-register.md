# Technical Debt Register (Evidence-Linked, Owner + Complexity Labeled as Estimates)

Classification: POTENTIAL/INFORMATIONAL (no severity inflated) — estimates, not commitments.

| ID | Debt | Evidence | Impact if left | Owner (proposed) | Complexity (est.) | Timing |
|---|---|---|---|---|---|---|
| D1 | ProductionService breadth (15 deps) | `ProductionService.cs:87` | Harder onboarding; no behavior risk (coherent) | Platform | M (extract summaries/queries first) | Opportunistic |
| D2 | PortalService 14 deps incl. 3 concrete services | `PortalService.cs:48-61` | Test setup cost; no cycle (Scoped) | Platform | S (port abstractions) | Opportunistic |
| D3 | Service-to-service concrete deps (Import→Catalog, Exception→Feedback, Auth→Otp) | cited files | Same as D2 | Platform | S | Opportunistic |
| D4 | `UserAccounts` ct non-forwarding | `Stores.cs` wrappers | Cancellation latency on identity calls only | Platform | XS | Next touch |
| D5 | OutboxWriter immediate-save vs "callers save once" comment | `OutboxWriter.cs` vs header | Doc/code mismatch only (behavior correct) | Platform | XS (comment fix) | Next touch |
| D6 | Missing covering indexes (RoleGrant/RolePermission/PriceListItem) | Configurations | Fine at measured volume; revisit at 100× | Platform + staging data | S (measure first) | When measured |
| D7 | `UX_Organization_Name` global uniqueness | `IdentityConfigurations.cs:162` | Cross-org name collision 409 (display labels) | Product (name vs code decision) | S | If user pain reported |
| D8 | No OTLP exporter / `ShutdownTimeout` unset / no read replicas / no fairness scheduler / no AV / no CSP-HSTS | Prior batches | Operational ceilings, all gated | Product/Ops | M–L each | Per roadmap |
| D9 | E2E not re-runnable here; no live multi-instance/fault-injection runs | Environment limits | Residual unproven paths (documented, not hidden) | Platform + staging | M | With staging |

Preferences are not debt: nothing here was "cleaned up" for appearance (Batch 57 changed only the guarded method + test).

# Dependency Rules — Morvariz (derives from ADR-0002/0003/0008)

These rules are executable, not a review checklist. The gate is:

```powershell
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj -m:1
```

`DependencyRuleTests` + `TokenStorageContractTests` (10 cases) are the original
M03 gate. `LayerBoundaryTests`, `ModuleBoundaryTests`, `PlacementRuleTests` and
`HygieneRuleTests` are the enforceable expansion. `KnownBoundaryViolationTests`
is intentionally red today; every failure there is listed under
[Known violations](#known-violations-2026-11-23).

## Rules and enforcement

| # | Rule | Test | Status |
|---|---|---|---|
| 1 | Domain references only the BCL: no Application/Infrastructure/Api, EF Core, ASP.NET Core, `Microsoft.Extensions.*` host packages, `System.Data.SqlClient`/`Microsoft.Data.SqlClient`. Domain csproj has no package or project references. | `LayerBoundaryTests.Domain_must_not_depend_on_outer_layers_or_infrastructure_packages` | PASS |
| 2 | Application references Domain only: no `DentalLab.Infrastructure`, `DentalLab.Api`, EF Core, or `Microsoft.AspNetCore.*`. `Microsoft.Extensions.Options` is allowed. | `LayerBoundaryTests.Application_must_not_depend_on_infrastructure_ef_or_aspnetcore` | PASS |
| 3 | Api endpoint types (`DentalLab.Api.Endpoints`) never reference `OperationsDbContext`, EF Core, a SQL client, or raw-SQL APIs. Source scan of `src/DentalLab.Api/Endpoints/**` is the second lock. | `LayerBoundaryTests.Api_endpoints_must_not_open_a_DbContext_or_execute_raw_sql` | PASS |
| 4 | Domain contains no `*Service` orchestration classes; Infrastructure contains no `*Policy`/`*Rule`/`*Eligibility`/`*Pricing`/`*Discount`/`*Quota`/`*Decision` business-rule classes that are not EF configurations. Infrastructure never references Api. | `LayerBoundaryTests.Domain_must_not_contain_service_orchestration_classes`, `LayerBoundaryTests.Infrastructure_must_not_contain_business_policy_classes_that_shadow_Application`, `LayerBoundaryTests.Infrastructure_must_not_reference_the_Api_or_presentation_layer` | PASS |
| 5 | Application is a modular monolith: each `DentalLab.Application.<Module>` may reference only the curated matrix below, the shared kernel, Domain, and the BCL. Every allowed edge must still be real. | `ModuleBoundaryTests.Application_modules_may_only_reference_the_curated_matrix`, `ModuleBoundaryTests.Curated_matrix_edges_must_be_real` | PASS |
| 5b | Cross-module store access is through interfaces: Application members never take a concrete `*Store` class, and Application never references `DentalLab.Infrastructure.*.Stores`. | `ModuleBoundaryTests.Application_must_not_reference_infrastructure_store_implementations`, `ModuleBoundaryTests.Application_members_must_use_port_interfaces_not_store_classes` | PASS |
| 6 | Public `*Endpoints` types live in `DentalLab.Api.Endpoints`; every `I*Store`/`I*Port` lives in `DentalLab.Application.*`; Domain has no `*Dto`/`*ViewModel`. | `PlacementRuleTests.*` | PASS |
| 6b | Module-local ports live in a `Ports` namespace (the stricter convention behind rule 6). | `KnownBoundaryViolationTests.Ports_must_live_in_a_Ports_namespace` | FAIL — 9 known ports |
| 7 | No public `async void` in Application/Infrastructure; all four layer projects enable nullable reference types; hand-written code does not `#nullable disable`. | `HygieneRuleTests.*` | PASS |
| 8 | Api endpoints use Application contracts, not Domain entities; endpoints do not resolve services from `HttpContext.RequestServices`; Application does not create DI scopes. | `KnownBoundaryViolationTests.Api_endpoints_must_not_expose_Domain_entities`, `...Api_endpoints_must_not_resolve_services_from_HttpContext`, `...Application_must_not_create_DI_scopes` | FAIL — known violations below |

## Module matrix

The authoritative matrix is the `AllowedModuleEdges` dictionary in
`tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs`. Every key and target
is checked against the actual module list, and an unused edge fails
`Curated_matrix_edges_must_be_real`. To add a cross-module dependency, add the
edge deliberately; the test is the review gate.

Shared kernel available to every module:

`Audit`, `Common`, `Events`, `Identity`, `Outbox`, `Persistence`, `Queue`,
`Tenancy`.

Curated non-shared edges (2026-11-23):

| Module | May reference |
|---|---|
| AI | Cases, Documents, Equipment, Files, Forecasting, Inventory, KnowledgeAssistant, Ops, Quality, QualityIntelligence, Workflows |
| Analytics | Cases, Crm, Dispatch, Enterprise, Feedback, Finance, Inventory, Notifications, Procurement, Quality |
| Automation | Cases, Notifications |
| Branding | Files |
| Cases | Catalog, Crm, Dispatch, Enterprise, Equipment, Files, Finance, Integration, Inventory, Notifications, Portal, Quality, Studio |
| Catalog | Crm |
| Commercial | Cases, Catalog, Crm |
| Comparison | Cases, Files, Mesh, Reviews, Studio |
| Crm | Cases, Catalog, Dispatch, Enterprise, Feedback, Files, Finance |
| Delivery | Notifications, Saas |
| Dispatch | Cases, Crm, Integration, Quality |
| Documents | Cases, Catalog, Equipment, Files, Inventory, Knowledge |
| Enterprise | Cases, Crm, Dispatch, Equipment, Finance, Inventory, Knowledge, Procurement, Quality, Scheduling |
| Equipment | Enterprise, Files, Inventory, Scheduling, Workforce |
| Exceptions | Cases, Dispatch, Feedback, Finance, Inventory |
| Feedback | Cases, Crm, Dispatch |
| Files | Cases |
| Finance | Cases, Commercial, Crm, Integration |
| Governance | Equipment, Knowledge, Procurement, Quality, Workforce |
| Identity | Branding, Crm, Delivery, Saas |
| Import | Catalog |
| Intake | AI, Cases, Files |
| Integration | Cases, Catalog, Crm, Dispatch, Equipment, Files, Finance, Quality, Saas |
| Inventory | Cases, Procurement, Quality |
| Knowledge | Catalog, Equipment, Files, Inventory |
| KnowledgeAssistant | Documents, Files, Knowledge |
| Mesh | Files |
| Onboarding | Cases, Crm, OrgStructure, Workflows |
| Portal | Cases, Catalog, Crm, Dispatch, Enterprise, Files, Intake, Notifications, Quality, Reviews, Scheduling |
| Procurement | Inventory, Knowledge |
| ProductionExecution | Cases, Enterprise, Equipment, Inventory, Quality, Scheduling |
| Quality | Cases, Catalog, Crm, Dispatch, Equipment, Files, Integration, Inventory, Studio |
| QualityIntelligence | Quality |
| Reviews | Cases, Comparison, Crm, Files, Mesh, Notifications, Portal, Studio |
| Saas | Notifications |
| Scheduling | Enterprise |
| Search | Cases, Crm |
| Studio | Cases, Files, Mesh |
| Workbench | Cases, Notifications |
| Workflows | AI, Notifications |
| Workforce | Cases, Equipment, Knowledge, Notifications |

## Known violations (2026-11-23)

These are real code defects. The tests below are intentionally failing; do not
weaken a rule or skip the test to turn the suite green. Fix the call site and
remove the entry.

### 1. Ports outside a `Ports` namespace — 9

`KnownBoundaryViolationTests.Ports_must_live_in_a_Ports_namespace`

| Type | Namespace | Location |
|---|---|---|
| `IProductionVisualizationStore` | `DentalLab.Application.Cases` | `src/DentalLab.Application/Cases/ProductionVisualization.cs:116` |
| `IDeliveryMessageStore` | `DentalLab.Application.Delivery` | `src/DentalLab.Application/Delivery/DeliveryLifecycle.cs:177` |
| `IDeliveryReceiptStore` | `DentalLab.Application.Delivery` | `src/DentalLab.Application/Delivery/DeliveryLifecycle.cs:201` |
| `IDeliverySuppressionStore` | `DentalLab.Application.Delivery` | `src/DentalLab.Application/Delivery/DeliveryLifecycle.cs:207` |
| `IDeliveryAdminStore` | `DentalLab.Application.Delivery` | `src/DentalLab.Application/Delivery/DeliveryLifecycle.cs:225` |
| `IDeliveryLogStore` | `DentalLab.Application.Delivery` | `src/DentalLab.Application/Delivery/DeliveryLogStore.cs:15` |
| `IFileStore` | `DentalLab.Application.Files` | `src/DentalLab.Application/Files/IFileStore.cs:16` |
| `IOrgStructureStore` | `DentalLab.Application.OrgStructure` | `src/DentalLab.Application/Organization/IOrgStructureStore.cs:7` |
| `IWorkflowStore` | `DentalLab.Application.Workflows.Engine` | `src/DentalLab.Application/Workflows/Engine/IWorkflowStore.cs:8` |

Note: `IOrgStructureStore` is also in a folder (`Organization`) that does not
match its namespace (`OrgStructure`).

### 2. Api endpoints expose Domain entities — 2

`KnownBoundaryViolationTests.Api_endpoints_must_not_expose_Domain_entities`

| Endpoint helper | Domain type | Location |
|---|---|---|
| `CaseEndpoints.ToTaskEntityDto` | `DentalLab.Domain.Cases.ProductionTask` | `src/DentalLab.Api/Endpoints/CaseEndpoints.cs:1196` |
| `CaseEndpoints.ToTicketEntityDto` | `DentalLab.Domain.Cases.SupportTicket` | `src/DentalLab.Api/Endpoints/CaseEndpoints.cs:1258` |

### 3. Api endpoints use the request service locator — 2 call sites, 4 lines

`KnownBoundaryViolationTests.Api_endpoints_must_not_resolve_services_from_HttpContext`

| Location | Use |
|---|---|
| `src/DentalLab.Api/Endpoints/PartnerEndpoints.cs:260` | `IntegrationActivityService.LogAsync(http.RequestServices, ...)` |
| `src/DentalLab.Api/Endpoints/PartnerEndpoints.cs:271` | `http.RequestServices.GetRequiredService<PartnerCredentialService>()` |
| `src/DentalLab.Api/Endpoints/PartnerEndpoints.cs:357` | `IntegrationActivityService.LogAsync(http.RequestServices, ...)` |
| `src/DentalLab.Api/Endpoints/PartnerEndpoints.cs:363` | `http.RequestServices.GetRequiredService<PartnerCredentialService>()` |

### 4. Application creates DI scopes / resolves services manually — 2 files, 7 lines

`KnownBoundaryViolationTests.Application_must_not_create_DI_scopes`

| Location | Use |
|---|---|
| `src/DentalLab.Application/Integration/IntegrationActivityService.cs:63-64` | `services.CreateScope()` + `GetRequiredService<IntegrationActivityService>()` |
| `src/DentalLab.Application/Saas/SaasBillingService.cs:179-180` | `scopes.CreateScope()` + `GetRequiredService<SaasBillingService>()` for the contention path |
| `src/DentalLab.Application/Saas/SaasBillingService.cs:269-271` | `scopes.CreateScope()` + `GetRequiredService<ISaasBillingEventStore>()` / `IUnitOfWork` for the failure path |

## Previously documented rules (unchanged)

| From → To | Allowed | Notes |
|---|---|---|
| Api → Application (+ Contracts only if created per ADR-0002) | yes | DTO mapping + policy declaration only; no business rules, no EF |
| Application → Domain | yes | use cases orchestrate ARs; permission + tenant checks here |
| Infrastructure → Application, Domain | yes | implements ports (EF, stores, relay, jobs, adapters) |
| Domain → anything above | NO | BCL + language only; no ASP.NET/EF/JSON-provider deps |
| Module A → Module B internals | NO | via B's Application contract + IDs + events only (INV-002) |
| Any → cross-schema tables | NO | migration grep + review (ADR-0008) |
| Application → Identity.EF stores | NO | via `ICurrentPrincipal`/`IMembershipResolver` ports (ADR-0005) |
| Tests: ArchitectureTests → all | yes | the enforcer; UnitTests → Domain/Application only |

Module layout per bounded context: `Domain.<Module>` namespaces/folders (single Domain project initially;
split ONLY on measured pain with an ADR), `Application.<Module>` handlers, `Infrastructure.<Module>` mappings.
Shared kernel: FORBIDDEN as an entity bag — only true primitives (tenantId, audit columns, result/error,
pagination, clock) in a tiny `Common` area, each addition reviewed. Review gate: every PR touching a new
project/dependency answers "why not existing?" (ADR-0002).

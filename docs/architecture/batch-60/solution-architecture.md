# Solution Architecture (Verified from `.slnx` + `.csproj` Files)

Classification: VERIFIED (all edges read from project files in-batch)

## Projects (4 production + 3 test in `DentalLab.slnx`; 1 drill project exists on disk, outside the solution)

| Project | Responsibility | May reference | Referenced by | Key namespaces / contents |
|---|---|---|---|---|
| `DentalLab.Domain` | Entities, enums, `Result`/`Error`, `IClock`; no behavior, no persistence | NOTHING (verified: no ProjectReferences) | Application, Infrastructure (transitively), all test projects | `Organization/`, `Identity/`, `Cases/`, `Files/`, `Finance/`, `Inventory/`, `Common/` |
| `DentalLab.Application` | 38 services + ports (store contracts), `IAiProvider`, `IAi*` helpers, `IOutboxWriter`, `IJobQueue`, `ITenantScope` | Domain + `Microsoft.Extensions.Options` ONLY (verified) | Infrastructure, Api, UnitTests, IntegrationTests | `Cases/ (+Ports/)`, `Identity/ (+Ports/)`, `AI/`, `Audit/`, `Ops/ (+Ports/)`, `Files/`, `Finance/`, `Inventory/`, `Crm/`, `Dispatch/`, `Equipment/`, `Procurement/`, `Studio/`, `Portal/`, `Import/`, `Exceptions/`, `Feedback/`, `Queue/`, `Outbox/`, `Tenancy/`, `Events/` |
| `DentalLab.Infrastructure` | EF Core stores, `OperationsDbContext` + 53 query filters, outbox/job workers, file store, JWT, senders, health checks, AI local provider | Application + EF Core SqlServer/Design, Identity EF, Hosting, HealthChecks, Options.DataAnnotations, SkiaSharp/HarfBuzz | Api, IntegrationTests | `Persistence/` (DbContext, Configurations ×14, Entities, Migrations 38 + snapshot), `Processing/` (`JobRunner`, `OutboxRelay`, `Registries`), `Identity/Stores` (`EfUnitOfWork`), `Files/`, `Finance/`, `Audit/`, `AI/`, `Tenancy/`, `Health/`, `Diagnostics/`, module `*/Stores/` |
| `DentalLab.Api` | Composition root: middleware pipeline, 18 endpoint files, DTOs/validators, authN/Z wiring, health + `--migrate` + SPA fallback | Application + Infrastructure (verified: NO direct `DbContext`/`DbSet`/`SaveChanges`/EF Core usage; single `using Persistence` for `DatabaseFailureClassifier` only) | IntegrationTests, ArchitectureTests | `Endpoints/` ×18, `Authorization/` (`PermissionAuthorization`), `Middleware/` (CorrelationId, MembershipScope, NotFoundProblem, SecurityHeaders), `Errors/`, `Identity/` (AuthCookies, ValidationFilter, Validators, Dtos), `Localization/`, `RateLimiting/`, per-module DTO/Validator slices |
| `DentalLab.UnitTests` | 77 unit tests (pure logic, no DB) | Domain, Application | — | `AiOutputValidatorTests`, `AuditExportServiceTests`, `FileNameSanitizerTests`, etc. |
| `DentalLab.IntegrationTests` | 366 integration tests (real SQL Test DB, ApiFactory in-process host) | Api, Application, Infrastructure (+ TestSdk, Respawn, SqlClient) | DrillTests | All `*Tests.cs` incl. `StabilizationRegressionTests` (4), `SecurityAssuranceTests` (6), `ScaleMeasurementTests` (4), `AiCopilotTests` (6) |
| `DentalLab.ArchitectureTests` | 8 arch-gate tests (NetArchTest) | Api, Application, Domain, Infrastructure (analysis only) | — | `DependencyRuleTests`, `TokenStorageContractTests` |
| `tests/DentalLab.DrillTests` (NOT in slnx — deliberate) | 2 drill-only tests (Batch 58), env-gated | IntegrationTests project | — | `Drill58Tests.cs` |

## Dependency graph (Mermaid — every edge verified above)

```mermaid
graph TD
    Domain["DentalLab.Domain<br/>(entities, Result, no refs)"]
    Application["DentalLab.Application<br/>(38 services + ports)"]
    Infrastructure["DentalLab.Infrastructure<br/>(EF stores, workers, files, JWT)"]
    Api["DentalLab.Api<br/>(composition root, endpoints)"]
    UnitTests["UnitTests (77)"]
    IntegrationTests["IntegrationTests (366)"]
    ArchTests["ArchitectureTests (8)"]
    DrillTests["DrillTests (2, outside sln)"]

    Domain --> Application
    Application --> Infrastructure
    Application --> Api
    Infrastructure --> Api
    Domain --> UnitTests
    Application --> UnitTests
    Api --> IntegrationTests
    Application --> IntegrationTests
    Infrastructure --> IntegrationTests
    Api --> ArchTests
    Application --> ArchTests
    Domain --> ArchTests
    Infrastructure --> ArchTests
    IntegrationTests --> DrillTests
```

Direction note: arrows point from dependency *toward* dependent (A → B means "B references A"). No cycles exist (build order + arch tests enforce it). Domain has zero package references (not even logging). Application references exactly one NuGet package (`Microsoft.Extensions.Options`). EF Core lives ONLY in Infrastructure. The API references Infrastructure only for composition (DI setup, failure classifier) — never for queries.

# Backend Dependency Graph (Batch101)

Domain ← Application ← Infrastructure (implements ports) ← Api composes (root only). Forbidden: Domain/Infrastructure, Application/Infrastructure, Application/EF (NEW rule), Api/EF, Api/OperationsDbContext (NEW rule) — all green 10/10. No cycles (NetArchTest). Composition root: `InfrastructureServices.AddDentalLabInfrastructure` (scoped stores/services; singletons: scope, clock, senders, registry, relay+runner with per-batch scopes). No service-locator, no duplicate registrations, no scoped-in-singleton (verified ctors use `IServiceScopeFactory`).

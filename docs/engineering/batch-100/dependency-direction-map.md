# Dependency Direction Map (Batch100 — traced, enforced by tests)

Domain → nothing (framework only). Application → Domain only (arch test). Infrastructure → Application + Domain (stores implement ports; `DentalLab.Infrastructure` referenced by Api ONLY at composition root: `AddDentalLabInfrastructure` in Program.cs:25, plus failure-classifier use in GlobalExceptionHandler:12 — both legitimate, documented). Api → Application + Infrastructure(root only); Api → EF Core banned (test); Api → OperationsDbContext banned (Batch100 test, verified zero refs). Tests → all (harness only).
Cross-layer leaks found: none. `IgnoreQueryFilters` appears ONLY in Infrastructure stores (each re-pins OrgId) — new Batch100 rule bans it from Application (verified zero hits before adding the rule).

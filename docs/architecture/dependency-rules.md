# Dependency Rules — Morvariz (derives from ADR-0002/0003/0008)

Allowed references (build-enforced in M03 via NetArchTest + project references):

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
split ONLY on measured pain with ADR), `Application.<Module>` handlers, `Infrastructure.<Module>` mappings.
Shared kernel: FORBIDDEN as an entity bag — only true primitives (tenantId, audit columns, result/error,
pagination, clock) in a tiny `Common` area, each addition reviewed. Review gate: every PR touching a new
project/dependency answers "why not existing?" (ADR-0002).

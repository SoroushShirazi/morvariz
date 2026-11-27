# ADR-0001 — Modular Monolith (no microservices)

- **Status:** Accepted · **Date:** 2026-10-19 · **Grounding:** Master Prompt §2.3 (default) + owner-confirmed C-5.
- **Context/Problem:** 22 bounded contexts must ship as one coherent backend with strict module ownership,
  without the operational cost of distribution (no K8s/Kafka in this environment, single SQL Server 2019 host).

## Options
1. Modular monolith, one deployment, schema-per-context in a single database.
2. Microservices per context with separate databases.
3. Layered monolith without module boundaries (big ball of mud risk).

## Pros/Cons
- Opt1: + single transaction/outbox scope, + one deployable, + refactorable boundaries; − needs discipline (arch tests) to stay modular.
- Opt2: + independent scaling/deploy; − network+consistency overhead, 22 pipelines, unjustified at this scale/team.
- Opt3: + fastest day one; − boundary erosion, cross-table coupling (violates INV-002).

## Decision (proposal→accepted basis)
Option 1. One ASP.NET Core deployment; code modules per bounded context; ownership enforced by
dependency rules (ADR-0002/0003), schema separation + FK policy (ADR-0008), and architecture tests (M03).

## Rationale
Matches Master Prompt default, team scale, single-DB tenant strategy (C-3), and available infra.
Distribution is deferred until measured load (M24) proves a need — and then only per hot module.

## Consequences
+ ACID + outbox in one DB; simple backup/restore; one health surface. − Must police boundaries in review/tests;
− noisy-neighbor risk between modules (mitigated by budgets in ADR-0019, quotas in C19).

## Impact on contexts & M01
All 22 contexts ship in one process; M01 ownership matrix becomes package/schema map (ADR-0003).
Cross-context calls are in-process service calls + durable events (ADR-0010), never direct table access.

## Risks & mitigations
Boundary erosion → NetArchTest rules + review checklist (M03). Future split pain → keep contracts
versioned (ADR-0012) so a module can be extracted later without API breakage.

## Validation
M03 architecture tests fail on cross-module references; M24 load data revisited before any split talk.

## Needs owner approval
None for the direction (already approved C-5). A future extraction of any module needs a new ADR + approval.

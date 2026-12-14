# ADR-0002 — Clean Architecture Layers & Dependency Rules

- **Status:** Accepted · **Date:** 2026-10-19 · **Grounding:** Master Prompt §2.2 (mandated structure).
- **Context/Problem:** Business rules must not leak into controllers or repositories; Domain must stay
  framework-free so the 25 invariants survive infrastructure swaps.

## Options
1. Clean Architecture: `Domain → Application → Infrastructure`, `Api` as thin HTTP boundary (+`Contracts`
   only if a real shared-contract need appears; `Worker` only if a separate process is justified).
2. Traditional layered (UI→BLL→DAL) with EF entities as domain models.
3. Vertical slices with no shared layering.

## Pros/Cons
- Opt1: + testable domain, + replaceable infra, + matches mandated structure; − more projects, needs rule enforcement.
- Opt2: + fewer projects; − persistence-annotated "domain", rule leakage, hard to test invariants.
- Opt3: + fast slices; − inconsistent cross-cutting (tenant/audit/errors), weak aggregate governance.

## Decision
Option 1. Projects (M03): `DentalLab.Domain`, `DentalLab.Application`, `DentalLab.Infrastructure`,
`DentalLab.Api` (+ `DentalLab.Contracts` / `DentalLab.Worker` only on proven need). Test projects:
`UnitTests`, `IntegrationTests`, `ArchitectureTests`. Full rule table: `../dependency-rules.md`.

## Rationale
User-mandated; keeps INV enforcement in Domain/Application, SQL in Infrastructure, HTTP in Api.
No `DbContext` in Domain; no business rules in controllers/repositories.

## Consequences
+ Clear ownership of rules; + architecture-testable. − Ceremony per slice (mitigated by slice templates in M03,
no generic god-repository — ADR-0007).

## Impact on contexts & M01
Every M01 aggregate maps to Domain entities; use cases to Application handlers; M01 permission strings to
Api policies + Application checks (ADR-0017). No M01 content change required.

## Risks & mitigations
Over-abstraction → rule: new abstraction needs a stated reason (review checklist). Anemic domain →
invariants live as entity/VO behavior with unit tests (ADR-0015).

## Validation
M03 NetArchTest: Domain references nothing but .NET BCL; Api never references EF; dependency matrix green.

## Needs owner approval
None for the direction (mandated). Creating `Contracts`/`Worker` projects later needs justification in M03+.

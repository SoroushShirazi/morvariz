# ADR-0003 — DDD Tactical Design & Aggregate Boundaries

- **Status:** Accepted · **Date:** 2026-10-19 · **Grounding:** Master Prompt §2.3 + M01 ownership/model (accepted direction; physical details Proposed where marked).
- **Context/Problem:** Turn the 22 M01 contexts into enforceable code boundaries: who owns which tables,
  how big an aggregate may be, how contexts talk.

## Options
1. M01 boundaries as code modules + DB schemas, ARs per domain-model.md, ID-only cross-refs (recommended).
2. Shared giant model project with all entities.
3. One AR per context (mega-aggregates, e.g. single `CaseAggregate` holding orders/files/QC/finance).

## Pros/Cons
- Opt1: + INV-002 enforceable, + small transactions, + per-module evolution; − cross-module reads need explicit query contracts.
- Opt2: + convenient; − boundary erosion, merge conflicts, hidden coupling.
- Opt3: + "consistency"; − contention (rowversion hot spots), huge transactions, violates lifecycle separation (Case≠Order).

## Decision
Option 1. `domain-model.md` AR/VO split is the build blueprint; relations policy (ID-only across contexts,
real FKs inside) stands, physicalized by ADR-0008. Ubiquitous language = `glossary.md` (code names match terms).

## Rationale
Preserves M01 invariants (snapshots, immutability, ledger, version-bound approvals) with minimal contention:
each transaction touches one AR (+ its entities) plus outbox row.

## Consequences
+ Safe concurrency; + clear tests per AR. − Read-side joins across contexts need composed queries via owner
contracts (ADR-0019) — never direct table joins.

## Impact on contexts & M01
No M01 change; domain-model G-1…G-7 become M03 issues, locked by ADR-0007/0008 after owner approval.

## Risks & mitigations
Wrong aggregate cut → slice reviews re-check invariants per AR (M04+); lazy-loading N+1 → banned pattern
(ADR-0007) with query-count tests.

## Validation
Per-slice: invariant unit tests per AR + architecture tests on module references (M03 harness).

## Needs owner approval
None for direction. Physical ID strategy (OQ-01) and schema layout (ADR-0008) still need approval.

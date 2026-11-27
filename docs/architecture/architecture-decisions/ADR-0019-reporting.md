# ADR-0019 — Reporting Architecture (No Operational Burden)

- **Status:** Proposed · **Date:** 2026-10-19.
- **Context/Problem:** KPIs (on-time delivery, turnaround, remake rate, waste, utilization, margin) need
  permission-aware queries + safe exports without N+1/query explosions on the operational schema — and without
  a CQRS framework (master prompt: no fashion tech).

## Options
1. Same-DB permission-aware queries + explicit read projections + async exports + budgets; dedicated read
   views/schema ONLY on measured pain (proposal). 2. Full CQRS/event-sourced read store now. 3. Direct table
   joins from reporting code.

## Pros/Cons
- Opt1: + no new infra, + scope-safe by construction, + measurable escape hatch; − very heavy reports may need
  the escape hatch (accepted, gated by metrics).
- Opt2: − framework + dual-model cost before any measured need; rejected.
- Opt3: − violates INV-002, bypass-prone; rejected.

## Decision (proposal)
Opt1. Rules: every report query goes through owner query contracts with tenant/scope predicates (ADR-0017);
projections + `AsNoTracking`; per-endpoint row/time budgets → over-budget runs become async ExportJobs with
authorized download; CSV/XLSX sanitized against formula injection; timezone from org settings (INV-016);
KPI dictionary (`docs` per M19) defines each formula + sample-size guards (no small-sample defect-rate claims);
scheduled reports run as jobs (ADR-0011) with tenant context.

## Rationale
Delivers M19 honestly on current infra; the read-schema escape hatch is evidence-gated, not speculative.

## Consequences
+ Fast start, safe defaults. − Peak-report contention possible → budgets + async path absorb it; metrics decide.

## Impact on contexts & M01
C18 implemented against all contexts read-only; M01 KPI list becomes dictionary entries in M19.

## Risks & mitigations
Slow queries → plan review + covering indexes (2019-safe) + async fallback. Scope bypass → export tests (INV-022).

## Validation
M19: budget-enforcement tests, formula-injection tests, 100k-row pagination/export timings, timezone tests.

## Needs owner approval
Budgets (rows/seconds) per report class; KPI formula sign-off (with OQ-S3/S5 specialists where clinical/fiscal).

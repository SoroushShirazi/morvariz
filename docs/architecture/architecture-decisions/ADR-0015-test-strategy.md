# ADR-0015 — Test Strategy Without Docker (Local SQL Server 2019)

- **Status:** Accepted (dedicated `DentalLabOs_Test` primary + LocalDB fallback, harness layers, approved package set; exact versions pinned at M03 restore) · **Date:** 2026-10-19 · **Approved:** owner A3 + A4-testing (M03 gate).
- **Context/Problem:** Master Prompt §16 demands unit/integration/API/architecture/security/performance tests,
  but this machine has no Docker (no Testcontainers) and one SQL Server 2019 + LocalDB. EF InMemory is NOT a
  relational substitute (mandated).

## Options
1. xUnit everywhere; integration/API tests against a dedicated local `DentalLabOs_Test` DB on SQL 2019
   (reset per run via respawn-style deleter or migrate-fresh), LocalDB fallback documented; arch tests via
   NetArchTest (proposal). 2. InMemory/shared-SQLite for integration. 3. No integration tests until CI exists.

## Pros/Cons
- Opt1: + real relational behavior (filters, constraints, rowversion, concurrency), + closest to prod;
  − needs local DB provisioning + disciplined reset, − slightly slower.
- Opt2: + fast; − false confidence (provider gaps), violates mandate; rejected except pure-logic unit cases.
- Opt3: − quality gate missing for slices; rejected.

## Decision (proposal)
Opt1. Layers: unit (VOs, invariants, guards, pricing/allocation math, permission checks, idempotency handlers —
no IO); integration (migrations, transactions, constraints, tenant filters, outbox, storage fake/real,
job persistence); API (contracts, validation, permission matrix, IDOR, pagination, concurrency, file access);
architecture (Domain purity, module rules, migration grep, no-cross-schema-FK); security (IDOR, escalation,
upload attacks, replay, secret leakage); performance/resilience budgets (large pagination, N+1 counts,
duplicate events, provider outage) per slice relevance. Q6 (dedicated DB vs LocalDB): dedicated DB primary,
LocalDB fallback — both scripted in M03.

## Rationale
Only option satisfying §16 on this machine; keeps M24 honest (same engine as prod).

## Consequences
+ Real signal per slice. − Test DB lifecycle must be one-command (`setup-testdb` script, M03).

## Impact on contexts & M01
M01 enforcement matrix becomes the per-slice test checklist; 20 acceptance scenarios tracked to green.

## Risks & mitigations
Flaky shared DB → per-run reset + serial integration collection. Slow suites → category filters (fast/full).

## Validation
M03: harness green (unit+arch+minimal API smoke + migration round-trip on 2019); per-slice counts reported honestly.

## Needs owner approval
Dedicated-DB-vs-LocalDB primary (Q6); test-package set (xUnit familiar — NetArchTest/Respawn-equivalent additions are new deps); performance budgets per slice.

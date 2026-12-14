# Testing Strategy (derives from ADR-0015 + Master Prompt §16)

Pyramid on this host (no Docker): unit (xUnit, no IO: VOs, invariants, guards, pricing/allocation math,
permission logic, idempotency handlers) → integration (dedicated `DentalLabOs_Test` on SQL 2019, reset per
run; migrations, filters, constraints, rowversion races, outbox, job persistence; LocalDB fallback scripted)
→ API (`WebApplicationFactory`: contracts, validation, permission matrix, IDOR, pagination, concurrency,
file-access, transition guards) → architecture (NetArchTest: Domain purity, module rules, migration greps)
→ security (escalation, traversal, replay, leakage) → resilience budgets (large pages, N+1 counts, duplicate
events, provider outage). EF InMemory banned for relational claims; SQLite only for logic-level unit cases.
M01 enforcement matrix = per-slice checklist; 20 acceptance scenarios tracked to green, honestly counted.
M03 delivers the harness + `setup-testdb` one-command script + fast/full category filters. New test packages
(NetArchTest, reset helper) need owner approval as dependencies (ADR-0008 rule: necessity check first).

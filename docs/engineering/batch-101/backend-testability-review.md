# Backend Testability Review (Batch101)

Deterministic clocks (IClock) where time matters; Respawn isolation; TestScope pinning; race tests with real parallelism (not sequential replays); redaction/contract tests. No mock-everything suites (real services + real SQL). Production code not distorted for tests. Playwright restrictions honored (isolated E2E only). B97-FLAKE-01: single transient in 4 full runs, no recurrence this batch (559 green); test untouched (weakening assertions to hide flakes is prohibited).

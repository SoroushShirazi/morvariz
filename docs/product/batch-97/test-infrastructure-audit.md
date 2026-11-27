# Test-Infrastructure Audit (Batch97)

- Unit 113 (deterministic, incl. connector/NCR/contract/ai-output tests). Arch 8 (layer rules + token-storage contract). Integration 559 (single `[Collection("database")]`, sequential, Respawn reset per test across 20 schemas incl. saas; TestScope tenant pinning).
- Browser mocked 97/97 (route-interception, real auth+org seeding on Test `:5199`). Browser real: batch97 4/4, saas 2/2, portal 8/8, billing 2/2, dental-chart 2/2 on isolated `:5299/:5290` (Test_E2E, run-tagged synthetics).
- Fixtures are persistent by design (seeded orgs remain) but namespaced (`e2e-*`, `b97-*`, run tags) and confined to disposable Test DBs — never Dev. Full-suite-against-shared-Test was NOT run; real E2E ran only on the verified isolated E2E DB with PID-verified worktree servers.
- Flakiness: login 429-retry + waitForResponse patterns in place; no flakes observed this batch. Blocked: GPU-dependent Studio assertions (headless), live billing, staging/prod — all documented, none claimed.

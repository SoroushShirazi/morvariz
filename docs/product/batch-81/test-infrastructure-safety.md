# Batch81 — Test Infrastructure Safety

Verified during this batch:

- Unit: vitest, no DB, no servers (`npm run test:unit`).
- Integration: xUnit `[Collection("database")]` serializes suites;
  `TestDatabaseSetup.ResetAsync()` between tests; Test DB only
  (`DentalLabOs_Test`), synthetic users. ApiFactory shares the same
  DB contract (no separate database wandered into).
- Mocked browser: real auth against Test API `:5199` (synthetic
  `mock-*`/`q*` users), all page data from route mocks; never touches
  shared `:5199` data beyond isolated auth accounts (standard Batch67+
  pattern, unchanged).
- Real browser: isolated stack `:5299/:5290` + `DentalLabOs_Test_E2E`
  (Batch76 launcher), synthetic users only; foreign `:5173` never
  touched (verified by PID + command line before every server start).
- Fixture files: `frontend/e2e-mock/zz-debug.spec.ts` and Backend
  `TmpProbe*Tests.cs` were created for diagnosis and DELETED before
  finishing (no scratch files left behind).
- Dev DB: read-only throughout (no connection strings pointed at it;
  no migrations executed anywhere — zero migration files added).

No unsafe execution occurred. No retained-artifact deletions.

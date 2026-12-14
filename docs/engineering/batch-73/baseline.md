# Batch73 Baseline (reads `bacb410`, detached; tree dirty by design)

Batch72 completed and verified in this worktree: 33 improvements, unit 77/77,
arch 8/8, integration 403/403, mocked 32/32, tsc clean, vite build clean,
servers reaped, `:5173` foreign untouched, HEAD unmoved, no commits.

## Pre-existing reliability posture (from Batch58–72 evidence)
- xUnit isolation is solved: serial collection, Respawn reset per class,
  Test DB default, Dev never default (`TestInfrastructure.cs`).
- The full browser E2E gate never executed here: 0/488. Two blockers —
  (1) foreign `:5173` occupant (PID 17168, calm-wolf, no-kill rule),
  (2) shared-Test-DB fixtures with no cleanup (`seedOrg` accumulates).
- Mocked layer (`playwright.mock.config.ts`, 32/32) is the only browser
  coverage running against the current tree: real auth + Test API, mocked
  page data, vite on `:5190`.
- Kestrel 401 (Batch58): UNEXPECTED FAILURE CONFIRMED, layer undetermined
  (batch-64 reconciliation); memberless-401/bound-200 contract locked by
  `AuthMembershipScopeTests` (Batch65). No fix invented, per policy.
- Concurrency: true-overlap races proven for payments, reservations, task
  start, invite accept, OTP verify/consume, refresh, dental-chart lines,
  case submit (staggered). Outbox/job mechanics: idempotent enqueue,
  retry-with-backoff, dead-letter, audit-sink dedup — all serial-tested.
- Error shape: uniform problem+json (`Fail()` in 18 endpoint files),
  401/403 via `ProblemAuthResultHandler`, blind-404, 422 validation,
  rate limits on auth routes only.
- Security: extensive tenant-isolation/suspension/permission tests; gaps are
  the new Batch72 query params (member `q`/status, ticket `q`, invoice
  number) — no cross-org blindness proof yet.
- Perf: Batch54 lab table only (42/65/43ms); no in-repo harness, no SLA.

## Batch73 starting position (verified this session)
- `:5173` foreign (untouched), `:5199`/`:5290`/`:5299` free at start.
- `appsettings.Development.json` absent (gitignored) — API needs env keys.
- `frontend/e2e/*.spec.ts` hardcode `http://127.0.0.1:5199` (61 occurrences);
  configs, vite port, and helpers are fixed-port too.
- No dedicated E2E database; no stack starter; `run-e2e.ps1` canonical-ports only.

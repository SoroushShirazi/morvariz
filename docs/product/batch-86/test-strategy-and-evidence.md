# Batch86 — Test Strategy & Evidence (all Batch86 runs)

| Layer | Command (workdir) | Result |
|---|---|---|
| Backend integration (incl. 12 new manufacturing facts) | `dotnet test DentalLab.IntegrationTests` (repo) | 479/479 (467 + 12), 0 failed |
| Unit (incl. 14 new connector/config/format facts) | `dotnet test UnitTests` | 91/91 (77 + 14), 0 failed |
| Arch | `dotnet test ArchitectureTests` | 8/8 |
| Typecheck / build | `npx tsc --noEmit`, `vite build` (frontend) | clean / success |
| Mocked (full) | `playwright.mock.config.ts` (all) | 74/74 (72 + 2 new batch86) |
| Real isolated `:5299/:5290` | `e2e/integration.spec` (new, 2 tests) | 2/2 |
| Real isolated (regression) | knowledge 2/2 + dental 2/2 + inventory/equipment 7/7 | all green |

Failures found by tests and fixed: failed exports created no job
row (retry unreachable) → Failed jobs now persist with
attribution; version-drift export conflict unreachable via service
(version rows are immutable) → v2 upload correctly keeps v1
exportable + deletion blocks with Failed job; duplicate form labels
(`Case`, `Documents`) broke selectors → ancestor-form scoping +
exact matches (test-side); Jobs-tab focus filter hid the second job
→ explicit Clear in test; mocked route glob `*` not crossing `/`
(merged `**` handlers); one transient full-suite failure (478/479)
not reproduced on two subsequent full runs (479/479) — recorded as
flaky, unidentified. No product logic survived broken into green.

Blocked / not run: full 47-spec gate (scoped gates instead);
hardware operation (never — by policy); vendor sandboxes (none
exist); DICOM/vendor doubles (none exist); FA/AR/DE linguistic
review (EN verified).

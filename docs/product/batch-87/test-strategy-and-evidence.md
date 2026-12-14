# Batch87 — Test Strategy & Evidence (all Batch87 runs)

| Layer | Command (workdir) | Result |
|---|---|---|
| Backend integration (incl. 15 new genealogy/quality facts) | `dotnet test DentalLab.IntegrationTests` (repo) | 494/494 (479 + 15), 0 failed |
| Unit (incl. 17 new transition tests) | `dotnet test UnitTests` | 108/108 (91 + 17), 0 failed |
| Arch | `dotnet test ArchitectureTests` | 8/8 |
| Typecheck / build | `npx tsc --noEmit`, `vite build` (frontend) | clean / success |
| Mocked (full) | `playwright.mock.config.ts` (all) | 76/76 (74 + 2 new batch87) |
| Real isolated `:5299/:5290` | `e2e/quality.spec` (new, 2 tests) | 2/2 |
| Real isolated (regression) | knowledge 2/2 + dental 2/2 + inventory/equipment 7/7 | all green post-change |

Failures found by tests and fixed: failed exports created no job
(Batch86 carry, fixed there); NCR-on-passing-inspection allowed by
first draft (grounding rule added); reviewer-less close of Possible
cause (rule tightened: non-confirmed needs reviewer); partial-update
null overwriting findings (null = no change semantics); stale-revision
stamping accepted (current-revision enforcement); missing lot receipt
in seed (receipt-first rule honored); version-drift test premise wrong
(version rows are immutable — v1 stays exportable, deletion blocks);
test titles below minimum length; mocked `*` globs; substring
collisions (`Release`/`Documents`) scoped exact; Jobs-tab focus filter
needs explicit Clear; review-less template submit correctly rejected
(test now exercises the revision editor); one transient full-suite
failure (493/494) not reproduced on reruns — recorded flaky.

Blocked / not run: full 47-spec gate (scoped gates instead);
hardware operation (never — by policy); vendor sandboxes/QR (none
exist); FA/AR/DE linguistic review (EN verified).

# Batch84 — Test Strategy & Evidence (all Batch84 runs)

| Layer | Command (workdir) | Result |
|---|---|---|
| Backend integration (incl. 11 new dental facts) | `dotnet test DentalLab.IntegrationTests` (repo) | 452/452 (441 + 11), 0 failed |
| Unit / Arch | `dotnet test UnitTests`, `ArchitectureTests` | 77/77, 8/8 |
| Typecheck / build | `npx tsc --noEmit`, `vite build` (frontend) | clean / success |
| Mocked (full) | `playwright.mock.config.ts` (all) | 69/69 (68 + 1 new batch84) |
| Real isolated `:5299/:5290` | studio+design (regression) | 12/12 |
| Real isolated | handoff 2/2 (Batch82), operations 1/1 (Batch83) | green |
| Real isolated | `dental-operations.spec` (new, 2 tests) | 2/2 |

Failures found by tests and fixed: HandoffDto missing
`SourceRevisionNumber` mapping (2-line fix); `nextActions`/`prev`
naming; draft-case preflight (correct rejection, test adjusted);
mock-route query globs (trailing `*`); operations POST route order
(single merged handler); task-row vs op-row locator collision
(ancestor-`li` scoping); review-step missing implant display (added);
`/lines` returns array not `{items}` (test fixed). No product logic
survived broken into green.

Blocked / not run: full 47-spec gate (scoped gates instead);
physical devices; parallel-race proof (documented); DICOM/CAD-vendor
integration (no test doubles exist — correctly not faked).

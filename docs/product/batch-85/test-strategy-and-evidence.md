# Batch85 — Test Strategy & Evidence (all Batch85 runs)

| Layer | Command (workdir) | Result |
|---|---|---|
| Backend integration (incl. 15 new knowledge facts) | `dotnet test DentalLab.IntegrationTests` (repo) | 467/467 (452 + 15), 0 failed |
| Unit / Arch | `dotnet test UnitTests`, `ArchitectureTests` | 77/77, 8/8 |
| Typecheck / build | `npx tsc --noEmit`, `vite build` (frontend) | clean / success |
| Mocked (full) | `playwright.mock.config.ts` (all) | 72/72 (70 + 2 new batch85) |
| Real isolated `:5299/:5290` | `e2e/knowledge.spec` (new, 2 tests) | 2/2 |
| Real isolated (regression) | `inventory` + `equipment` specs | 7/7 |
| Real isolated (Batch84 scopes) | dental-operations 2/2, portal 4/4 (prior batch, untouched) | green (not re-run) |

Failures found by tests and fixed: forged-reviewer ordering
(test asserted validation while InReview — service correctly
conflicts; test now returns to Draft first); cross-org HTTP setup
missing memberless login (test fix); mocked route glob `*` not
crossing `/` for nested observations/docs URLs (merged `**`
handlers); op-row vs task-row locator collision (ancestor-`li`
scoping); `getByText('Documents')` substring collisions from the new
`Knowledge documents` panel (exact-match scoping, test-side);
portal `getByLabel('Shade')` ambiguity from Batch84 (pre-existing
pattern, exact match). No product logic survived broken into green.

Blocked / not run: full 47-spec gate (scoped gates instead);
physical devices; parallel-race proof (RowVersion paths covered,
no concurrent test); vendor/DICOM integration (no test doubles —
correctly not faked); FA/AR/DE linguistic review (EN verified).

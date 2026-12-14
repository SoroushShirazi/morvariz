# Solution Cleanup & Refactoring — Final Report

**Date:** 2026-10-31 · **Branch:** master · **Commit:** `2475031` (+ `48ed5b3` Phase 76)
**Scope:** full `.slnx` (7 projects) + `frontend/src` · **Method:** Phases 1–8 per directive
**Rule honored:** no DB/API/permission/behavior changes; destructive steps verified by build+tests; working tree preserved (only pre-existing noise PNGs remain modified).

## 1. Projects analyzed (7) · files inspected (~467)

| Project | Files (*.cs) | Unused deps |
|---|---|---|
| Api (61) | Minimal-API slices, middleware, validators | none — all imported |
| Application (79) | Services, ports, catalog | none |
| Domain (33) | Entities, Result/Error | none (no packages) |
| Infrastructure (138 incl. 78 migration files) | EF, stores, DI, audit, jobs, PDF | none removed (`HarfBuzz` kept — see §5) |
| UnitTests (13) / ArchitectureTests (8) / IntegrationTests (71) | Guards + full API surface | test-only deps, kept |
| frontend/src (64) | 35 pages, components, theme, i18n | `three`/`motion` used; build-only kept |

## 2. Deleted (with evidence)

| # | File | Evidence of non-use |
|---|---|---|
| 1 | `src/DentalLab.Api/Cases/Validators.cs`: `CreateTaskViewRequestValidator`, `UpdateTaskViewRequestValidator`, `BulkTaskRequestValidator` | Zero `new`/DI registrations repo-wide; endpoints' `ValidationFilter` already no-ops without them |
| 2 | `frontend/src/auth/iranianIdentity.ts` (3 exports) | Zero imports in `src` and `e2e`; server re-validates (covered by `IranianIdentityTests`) |
| 3 | `frontend/src/i18n/format.ts`: `formatDate`, `formatDayLabel`, `formatCount` | Only `formatDateTime` imported (4 files); rest definition-only |
| 4 | `frontend/src/index.css`: `.page-frame`, `.page-heading` (+2 children + media rules), `.section-heading` (+2 children), `.surface-panel` (+3 interactive states), orphaned reduced-motion entry | Zero `className`/docs matches repo-wide (verified per block, incl. `page-heading` which the initial scan missed) |

## 3. Refactored (behavior-preserving)

- `frontend/src/pages/Import.tsx`: local `csvCell` replaced with shared `utils/csv.csvCell` (identical quoting semantics; shared additionally guards `\t\r`/null).
- `JobRunner.cs`: removed duplicated `job.State = JobState.Queued` (second write was a no-op; single write kept with its comment).

## 4. Needs manual review (NOT touched)

- 7 DTOs with `AddEndpointFilter<ValidationFilter<T>>` but no `IValidator<T>` (skill/credential/leave/checklist/view/bulk) — service-layer validation suspected; needs owner decision, not silent deletion.
- `HarfBuzz.NativeAssets` direct ref without `using` (likely transitive/native pin for `SkiaSharp.HarfBuzz`).
- `IJobHandler`/`DbJobQueue`: only test-driven today; keep vs wire is a product decision.
- `PermissionCatalog`: ~56 of ~117 perms unreferenced by endpoints — normative allow-list + `IsKnown` gate; intentional.
- `DevEndpoints`: dev-only mapping is intentional.
- No-op `AddEndpointFilter` calls kept as fail-safe declarations.
- `font-display` class: used (ui/AuthFrame) — kept.
- Page/body detail splits (`Cases↔CaseDetail` etc.): live composition — kept.

## 5. Folder/namespace changes

None required — structure already follows module boundaries (slices per module, ports/stores separated, theme/i18n isolated). No new projects, no moved files.

## 6. Build & test validation (post-cleanup)

- `dotnet build DentalLab.slnx`: **0 errors**.
- Backend: Unit **68/68**, Architecture **8/8**, Integration **341/341**.
- Frontend `tsc --noEmit`: clean.
- E2E (affected areas): desktop import/queue/files/governance/reports/workspace **29/29**; mobile import/queue/files/governance/reports **17/17**; release desktop+mobile **8/8**.
- Pre-existing full-suite baseline: desktop **238 passed / 6 conditional skips / 0 failed**; mobile full run completed in chunks after an environment reap killed one runner (infrastructure, not app).

## 7. Remaining risks / recommendations

- Missing-validator gap (§4.1) is the only functional smell found — needs an owner ruling (add validators vs document service-side validation).
- No visual-snapshot suite (human-review screenshots only); pixel-geometry gate covers nav.
- Backup `VERIFYONLY` done; full restore drill still open.
- CSP/HSTS per-env, permission-description terminology, SaaS billing, AI provider: unchanged, still owner-gated.

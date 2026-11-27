# Phase 35 — Continuation checkpoint

## Repository

- Consolidated repository `C:\Users\sydev01\source\repos\Dental Lab Management`.
- Branch `master`, HEAD `1526ebc5e9d3104ee265ae0c0d60667a64c79f74`
  ("feat: humanize all 4-language UI copy and rebuild landing to 2026 quality
  bar"). This external commit already contains the CAPA backend/UI changes and
  `M113_CapaEffectiveness`; it was not made by this session.
- Uncommitted working tree: final Phase 35 documentation, the latest CAPA
  integration/E2E assertions, the new CAPA screenshot, regenerated Phase 33/34
  screenshots, and unrelated landing follow-up changes. Nothing was committed,
  pushed, reset or cleaned by this session.
- Latest migration: `M113_CapaEffectiveness`
  (`20261109172443_M113_CapaEffectiveness`).
- `DentalLabOs_Test_Mp26`: `M113_CapaEffectiveness`.
- `DentalLabOs_Test_Mp33_E2E`: `M113_CapaEffectiveness`.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production access.
- The normal API output directory remains locked by stale `DentalLab.Api.exe`
  PID 14672 (started 2026-11-07; access denied on stop). The same source was
  built/tested in a clean copy (`%TEMP%\qms-verify`). The API for browser
  evidence ran from that copy against the isolated E2E database.

## Completed slices

**Inspection lifecycle + product quality release**

- `QualityInspection` review status, reviewer, review time/note and row version.
- Template revision items support typed criteria: check, numeric (unit/min/max),
  categorical (allowed values), text and document, with method/source/required/
  requiresEvidence. Numeric/categorical criteria require a named source.
- `QualityObservationService` validates observations against the pinned plan,
  rejects unknown characteristics and incompatible units, and computes numeric/
  categorical Pass/Fail.
- `InspectionCriteriaPolicy` evaluates required characteristics, inclusive
  boundaries, missing/invalid results, evidence and recorded-result contradictions.
- `InspectionWorkspaceService` API + Quality Center Inspection execution tab show
  pinned criteria, observations and live conformance.
- `InspectionReviewService` blocks missing/invalid/evidence gaps and a Pass verdict
  that conflicts with failed criteria.
- `QualityRelease` entity + store + M112.
- `QualityReleaseService` evaluates Case identity, production tasks, final
  inspection, review approval, evidence, open NCRs, Case/Task holds and corrective
  actions; requests/approves/rejects/restricts releases with snapshots and
  re-evaluation.
- Quality Center UI tabs for Inspection execution, Inspection review and Product
  release with RTL, tablet, error/empty/loading states.

**CAPA effectiveness (new this slice)**

- `CapaEffectivenessReview` append-only entity + `quality.CapaEffectivenessReviews`
  (M113): method, window start/end, result
  (`Effective|PartiallyEffective|Ineffective|Inconclusive`), optional case-linked
  evidence, note, reviewer and timestamp.
- `CorrectiveAction` mirrors the latest `EffectivenessResult`,
  `EffectivenessReviewId` and `EffectivenessReviewedAtUtc`.
- `InvestigationService.SubmitEffectivenessAsync/ListEffectivenessAsync/
  GetActionAsync`: requires a `Verified` action, `capa.manage`, and a reviewer
  different from both the responsible person and the implementation verifier.
  Window must have ended; method/note lengths validated; evidence must belong to
  the case.
- `CloseActionAsync` requires the latest result to be `Effective`.
- `QualityReleaseService` adds `capa-effectiveness`: verified/closed actions whose
  latest result is missing or not `Effective` block release.
- Quality Center NCR workspace now lists corrective actions and supports complete,
  verify, effectiveness review/history and gated close. Four locales.
- 1 new integration test (8 in `QualityReleaseTests` total), 1 new browser test,
  1 new screenshot.

## Tests (latest exact)

- Unit: **448 passed**, 0 failed.
- Integration: **726 passed**, 0 failed (clean-copy build of the current source).
- Architecture: **10 passed**, 0 failed.
- Browser E2E: **9 passed** (Phase 33: 3, Phase 34: 2, Phase 35: 4).
- Frontend i18n passed; Phase 35 UI type-clean. The current full typecheck/build
  is blocked only by unrelated uncommitted `frontend/src/pages/Landing.tsx`
  TS18046 errors, preserved as external user work; a complete build passed before
  that landing follow-up.
- Target integration suite `QualityReleaseTests`: 8/8 with final assertions.
- Migration applied to both isolated test DBs; dev untouched;
  `has-pending-model-changes` reports none.

## Exact Phase 35 changed files

New:
- `src/DentalLab.Domain/Quality/QualityRelease.cs`
- `src/DentalLab.Application/Quality/QualityReleaseContracts.cs`
- `src/DentalLab.Application/Quality/QualityReleaseService.cs`
- `src/DentalLab.Application/Quality/InspectionReviewService.cs`
- `src/DentalLab.Application/Quality/InspectionCriteriaPolicy.cs`
- `src/DentalLab.Application/Quality/InspectionWorkspaceService.cs`
- `src/DentalLab.Application/Quality/Ports/QualityReleaseStores.cs`
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContextDesignFactory.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261109154048_M112_QualityReleaseAndReview.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261109172443_M113_CapaEffectiveness.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/*.Designer.cs` and
  `OperationsDbContextModelSnapshot.cs` updates
- `tests/DentalLab.UnitTests/QualityReleasePolicyTests.cs`
- `tests/DentalLab.UnitTests/InspectionCriteriaPolicyTests.cs`
- `tests/DentalLab.IntegrationTests/QualityReleaseTests.cs`
- `frontend/src/pages/QualityInspectionExecution.tsx`
- `frontend/src/i18n/qualityCenterStrings.ts`
- `frontend/e2e/mp35-evidence.spec.ts`
- `docs/evidence/quality-management-product-conformity/*`

Modified:
- `src/DentalLab.Domain/Quality/Nonconformance.cs` (`CapaEffectivenessResult`,
  `CapaEffectivenessReview`, action latest-result fields)
- `src/DentalLab.Domain/Cases/Production.cs`
- `src/DentalLab.Application/Cases/ProductionService.cs`
- `src/DentalLab.Application/Cases/Ports/ProductionStores.cs`
- `src/DentalLab.Application/Cases/QualityObservationService.cs`
- `src/DentalLab.Application/Quality/InvestigationService.cs`
- `src/DentalLab.Application/Quality/QualityTemplateService.cs`
- `src/DentalLab.Infrastructure/Cases/Stores/ProductionStores.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/CaseConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/QualityConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`
- `src/DentalLab.Infrastructure/Quality/Stores/QualityStores.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Api/Endpoints/QualityEndpoints.cs`
- `src/DentalLab.Api/Quality/Dtos.cs`
- `src/DentalLab.Api/Quality/Validators.cs`
- `src/DentalLab.Api/Program.cs`
- `frontend/src/pages/QualityCenter.tsx`
- `frontend/src/i18n/strings.ts`
- `tests/DentalLab.IntegrationTests/ProductGenealogyTests.cs` (fixture uses its
  plan characteristics and records effectiveness before closing; validation was
  not weakened)

No removal or deletion was made. `OperationsDbContextModelSnapshot` also carries
the pre-existing Phase 32/33/34 model state; it was not reset.

## Browser routes verified

- `/org/{orgId}/quality-center` — Inspection execution/review and Product release
  tabs, plus Nonconformances → corrective actions → effectiveness review.
- Blocked release before review; approval; release request/approval.
- CAPA: owner completes, independent verifier verifies, verifier is refused as
  effectiveness reviewer (403), a third member records Effective in the UI and
  closes the action.
- Tablet 834×1112 release workspace; Persian RTL inspection review.
- Cross-tenant and unauthenticated refusal.

## Screenshots

`docs/evidence/quality-management-product-conformity/screenshots/`:
`quality-center-en.png`, `quality-release-blocked-en.png`,
`quality-inspection-review-en.png`, `quality-release-approved-en.png`,
`quality-release-tablet-en.png`, `quality-inspection-review-fa.png`,
`quality-inspection-workspace-en.png`, `quality-capa-effectiveness-en.png`.

## Known defects / risks

- Existing inspections become `PendingReview` after M112; they need review before
  release. No automatic approval.
- Owner may self-review/self-approve inspections; CAPA effectiveness is stricter:
  the reviewer must differ from the responsible person and the verifier.
- A verified action cannot close until an independent Effective review is recorded.
  Legacy closed actions (if any) without effectiveness block release.
- CAPA follow-up/reopen linkage and recurrence-trend analytics are not implemented.
- Release readiness does not traverse InventoryLot/Asset/Shipment holds, material
  lot recall impact or equipment calibration restrictions.
- Release has no event/outbox publication and no notification.
- Sampling plans, sample identity and instrument calibration linkage are absent.
- Supplier quality, complaints, audits, risk and deviation workflows are absent.
- No automated concurrency/load/accessibility suite.

## Exact next task

Implement CAPA follow-up/reopen linkage for Ineffective/PartiallyEffective results:

1. Add a quality-owned link (e.g. `FollowUpToActionId`) and a command that creates
   a new corrective action on the same investigation without rewriting the
   original completion/verification/effectiveness history.
2. Require a new completion → independent verification → effectiveness cycle on
   the follow-up; do not let it inherit the original result.
3. Expose the chain in the Quality Center CAPA card and include open follow-ups in
   release readiness (same `capa-effectiveness` semantics).
4. Add integration tests (ineffective → follow-up → effective), a browser scenario,
   and update the matrix/docs.

Then supplier quality (supplier NCR/SCAR), complaints/returns and audits. Sampling
and instrument calibration linkage remain prerequisites for full dimensional QMS.

Do not invent effectiveness windows, thresholds, severity scales, retention
periods or clinical requirements. Use user-supplied approved policy only.

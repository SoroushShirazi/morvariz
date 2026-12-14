# Phase 35 — Test report

Environment: isolated `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_Mp33_E2E` at
`M113_CapaEffectiveness`; API `http://127.0.0.1:5299`; web
`http://127.0.0.1:5173`. No production access.

## Build

The repository's normal API output directory is locked by a stale
`DentalLab.Api.exe` (PID 14672, started 2026-11-07; not stoppable by this
session). The same source was therefore compiled and tested in a clean copy
(`%TEMP%\qms-verify`) with the same `DentalLab.slnx`:

```
dotnet build DentalLab.slnx
Build succeeded. 0 errors.
```

Frontend:

```
npm run typecheck   # passed
npm run check:i18n  # 4330 keys x 4 locales, 0 problems
npm run build       # passed
```

## Unit

```
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-build
Passed: 448, Failed: 0, Skipped: 0
```

New `QualityReleasePolicyTests`: 4 passed (Ready, warnings, blocked precedence,
unknown).

New `InspectionCriteriaPolicyTests`: 9 passed (inclusive boundaries, out-of-range
failure, unit mismatch, missing required/optional result, categorical allowed
values, required evidence, recorded-result contradiction, Persian digit
normalization).

## Integration

```
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build
Passed: 726, Failed: 0, Skipped: 0
```

New `QualityReleaseTests`: 8 passed.

Regression fixture update: `ProductGenealogyTests` used free-text observation
names that did not match its released template. The fixture now uses the plan's
`M1`/`S1` characteristics, preserving the stricter server-side validation rather
than weakening it. Fifteen existing genealogy/NCR/CAPA/hold tests pass. Its
corrective-action lifecycle now records an independent Effective review before
closing, because verification alone no longer closes a CAPA.

1. Pending inspection review blocks release; approval enables a release request;
   explicit approval records the decision.
2. Open NCR blocks release even after a later approved Pass inspection.
3. A hold blocks release; approval re-evaluates and rejects a stale request;
   restriction preserves the original decision.
4. Case and Task holds are independent: clearing one still leaves the other
   blocking.
5. Pinned-template evidence is required before review approval; an observation
   without evidence does not satisfy it.
6. Numeric plan criteria: missing required result blocks approval; wrong unit is
   rejected; an out-of-range value is recorded as Fail; a Pass verdict conflicting
   with the criterion cannot be approved; a boundary value passes and the
   workspace returns the pinned criterion/evaluation.
7. Tenant isolation and permission enforcement for review/release.
8. CAPA effectiveness: an unreviewed verified action blocks close and release;
   the responsible person and the implementation verifier cannot review
   effectiveness; an Ineffective review keeps close/release blocked; a later
   independent Effective review supersedes it while both reviews remain in
   history; close and the `capa-effectiveness` readiness check then pass.
   Cross-tenant action reads and effectiveness writes are blind 404s.

## Architecture

```
Passed: 10, Failed: 0, Skipped: 0
```

## Frontend

```
cd frontend
npm run check:i18n  # 4330 keys x 4 locales, 0 problems
npm run typecheck   # Phase 35 files clean; current tree also reports 6 unrelated
                    # TS18046 errors in uncommitted src/pages/Landing.tsx
npm run build       # blocked only by those unrelated Landing.tsx errors
```

The complete frontend typecheck/build passed earlier in this session, before an
external landing follow-up modified `Landing.tsx` and the landing components.
Those unrelated working-tree changes were preserved and were not edited. The
Phase 35 UI itself type-checks and its browser flows pass.

## Browser E2E

```
npx playwright test e2e/mp33-evidence.spec.ts e2e/mp33-count-evidence.spec.ts e2e/mp34-evidence.spec.ts e2e/mp35-evidence.spec.ts --project=desktop-1280
9 passed
```

Phase 35 tests:
- Real Case + Pass inspection; release readiness blocked at inspection review.
- Review queue approval; readiness becomes ReadyWithWarnings.
- Release request and approval; release history shows Approved.
- Tablet release workspace and Persian RTL inspection review.
- Released numeric plan loaded in the Inspection execution workspace; an
  observation recorded and evaluated as conforming; review approved.
- CAPA: owner completes an action, an independent verifier verifies it, the
  verifier is refused as effectiveness reviewer (403), and a third member records
  an Effective review in the Quality Center UI and closes the action.
- Cross-tenant denial and unauthenticated refusal.

## Not tested

- CAPA follow-up/reopen linkage for an Ineffective review; recurrence trend
  analytics (not implemented).
- Sampling plans, sample identity and AQL rules (not implemented).
- Supplier/complaint/audit/risk workflows (not implemented).
- Event/outbox delivery (no Phase 35 events added).
- Automated concurrency/accessibility/load suite.
- Release readiness with material Lot holds or equipment restrictions (not
  integrated).

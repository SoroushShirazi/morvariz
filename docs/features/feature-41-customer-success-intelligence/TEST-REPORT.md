# Feature 41 — TEST-REPORT.md

Isolated targets only. Integration runs pointed `DentalLab_TestConnection`
at `DentalLabOs_Test_Mp26`; browser E2E ran against `DentalLabOs_Test_E2E`
(API `127.0.0.1:5299`, web `127.0.0.1:5290`). No production database
touched. Full-suite log: `$env:TEMP\f41-full-integration.log`.

## New Feature 41 tests

**Unit** `tests/DentalLab.UnitTests/CustomerSuccessRulesTests.cs` —
**12/12**: segment priority matrix (insufficient/new/at-risk/reactivated/
highly-active/regular/low-activity/inactive), follow-up ranking weights,
catalog ordering/findability, threshold constants.

**Integration** `tests/DentalLab.IntegrationTests/CustomerSuccessTests.cs` —
**4/4**:
1. `Overview_And_Clinic_Surfaces_Reflect_Seeded_Sources` — seeded
   complaint/low-feedback/overdue/late fixtures verified across overview,
   clinics list (per-clinic segments + reasons), detail, segments and
   data-quality payloads.
2. `Portal_Feedback_Is_Own_Clinic_Only_And_Rejects_Open_Cases` — own-clinic
   201, open case 409, other clinic 404, out-of-range 422.
3. `Access_Control_Matrix_And_Cross_Org_Isolation` — anonymous 401,
   clinic user 403, cross-org owner 403 both directions, granted
   `customer-success.read` member 200.
4. `Date_Range_Validation_And_Segment_History_Idempotence` — 422 on
   inverted/over-long ranges and unknown segment; two overview reads append
   exactly one segment row per clinic per day.

**Browser E2E** `frontend/e2e/mp41-evidence.spec.ts` — **1/1**
(desktop-1280): seeded dashboard → drill-down → follow-ups (EN) → fresh-org
empty state (FA RTL) → 390px mobile no-overflow → clinic-user forbidden
state; five screenshots.

## Regression

- Unit (full): **511/511**. Architecture: **10/10**.
- Frontend: `tsc --noEmit` clean; `check-i18n` 0 problems; `vite build` ok.
- Full integration suite: **771/771 passed**, EXIT=0, 4 m 54 s
  (`$env:TEMP\f41-reverify-full.log`, re-verified on the final code).
  767 prior + 4 new; no regressions.
- No failures or flakes at report time; mobile-390 project skips by the
  shared viewport gate (mobile coverage inside the desktop run).

## Data accuracy

Deterministic fixtures seed source rows; the service calculation is compared
against independently authored expected counts in the integration tests
(e.g. overdue = open case with backdated DueDate; completed-late from
DecidedAtUtc backdated past DueDate). No expected values are produced by the
implementation under test.

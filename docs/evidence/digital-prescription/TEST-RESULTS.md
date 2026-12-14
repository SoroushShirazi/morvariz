# Feature 38 — TEST-RESULTS.md

Isolated targets only. `DentalLab_TestConnection` pointed at the named Test DB;
no production database touched.

## New Feature 38 tests

**Integration** `tests/DentalLab.IntegrationTests/PortalPrescriptionTests.cs`
(DB `DentalLabOs_Test_Mp26`) — **4 passed**:
1. `Draft_Persists_Unit_Level_Instructions_And_Submits_Idempotently` (2 units
   with distinct notes; double submit → single case).
2. `Server_Rejects_Invalid_Tooth_And_Retired_Catalog_Item` (FDI `99` → 422;
   retired item → 422; history still readable — covered by sibling tests).
3. `Clinic_Revision_Creates_Immutable_History_And_Returns_To_Submitted`
   (accept → revise → Submitted + revision row with own reason).
4. `Revision_And_History_Are_Clinic_Isolated_And_Terminal_Cases_Locked`
   (other clinic 404s; completed case 409).

**Browser E2E** `frontend/e2e/mp38-evidence.spec.ts`
(API `:5299`, WEB `:5290`, DB `DentalLabOs_Test_Mp33_E2E`, Chrome) —
**2 passed**: full wizard→submit→history→revision journey (EN desktop) and
validation + RTL + mobile + isolation (EN/FA).

## Regression (this session)

- `dotnet build src/DentalLab.Application` — 0 errors.
- `dotnet build src/DentalLab.Api` — 0 errors.
- `npx tsc --noEmit` (frontend) — exit 0.
- `PortalPrescriptionTests` — 4/4 passed (above).
- Portal slice (DentistPortal + PortalPrescription + CaseTracking +
  CustomerAccount, DB `DentalLabOs_Test_Mp26`) — **23/23 passed**, EXIT=0
  (`$env:TEMP\f38-portal.log`).
- Full integration suite (DB `DentalLabOs_Test_Mp26`) — **742/742 passed**,
  EXIT=0, 4 m 24 s (`$env:TEMP\f38-full-integration.log`). 738 prior + 4 new;
  additive `ReviseAsync` portal gate introduces no regressions.

## Screenshots (genuine, Test DB)

`docs/evidence/digital-prescription/screenshots/`: `prescription-unit-en`,
`prescription-review-en`, `prescription-submitted-en`, `prescription-history-en`,
`prescription-revision-en`, `prescription-validation-en`,
`prescription-mobile-fa` (+ RTL history visible in mobile shot).

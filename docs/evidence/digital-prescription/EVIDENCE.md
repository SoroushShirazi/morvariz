# Feature 38 — EVIDENCE.md (requirement → code → test → screenshot)

| # | Canonical component | Backend code | Frontend code | Integration test | E2E + screenshot |
| --- | --- | --- | --- | --- | --- |
| 1 | Digital Order Form | `PortalService.CreateMyOrderAsync/UpdateMyDraftAsync` | `PortalOrder.tsx` wizard | `Draft_Persists…` | journey test, `prescription-unit-en` |
| 2 | Patient Information | `Case.PatientRef` opaque + validation | patient step | draft test (opaque ref) | journey test |
| 3 | Tooth Selection | `ToothNumbering.IsValidFdi`, `ValidateLineAsync` | `ToothPicker` + FDI text | invalid-FDI 422 test | `prescription-unit-en`, validation shot |
| 4 | Restoration Types | `CatalogService`, retired check | catalog select | retired-item 422 test | journey test |
| 5 | Shade | required shade + system label | per-unit shade fields | draft test | `prescription-review-en` |
| 6 | Implant Information | length rules per unit | conditional implant section | draft test | `prescription-unit-en` |
| 7 | Materials | requested-material, no inventory effect | per-unit material | distinct-units test | journey test |
| 8 | Instructions | `Case.Notes` + `CaseLine.Notes` | order + unit notes, display | notes persistence test | `prescription-review-en`, history shot |
| 9 | File Upload | `DigitalAssetService` pipeline | files section | — (existing suites) | `prescription-review-en` (file listed) |
| 10 | Validation | `ValidateLineAsync` + endpoint validators | per-unit errors + summary | 422 tests | `prescription-validation-en` |
| 11 | Draft/Submit | idempotent `SubmitMyOrderAsync` | wizard + review + submit | double-submit test | `prescription-submitted-en` |
| 12 | Order Revision | `CaseService.ReviseAsync` portal gate | revision form + lock | revision + terminal-lock tests | `prescription-revision-en` |
| 13 | Prescription History | `GetMyPrescriptionHistoryAsync` | `PortalPrescription.tsx` history | history assertions | `prescription-history-en` |
| 14 | Dental Terminology | FDI canonical, 4-locale strings | `portalPrescriptionStrings` | — (tsc + E2E FA) | `prescription-mobile-fa` |
| 15 | Clinic Workflow | portal + intake + tracking reuse | case-page integration | isolation tests | both E2E tests |

Test files: `tests/DentalLab.IntegrationTests/PortalPrescriptionTests.cs`
(4 passed), `frontend/e2e/mp38-evidence.spec.ts` (2 passed).
Regression: portal slice 23/23 (DentistPortal + PortalPrescription +
CaseTracking + CustomerAccount); unit 468/468; architecture 10/10.

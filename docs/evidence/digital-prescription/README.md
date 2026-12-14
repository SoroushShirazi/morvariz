# Feature 38 — Digital Prescription Experience (evidence index)

Group 5, Feature ID **38**, exact title **Digital Prescription Experience**.
The clinic-facing structured laboratory order form inside the existing Premium
Clinic Portal. No parallel prescription aggregate, no second portal, no new
database tables.

## Documents

| Document | Content |
| --- | --- |
| [DISCOVERY.md](DISCOVERY.md) | Verified pre-implementation architecture and reusable components |
| [IMPLEMENTATION.md](IMPLEMENTATION.md) | Purpose, scope, backend/frontend changes, lifecycle, permissions, limitations |
| [DOMAIN-MODEL.md](DOMAIN-MODEL.md) | Prescription aggregate (`Case`/`CaseLine`), order- vs unit-level data, ownership, snapshots |
| [WORKFLOW.md](WORKFLOW.md) | Real clinic journey draft → submit → revision → lab intake |
| [API.md](API.md) | Implemented endpoints, DTOs, validation, errors |
| [SECURITY.md](SECURITY.md) | Permission matrix, isolation, IDOR, privacy, audit |
| [TEST-RESULTS.md](TEST-RESULTS.md) | Executed tests with actual counts |
| [UX-VERIFICATION.md](UX-VERIFICATION.md) | Routes, viewports, languages, interaction results |
| [SCREENSHOTS.md](SCREENSHOTS.md) | Screenshot list with what each proves |
| [EVIDENCE.md](EVIDENCE.md) | Traceability: requirement → code → test → screenshot |
| [FINAL-REPORT.md](FINAL-REPORT.md) | Full implementation report + 15-row acceptance matrix |
| [CONTINUATION.md](CONTINUATION.md) | Repository checkpoint and exact next actions |

## Key entry points

- Wizard: `frontend/src/pages/PortalOrder.tsx` (tooth chart, conditional
  implant, unit instructions, review).
- Case page history/revision: `frontend/src/pages/PortalPrescription.tsx`,
  wired into `frontend/src/pages/Portal.tsx`.
- Backend: `PortalService.ReviseMyOrderAsync` /
  `GetMyPrescriptionHistoryAsync`, `CaseService.ReviseAsync` portal gate,
  `PortalEndpoints` revision + history routes.
- Tests: `tests/DentalLab.IntegrationTests/PortalPrescriptionTests.cs`,
  `frontend/e2e/mp38-evidence.spec.ts`.

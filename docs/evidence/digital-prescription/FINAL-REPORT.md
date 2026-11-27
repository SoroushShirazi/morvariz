# Feature 38 — FINAL-REPORT.md (Digital Prescription Experience)

## 38.1 Executive summary

Feature 38 is **complete and verified** against the real repository: the
existing portal order wizard (`Case`/`CaseLine` aggregate) was extended into
a full digital prescription experience — tooth chart, per-unit instructions,
conditional implant UI, clinic-side revision, and prescription history —
without duplicating any domain model and without a database migration.
Backend: 4/4 new integration tests pass; browser: 2/2 E2E pass with 7 genuine
screenshots; unit (468) + architecture (10) suites green. No work deferred
except the explicitly documented limitations below. Nothing committed/pushed;
no production database touched.

## 38.2 Roadmap compliance

- Group 5 — Customer Portal & Clinic Experience; Feature ID **38**; name
  **Digital Prescription Experience** (unchanged, not renumbered).
- Previous: 37 Interactive Case Tracking (reused, not reimplemented). Next: 39
  (not started). No Feature 39 collaboration, 40 branding, or 41 analytics
  code was added (verified by file list in §38.12).

## 38.3 Before/after per canonical component

| # | Component | Before | Work done | Status |
| --- | --- | --- | --- | --- |
| 1 | Digital Order Form | 4-step wizard, no unit notes, always-visible implant | unit notes, conditional implant, tooth chart, review shows notes | Complete |
| 2 | Patient Information | opaque `PatientRef` text | kept opaque per REQ-CSE-09 (no Patient entity exists); validation/privacy preserved | Existing and Verified |
| 3 | Tooth Selection | free-text FDI only | `ToothPicker` (52 FDI codes, keyboard accessible) + text retained; server `IsValidFdi` | Complete |
| 4 | Restoration Types | real catalog select | reused; retired-item rejection verified by test | Existing and Verified |
| 5 | Shade | free text + system | kept structured (required shade, system label); no invented guide | Existing and Verified |
| 6 | Implant Information | always-visible free text | conditional section per unit, server length rules | Complete |
| 7 | Materials | free text | reused as requested-material (never inventory); per-unit independence tested | Existing and Verified |
| 8 | Instructions | order notes only | unit-level `CaseLine.Notes` end-to-end (wizard → API → detail → review) | Complete |
| 9 | File Upload | Digital Asset pipeline | reused unchanged; terminal-case refusal + failure paths verified in E2E | Existing and Verified |
| 10 | Validation | server rules + basic client | per-unit error lists, cross-field (FDI/catalog/retired), submission revalidation; 422 evidence | Complete |
| 11 | Draft/Submit | draft + idempotent submit | reused; duplicate-submit test; duplicates warnings shown | Existing and Verified |
| 12 | Order Revision | lab-only `ReviseAsync` | portal clinic revision (reason required, header fields, terminal lock) | Complete |
| 13 | Prescription History | none clinic-visible | `prescription-history` (event whitelist + own reasons) + UI | Complete |
| 14 | Dental Terminology | FDI canonical + fa/en/ar/de infra | `ToothNumbering` reused; new strings in 4 locales, no hardcoded text | Complete |
| 15 | Clinic Workflow | wizard → intake existed | history/revision entry points on case page; lab receives exact submitted data | Complete |

## 38.4 Backend report

- Modified: `CaseService.ReviseAsync` (portal gate additive), `PortalService`
  (notes passthrough, `ReviseMyOrderAsync`, `GetMyPrescriptionHistoryAsync`,
  `PortalCaseLine.Notes`, `PortalPrescriptionHistory*` records),
  `PortalEndpoints` (line `notes`, `PortalRevisionRequest` + validator,
  revision + history routes), `Program.cs` (validator registration).
- No new entities/services/tables; no migration (all fields pre-existed).

## 38.5 Frontend report

- Routes: existing `/portal/order`, `/portal/cases/:id` (no new top-level
  routes; history/revision are sections on the case page).
- New: `PortalPrescription.tsx`, `portalPrescriptionStrings.ts`,
  `ToothPicker` (in `PortalOrder.tsx`); modified: `PortalOrder.tsx`,
  `Portal.tsx`, `strings.ts`.
- States covered: loading/empty/error/success for wizard, files, history,
  revision; terminal lock; read-only account; RTL/mobile.

## 38.6 Database report

No schema change (verified: `CaseLine.Notes`, `CaseRevision.Reason/DiffJson`
pre-existed). Targets: `DentalLabOs_Test_Mp26` (integration),
`DentalLabOs_Test_Mp33_E2E` (browser). No production access.

## 38.7 Security report

See SECURITY.md. Portal scope + account gates on all new endpoints; blind
404s; retired-catalog and FDI enforced server-side; file association
case-bound; revision terminal lock; lab reasons hidden. Tests: isolation (4),
IDOR via other-clinic 404s, no production mutation path.

## 38.8 UX and visual evidence

7 screenshots in `screenshots/` (unit chart, review, submitted, history,
revision, validation, mobile FA). Reviewed: alignment, RTL, overflow,
contrast, touch targets — no defects remaining.

## 38.9 Test results

- Backend integration (new): 4/4 passed (`PortalPrescriptionTests`).
- Browser E2E (new): 2/2 passed (`mp38-evidence.spec.ts`, Chrome + Kestrel).
- Unit: 468/468; Architecture: 10/10 (this session).
- Portal regression slice (DentistPortal + PortalPrescription + CaseTracking +
  CustomerAccount): **23/23 passed** (`f38-portal.log`, EXIT=0).
- Full integration suite: **742/742 passed**, EXIT=0, 4 m 24 s
  (`f38-full-integration.log`). 738 prior + 4 new; no regressions.
- Frontend: `tsc --noEmit` exit 0; `vite build` passed earlier (Feature 37).

## 38.10 Acceptance matrix

| ID | Canonical Component | Backend | Frontend | Integration | Security | Tests | Evidence | Status | Remaining Work |
|---:|---|---|---|---|---|---|---|---|---|
| 1 | Digital Order Form | CaseService/PortalService | PortalOrder wizard | API + E2E journey | scope gates | 4 INT + 2 E2E | screenshots | Complete | none |
| 2 | Patient Information | opaque PatientRef + validation | patient step | draft test | cross-clinic blind | INT | E2E | Complete | none (no Patient entity by design) |
| 3 | Tooth Selection | IsValidFdi server | ToothPicker + text | invalid-FDI test | — | INT + E2E | unit screenshot | Complete | none |
| 4 | Restoration Types | catalog + retired check | catalog select | retired-item test | org-scoped | INT | E2E | Complete | none |
| 5 | Shade | required + system label | per-unit fields | draft test | — | INT | review screenshot | Complete | none (no guide catalog exists) |
| 6 | Implant Information | length rules, per-unit | conditional section | draft test | — | INT + E2E | unit screenshot | Complete | none (no compat catalog exists) |
| 7 | Materials | free-text requested | per-unit fields | distinct-units test | no inventory effect | INT | E2E | Complete | none |
| 8 | Instructions | Case.Notes + CaseLine.Notes | order + unit fields, display | notes persistence test | — | INT + E2E | history screenshot | Complete | none |
| 9 | File Upload | DigitalAsset pipeline | files section | upload E2E | case-bound, terminal refuse | E2E | review screenshot | Complete | none |
| 10 | Validation | ValidateLineAsync + endpoint validators | per-unit errors + summary | 422 tests | server authoritative | INT + E2E | validation screenshot | Complete | none |
| 11 | Draft/Submit | idempotent submit | wizard + review | double-submit test | scope gates | INT + E2E | submitted screenshot | Complete | none |
| 12 | Order Revision | ReviseAsync portal path | revision form + lock | revision test | 404/409 tests | INT + E2E | revision screenshot | Complete | line-level revision stays lab-side (documented) |
| 13 | Prescription History | whitelist + own reasons | history section | history test | lab reasons hidden | INT + E2E | history screenshot | Complete | none |
| 14 | Dental Terminology | ToothNumbering canonical | 4-locale strings | — | — | tsc + E2E FA | mobile-fa shot | Complete | none |
| 15 | Clinic Workflow | portal + intake + tracking | case-page integration | end-to-end E2E | account gates | 2 E2E | all shots | Complete | none |

## 38.11 Known limitations

- No Patient master (opaque ref is the product rule, REQ-CSE-09).
- No shade-guide/implant-catalog/material-lot catalogs (manual entry is the
  verified rule; nothing fabricated).
- Files are case-scoped (unit scope via notes/timing, not a unit-FK).
- Revision edits header fields; line reconfiguration after submit stays in
  the laboratory intake workflow.
- Revision notifications reuse tracking/in-app channels (no new center).

## 38.12 Changed files

Backend: `src/DentalLab.Application/Cases/CaseService.cs`,
`src/DentalLab.Application/Portal/PortalService.cs`,
`src/DentalLab.Api/Endpoints/PortalEndpoints.cs`,
`src/DentalLab.Api/Program.cs`. Frontend: `frontend/src/pages/PortalOrder.tsx`,
`frontend/src/pages/Portal.tsx`, `frontend/src/pages/PortalPrescription.tsx`
(new), `frontend/src/i18n/portalPrescriptionStrings.ts` (new),
`frontend/src/i18n/strings.ts`. Tests: `tests/.../PortalPrescriptionTests.cs`
(new), `frontend/e2e/mp38-evidence.spec.ts` (new). Docs:
`docs/evidence/digital-prescription/*` (9 files).

## 38.13 Product assessment

Yes to every question in §38.13 of the spec: real prescription creation,
correct patient scoping, multi-tooth independent units, persisted shade/
implant/material, scoped instructions, secure files, server validation,
save/resume, correct Order/Case linkage, idempotent submit, immutable
revisions with comparison via history, durable auditable history, consistent
localized terminology, complete end-to-end clinic→lab flow with correct
internal intake data, enforced isolation, FA RTL + EN LTR, desktop/tablet/
mobile. Commercial readiness depends only on business decisions outside this
feature (catalog curation, provider notifications), not on missing function.

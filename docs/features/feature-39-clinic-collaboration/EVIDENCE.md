# Feature 39 — EVIDENCE.md

## Backend

- `tests/DentalLab.IntegrationTests/PortalCollaborationTests.cs` — 13 tests,
  real API host + real SQL (`DentalLabOs_Test_Mp26`):
  participation-gated sessions, join/comment/resolve lifecycle, internal-asset
  blindness, ticket create/respond with note persistence + terminal refusal,
  version-bound approval isolation, note attachment rules, annotation CRUD +
  validation, history/files/participants scoping + projection hygiene,
  staff-only action rejection, targeted SSE hint delivery, read-only account
  containment, ticket-waiting notification privacy.
- Migration `20261110113811_M116_CollaborationAnnotations.cs` (additive).
- Suite log: `$env:TEMP\f39-full-integration.log` (full regression, Test DB).

## Frontend

- `frontend/src/pages/PortalCollaboration.tsx` + `frontend/src/i18n/portalCollaborationStrings.ts`.
- `tsc --noEmit` clean; `check-i18n` 0 problems; `vite build` succeeds.
- E2E: `frontend/e2e/mp39-evidence.spec.ts` — 2/2 passed (desktop-1280,
  real API `127.0.0.1:5299` + web `127.0.0.1:5290`, DB `DentalLabOs_Test_E2E`).
- Screenshots: `docs/features/feature-39-clinic-collaboration/evidence/`
  (12 PNGs, see UX-VERIFICATION.md table).

## Security

- See SECURITY.md for the control list and the per-test IDOR evidence.
- No production database touched (`DentalLabOs_Dev` never targeted; E2E and
  integration runs gated on `*test*` database names).

## Docs

- `docs/features/feature-39-clinic-collaboration/`: DISCOVERY.md,
  DOMAIN-MODEL.md, IMPLEMENTATION.md, PERMISSIONS.md, WORKFLOW.md, API.md,
  REALTIME.md, SECURITY.md, TEST-RESULTS.md, UX-VERIFICATION.md, EVIDENCE.md,
  FINAL-REPORT.md.
- Feature 38 evidence untouched (`docs/evidence/digital-prescription/`,
  742/742 recorded); Feature 37 evidence untouched
  (`docs/evidence/interactive-case-tracking/`).

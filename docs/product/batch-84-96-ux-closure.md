# Batches 84–96 UX Closure (frontend-only, no backend changes)

Scope: close the UI/UX gaps found in the 84–96 audit. No backend, migration,
permission or seed changes; all data still comes from the real permission-guarded
endpoints. Dev read-only; Test/Test_E2E isolated only.

## Fixes

1. Breadcrumb (`components/layout.tsx`): `knownRouteKeys` now includes
   `quality`, `qualityCenter`, `knowledge`, `integrations`, `partners`,
   `analytics`, `enterprise`, `academy`, `records`, `subscription`, plus the
   `quality-center → qualityCenter` slug mapping (previously only `price-lists`
   was mapped). Section pages no longer render `—`.
2. Command palette record search (`components/layout.tsx`): added
   partners (`/partners`, client-filtered), knowledge documents
   (`/knowledge/documents?q=`) and academy courses (`/workforce/courses?q=`,
   direct fetch — that family is ctx-derived, not org-scoped). Same rule as the
   existing groups: 403/empty hides the group; navigation never breaks.
3. Batch84 chart deep-link: new route `cases/:caseId/chart` (`CaseChartPage`,
   re-exported from `Cases.tsx`) rendering the same read-only
   `/cases/:caseId/chart` payload via `Odontogram`; case detail chart section
   links it (`chartOpenFull`); back link (`chartBackToCase`). No chart table,
   no invented findings — the embedded view is untouched.
4. Batch95 mocked E2E (`e2e-mock/batch95.spec.ts`): ops health honesty
   (`unverified` backup) + release version contract.
5. Batch84 chart mocked E2E (`e2e-mock/batch84-chart.spec.ts`): full chart
   renders per-case with a correctly-targeted back link.
6. i18n: `chartOpenFull` + `chartBackToCase` in fa/en/ar/de (key parity kept).

## Evidence

- `npx tsc --noEmit` clean; `npm run test:unit` 27/27; `vite build` green;
  `check-i18n` key-sets equal 2186×4 (remaining FAIL lines pre-existing in
  Studio/Finance/Governance, untouched).
- Mocked full suite: 97/97 (incl. pre-existing batch84 2/2, new batch84-chart,
  new batch95 2/2).
- Real E2E on isolated `:5299/:5290`: dental-chart 2/2 (no regression from
  the chart-section link edit) + saas 2/2.
- Backend suite untouched by this change (frontend-only); full integration
  re-run: 559/559, unit 113/113, arch 8/8.

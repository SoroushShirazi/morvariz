# Implementation Changelog

Frontend-only. No backend, API, database, auth, or tenant-isolation changes (`git status` confirms; backend suites unaffected).
1. `PortalOrder.tsx`: added `saveAndGo(goStep)` (persist-when-saveable, else plain navigate — never traps); all step Back/Continue buttons route through it; nav buttons `disabled={busy}` (closes navigate-during-save race). Fixes draft-loss on in-wizard navigation; refresh-before-first-save remains impossible without a backend contract change (documented).
2. `Login.tsx`: method tabs replaced with shared `SegmentedControl` (roving tabindex, arrows/Home/End, RTL-aware); identical labels/behavior otherwise.
3. `strings.ts` (+9 keys × fa/en/ar/de): `unavailable`, `inactive`, `sku` (=`SKU` all locales), `viewIso/viewFront/viewLeft/viewRight/viewBack/viewTop` (localized camera names).
4. `Reports.tsx`: error-count `title={t.unavailable}`. `Governance.tsx`: inactive branch pill `{t.inactive}` (was misleading `t.remove`). `Inventory.tsx`: 2× `SKU` → `{t.sku}`. `Studio.tsx`: preset buttons use localized labels + titles. `Portal.tsx`: pager buttons gain `aria-label={t.prevPage/nextPage}` + RTL-aware arrows (Governance pattern).
Validation: `tsc --noEmit` exit 0; `npm run build` exit 0. No secrets touched. No files deleted.

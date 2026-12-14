# Morvariz — Implementation Log (master mission, 2026-10-21)

## M25a Baseline
- Verified: master @ e67078e, clean tree, no remote. Build 0/0, backend 189/189.
- 8 required docs created as thin layers over existing authorities (this set).

## Rules for entries below
Each entry: files → behavior → tests (counts) → commit. No entry without evidence.

## M25b Track A — prompt removal, confirms, queue deep links (2026-10-21)
- Files: `frontend/src/components/ui.tsx` (+ConfirmDialog/+ReasonDialog),
  `frontend/src/i18n/strings.ts` (+`reasonTooShort` ×4 → 611 keys),
  `Members.tsx`, `CatalogItemDetail.tsx`, `ClinicDetail.tsx`, `Pricing.tsx`,
  `Governance.tsx`, `CaseDetail.tsx`, `Inventory.tsx`, `Queue.tsx`,
  `frontend/e2e/ux-hardening.spec.ts` (new), `finance.spec.ts`, `files.spec.ts`,
  `frontend/README.md`, `docs/product/UX_AND_ACCESSIBILITY_STANDARDS.md`.
- Behavior: zero `window.prompt/confirm/alert` call sites; destructive actions explain
  effect first; queue filter/tab/page state persists in URL across reload/share.
- Tests: tsc 0 errors; vite build clean; backend 189/189; full E2E 160/160
  (156 prior + 2 new × 2 viewports) incl. mobile-390; i18n audit PASS (611×4).
  Two spec updates were honest flow updates (issue-confirm, delete-confirm), not
  weakened assertions — the new dialog steps are asserted visible/clicked.

## M25c Track A UX-05 — ops loading honesty (2026-10-21)
- Files: `frontend/src/pages/Home.tsx` (opsPending placeholder, inline ops ErrorBox
  + retry, failure no longer blocks dashboard), `frontend/e2e/ux-hardening.spec.ts`
  (+2 tests), `docs/product/UX_AND_ACCESSIBILITY_STANDARDS.md`.
- Behavior: ops KPI cards render "—" while their queries load; an ops-query failure
  surfaces `role=alert` with retry inside the Operations section; recovery clears it.
- Tests: tsc 0 errors; dashboard.spec 3/3 ×2 viewports; ux-hardening 4/4 desktop,
  4/4 mobile-390; zero pageerrors.

## M25d Track A UX-08 — resend honesty (2026-10-21)
- Files: `frontend/src/pages/Login.tsx` (ApiError → "sent"; transport failure →
  inline ErrorBox, form kept), `frontend/e2e/ux-hardening.spec.ts` (+1 test),
  `docs/product/UX_AND_ACCESSIBILITY_STANDARDS.md`.
- Behavior: offline resend no longer reports success; retry after reconnect sends.
- Tests: tsc 0 errors; ux-hardening 5/5 ×2 viewports; auth.spec 7/7 ×2 (no regressions).

## M25e Track A UX-07 — audit pager and filter (2026-10-21)
- Files: `frontend/src/pages/Governance.tsx` (draft+Apply filter, back/next pager
  with `prevPage`/`nextPage` labels, pager on empty pages, actor `title`),
  `frontend/src/i18n/strings.ts` (+`apply`/`prevPage`/`nextPage` ×4 → 614 keys),
  `frontend/e2e/ux-hardening.spec.ts` (+1 test), UX standards doc.
- Caught during testing: empty page 2 stranded users (pager hidden) — fixed by
  rendering the pager outside the data branch.
- Tests: tsc 0 errors; i18n audit PASS (614×4); audit test ×2 viewports;
  workspace.spec audit test unbroken.

## M25f Track A UX-06 — explicit currency and unit (2026-10-21)
- Files: `frontend/src/pages/Catalog.tsx` (+unit/+currency inputs),
  `frontend/src/pages/Pricing.tsx` (+currency input), `frontend/e2e/ux-hardening.spec.ts`
  (+1 test: EUR item + EUR list, both viewports).
- Behavior: no silent USD/unit on create; visible defaults remain editable; server
  3-letter validation unchanged. crm.spec unbroken (defaults preserved).
- Track A backlog is now EMPTY (UX-03 rejected, all others done).

## M25h Track D installer — scripts + API support (2026-10-21)
- Files: `deploy/windows/{Publish,Install,Uninstall}.ps1` (new),
  `src/DentalLab.Api/Program.cs` (--migrate, Frontend:Path hosting + guarded
  fallback, opt-in WindowsService), `src/DentalLab.Application/Persistence/
  IDatabaseMigrator.cs` + `Infrastructure/.../EfDatabaseMigrator.cs` (new port),
  DI registration, WindowsServices package (centrally pinned 10.0.13),
  `.gitignore` (stage/ excluded), deployment doc + readiness updated.
- Fixes en route: Api→EF arch violation rerouted through the port; 2 pre-existing
  build warnings eliminated (duplicate using, log-template placeholder); em-dash
  mojibake broke PS 5.1 parsing (scripts now ASCII-only); Publish path bugs
  (param-default $PSScriptRoot, miscounted levels) fixed and verified.
- Tests: build 0/0; backend 189/189 (arch gate green); Publish.ps1 exit 0;
  --migrate 12/12 on empty DB; hosted bundle: ready 200, shell at / + /login,
  problem+json preserved, dev-tools 404 in Production. NOT run (no admin):
  sc.exe round-trip, ACL path, clean-VM install.
- Known gap: service registration + full install/uninstall round-trip unverified.

## M25g Track C PWA — installable shell + honest offline (2026-10-21)
- Files: `frontend/public/manifest.webmanifest`, `frontend/public/sw.js`
  (hand-written, versioned caches, API never cached), `frontend/public/icons/`
  (5 brand PNGs), `frontend/index.html` (manifest/theme/touch wiring),
  `frontend/src/main.tsx` (PROD-only + secure-context registration),
  `frontend/e2e/pwa.spec.ts` (new, preview-gated with honest skip),
  `docs/architecture/DEPLOYMENT_AND_INSTALLATION.md` (new).
- Behavior: installable standalone app; offline reload serves cached shell and
  boots the product; API calls fail honestly offline (never stale).
- Tests: build clean (PWA assets in dist); pwa.spec 4/4 ×2 viewports against
  `vite preview :4173`; skip path verified (4 skipped, preview down); full dev
  suite unaffected (SW never registers in dev).

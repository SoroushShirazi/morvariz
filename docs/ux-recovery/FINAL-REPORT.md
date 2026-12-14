# FINAL REPORT — UX recovery, 2026-11-14 (Partial)

## A. Executive summary

Before: no configurable workflow engine, no org structure, no role context, no
global search, and a totals-based 4-item onboarding checklist — core journeys
(J4–J9) were unimplementable in the UI. After: all five gaps are implemented
end-to-end (backend + migration + endpoints + 7 pages + shell wiring) and
verified against the live stack in Persian RTL with zero console errors. The
recovery is **Partial**: code-complete and browser-verified at DOM/network
level, with screenshots, full test runs, and 4 polish items outstanding.

## B. Root causes

See ROOT-CAUSE-ANALYSIS.md (R1–R15). All P0 causes fixed, including the
`real`-vs-`float` column mismatch found live (500 on create → ALTER to float →
create 200, publish 200), plus the 2026-11-14 user-reported round: English-only
academy prose (rewritten fa-first in 4 locales) and sidebar defects (overview
label, missing tasks/workflows entries + active state, group persistence).

## C. Design system

Unchanged architecture; see DESIGN-SYSTEM.md / COMPONENT-INVENTORY.md. New
code reuses `Page/Section/Pill/Button/SecondaryButton/Dialog/Popover/Pager/
Empty/Skeleton/ErrorBox/Timeline/useMutation/useApi` with no new tokens or
competing components.

## D. Route-by-route status

Complete: workflows, workflow-instances/:id, tasks, onboarding, search.
Partial: org-structure (member picker next), workflows/:id (structural editor;
visual canvas next). Preserved: all 60+ pre-existing routes (none removed).

## E. Module-by-module changes

See MODULE-REDESIGN-MATRIX.md. No fake data, no dead buttons.

## F. Backend/API changes

See API-INTEGRATION-MATRIX.md. 5 endpoint modules, 4 new permissions,
`NotificationService.WorkflowTaskAssigned` + `workflow` category, `IAuditWriter`
on all mutations, `MemberHomeLayout.ActiveRoleId`.

## G. Database changes

M124 (`20261113071726_M124_WorkflowEngineAndOrgStructure`): schemas `org` +
`workflow`, 16 tables, `MemberHomeLayouts.ActiveRoleId`, 25 indexes (all
`IX_`/`UX_` per config). Amended 2026-11-14: PositionX/Y `real`→`float`
(matching domain `double`); dev DB altered + verified. Designer/snapshot
regeneration pending (blocked by §K lock).

## H. Responsive verification

Code-level: Page/Section contract, wrap rows, bottom-sheet dialogs, 44px
targets, `min-w-0` discipline. DOM verified at 559px mobile width. Full
1440/1280/768/390 matrix scheduled with visible desktop.

## I. RTL/LTR verification

`npm run verify` green. Live fa RTL walkthrough: login, dashboard,
org-structure, workflows, builder, publish, tasks, onboarding, search —
correct direction, Jalali dates, LTR `.tnum` islands, 0 console errors. EN LTR
spot-check scheduled with matrix.

## J. Accessibility

See ACCESSIBILITY-REPORT.md. Construction-level gates pass; axe/lighthouse
scheduled.

## K. Test results

See TEST-RESULTS.md. `npm run verify` PASS; Domain/Application/Infrastructure
0 errors; UnitTests 564/564; Api compiles (redirect build); M124 applied;
live E2E proof (create/publish/tasks/onboarding/search/role-context) all 200s
except honest 409 on duplicate name. Architecture/Integration runs blocked by
PID 3600 lock; E2E 47 red pre-existing.

## L. Browser evidence

Live DOM + network + console transcripts (this session); screenshots blocked
headless — manifest records the blocker, no pixels fabricated.

## M. Changed files

Backend: `Domain/{Workflows/WorkflowEngine.cs,Organization/OrgStructure.cs,
Identity/Membership.cs}`, `Application/{Workflows/Engine/*,OrgStructure/*,
Search/*,Onboarding/*,Identity/{PermissionCatalog,HomeLayoutService},
Notifications/NotificationService}`, `Infrastructure/{Workflows/WorkflowStore,
OrgStructure/OrgStructureStore,Persistence/{OperationsDbContext,
Configurations/{WorkflowEngine,OrgStructure}Configurations,
Migrations/M124*},DependencyInjection}`,
`Api/{Program,Endpoints/{WorkflowEngine,OrgStructure,GlobalSearch,
Onboarding,RoleContext}Endpoints}`.
Frontend (this round adds): `components/academyLearn.ts` (localized content
model + full fa/en/ar/de rewrite, version 2), `pages/Academy.tsx` (localized
render, badge removed), `components/academyTour.tsx` (localized step body),
`components/academyLearn.test.ts`, `components/layout.tsx` (overview label,
tasks/workflows dests + icons + perms, routeKeyOf, persisted openGroups),
`components/navMeta.ts` (NavLabelKey, LANDING, destPath, read/writeNavGroups),
`theme/prefs.ts` (`navGroups` key).

## N. Remaining issues

See KNOWN-LIMITATIONS.md (8 items, none hidden).

## O. Final assessment

**Partially complete.** The implemented scope is real, wired, and
browser-verified; the remaining work is bounded polish (canvas, picker, task
attachments, TOTP decision), blocked runs (PID 3600), and evidence capture
(visible desktop). Nothing is marked Complete on compilation alone — every
Complete above has a live 200 + DOM transcript behind it.

## Q. Wave-1e close-out (2026-11-14, evening)

1. Studio infinite-loop fix (`Studio.tsx` onStats guard + memoized `boxIds`,
   `ModelViewport.tsx` joined-key dep): Playwright probe 0 console errors,
   39,728 triangles, real dims; `studio.spec.ts` sample/corrupt/GLB tests pass.
2. Landing footer redesigned (Large-Type dark, footer.design gallery):
   numbered 01–09 nav, CTA band, cropped giant wordmark, meta bar with
   `Back to top` (`footerTop` ×4 locales); `landing.spec.ts` 29/29 desktop.
3. Real defect found via E2E: published hosts used `LoggingSender` (no
   dev-inbox) because sender selection ignored `IHostEnvironment`. Fixed
   (`DependencyInjection.cs` + `Program.cs`); smoke register writes
   `confirm-<guid>.txt`. `E2E_API_URL`/`E2E_INBOX_DIR` now route specs at a
   published host; 5199 relaunch still pending (see KNOWN-LIMITATIONS 11).
4. Studio E2E 10/10 pass on a single-brain stack (one :5199 host, fixed
   build). The earlier 6/10 reds were a split-brain artifact (seed :5198 vs
   UI :5199, separate file storage), stash-verified as non-regressions and
   now resolved by running one host. Documented in TEST-RESULTS.md +
   KNOWN-LIMITATIONS 10.
5. First genuine evidence PNGs landed (`evidence/`: landing footer fa/en/390
   + studio sample, all 0 console errors); SCREENSHOT-MANIFEST.md unblocked
   with the intro-race lesson recorded.
6. Gates: `npm run verify` exit 0, `npm run build` exit 0, UnitTests 571/571,
   Domain/Application/Infrastructure 0 errors. Integration/Architecture runs
   still blocked by PID 3600. Tree left uncommitted.

## P. Wave-1c/1d close-out (2026-11-14)

1. `npm run verify` green after stripping the UTF-8 BOM from
   `frontend/src/i18n/strings.ts` (4559 keys × 4 locales, `tsc` 0 errors).
2. `npm run build` green; `vitest` 80/80; `UnitTests` 571/571.
3. Browser re-verified 10+ routes with zero console errors and zero
   horizontal overflow: dashboard (real counts, continue-working labels),
   org-structure (honest empties), workflows + builder (PATCH 200 after the
   clone-then-save fix), instance history (localized action labels), tasks
   (paged contract), onboarding 6/7, search 2 hits, notifications
   (URL-synced filters), partners (honest empty), academy Learn (Persian).
4. Role switcher sends the role GUID in the JSON body and persists the
   server-normalized value; the compact drawer now receives `membershipId`
   so the switcher appears on mobile too.
5. Nav group toggle writes `dl.navGroups:<membershipId>` and survives
   reload (verified toggle → reload → storage read-back).
6. Unexpected same-day edits audited and kept (see TEST-RESULTS.md);
   `RotateCw` breakage absent. Tree left uncommitted.

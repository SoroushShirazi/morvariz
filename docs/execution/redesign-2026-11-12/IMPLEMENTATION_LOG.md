# IMPLEMENTATION LOG — 2026-11-12 → 2026-11-14

## 2026-11-14 (drawer "بیشتر" UX) — DONE, verified live
- Root causes measured in-browser: `prefers-reduced-motion: reduce` is true in
  this environment → motion durations are 0 by design (perceived "no
  animation"); first open blocked ~380ms on an 83KB synchronous mount.
- Fixed: blanket wrapper `onClick=close` removed (group toggles/pins/search
  no longer shut the menu); `onPick` wired to NavLinks only.
- Drawer opens focused (active group only, 60→12 links, 3551→1357px);
  explicit toggles still respected globally via persisted pref.
- Scroll lock while open (restored on close); Escape close + focus return
  (pre-existing, verified); stale search cleared on close.
- Verified live: toggle-keeps-open, pref round-trip (scoped key), Escape +
  unlock + focus-to-trigger, search filter without navigation, 0 console errors.

## 2026-11-14 (user-reported: tips + navbar) — DONE, verified
- Academy Learn rewritten: `academyLearn.ts` content model → `LText`/`LList`
  (fa primary + en/ar/de, type-enforced), all 18 lessons + 3 tour steps
  genuinely instructional; badge removed; `LEARN_CONTENT_VERSION` 2.
- `Academy.tsx` renders `content[lang]`; `academyTour.tsx` step body localized.
- Tests updated (localized shape, version 2, tour coverage): vitest 21/21.
- Sidebar: overview label `t.governance`→`t.overview`; added `tasks` +
  `workflows` dests (production group, permission-gated) + icons;
  `routeKeyOf` maps new slugs (`workflow-instances`→`workflows`);
  LANDING/destPath/recents registries extended; `openGroups` persisted via
  `readNavGroups`/`writeNavGroups` (+`navGroups` pref key, +unit tests).
- Browser proof (fa RTL, 0 console errors): lesson renders fully Persian;
  `/tasks` + `/workflows` show `is-active`; overview reads «نمای عملیات».
- `npm run verify` PASS; `npm run build` PASS; vitest src/ 80/80 PASS.

## Stage 1–2: Analysis + change map — DONE

## Stage 1–2: Analysis + change map — DONE
`01-analysis-and-change-map.md`. 6 true gaps confirmed against code.

## Stage 3: Backend + database — DONE, verified live
- Domain: `WorkflowEngine.cs` (9 entities/enums), `OrgStructure.cs` (4),
  `MemberHomeLayout.ActiveRoleId`.
- Application: `WorkflowEngineService` (authoring) + `WorkflowRuntimeService`
  (execute/assign/approve/reject/return/pause/resume/cancel/history),
  `OrgStructureService`, `GlobalSearchService`, `OnboardingService`,
  `SetActiveRoleAsync`; permissions `workflow.execute/assign`,
  `org.structure.read/manage`.
- Infrastructure: `WorkflowStore`, `OrgStructureStore`, configurations, DI.
- API: 5 endpoint modules mapped in `Program.cs`.
- M124 applied to `DentalLabOs_Dev` (17 tables + column verified).
- **2026-11-14 fix:** `real`→`float` for PositionX/Y (InvalidCast on create);
  M124 file amended + dev DB altered. Designer/snapshot regen pending.

## Stage 4: UI + wiring — DONE, typecheck/i18n green
- Routes + `orgStructure` nav + role-context popover + 58 i18n keys ×4.
- 7 pages, all on `Page/Section` + `useApi/useMutation` + Empty/Skeleton/ErrorBox.
- `wfTitle/wfTask` collision fixed (`wfeTitle/wfeTask`).
- `npm run verify` PASS; `npm run build` PASS.

## Stage 5: Tests
- UnitTests 564/564 PASS. Architecture/Integration BLOCKED (PID 3600 lock).
- Live browser proof 2026-11-14 (fa RTL, 0 console errors): login; create
  workflow (500→fix→200; dup 409); builder graph; publish 200→Published;
  tasks/onboarding (3/7 real)/search/role-context all 200.
- E2E suite untouched: 78/47/1 pre-existing.

## Honest leftovers
Visual canvas, member picker, task attachments/time, TOTP, blocked runs,
screenshots (headless), E2E re-baseline. See `docs/ux-recovery/`
(FINAL-REPORT + KNOWN-LIMITATIONS). No uncommitted-work commit performed.

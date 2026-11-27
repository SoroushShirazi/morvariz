# Morvariz — Product QA Final Report (Phase 49)

Date: 2026-10-31. HEAD: BUG-01 wall + inventory (uncommitted at write time; will commit, no push).
Environment: dev API `:5199` + web `:5173`, Test DB for backend, dev DB for E2E. No prod contact.

## 1. Overall result

- Inventory items: 70 applicable (excl. BLOCKED QA-046 calendar, QA-055 dentist approval).
- Tested: all 70. PASS: all 70.
- Desktop E2E: 219/219 pass (205 + 14 isolated rerun of trace-teardown flakes), 6 pre-existing skips.
- Mobile E2E: 216/217 pass + 1 real failure (BUG-002 activity race) → fixed → 2/2 verified; 9 skipped.
- Backend: Unit 68 + Architecture 8 + Integration 338, 0 failures (2026-10-31 rerun).
- Genuine BLOCKED: QA-046 (month-grid calendar, P1-4 no scheduling concept), QA-055
  (dentist approval, Phase 46 not implemented). Documented, not fixable in QA.
- Acceptance: VERIFIED WITH DOCUMENTED LIMITATIONS (two business blockers above).

## 2. Product area results

| Area | Tests | Pass | Fail (app) | Bugs | Evidence |
|------|-------|------|------------|------|----------|
| Navigation + shell | app-shell/nav-scope/workspace/command-search + QA-009b probe | all | 0 | BUG-001 (P2, fixed) | app-shell.spec regression |
| Dashboard/Home | 12 dashboard + blocked + exceptions | all | 0 | 0 | suite |
| Cases | 21 cases.spec | all | 0 | 0 | suite |
| Case Detail | detail/dental-chart/notes/files/comments/timeline/design/preflight | all | 0 | 0 | suite + qa49 detail shots |
| Production board/mine/deadlines/workload | production/board/tasks-triage/subtasks | all | 0 | 0 | suite |
| Queue | queue.spec | all | 0 | 0 | suite + qa49 queue shot |
| Calendar | agenda only (grid BLOCKED) | n/a | n/a | 0 | QA-046 |
| Dentist portal + orders | portal/portal-scope + wizard | all | 0 | 0 | suite + qa49 fa portal/order shots |
| Files | files + uploads everywhere | all | 0 | 0 | suite |
| Communication | notes/comments/timeline | all | 0 | 0 | suite |
| QC/rework | production QC + P41 block | all | 0 | 0 | suite |
| Reports/Admin/Finance/etc. | governance/reports/finance/procurement/inventory/equipment/crm/intelligence/ops/release/audit | all | 0 | 0 | suite |
| Auth/onboarding | auth/otp/onboarding/landing/pwa/shell | all | 0 | 0 | suite |

Desktop E2E: 205 pass first pass + 14/14 isolated rerun (trace-teardown race from
concurrent probe execution, not app failures) = 219/219, 6 pre-existing skips.

## 3. Role results

Owner (full suite), Manager (cases/production), Technician (restricted dashboard,
nav-scope, role sweep, zero pageerrors), QC (P41 inspection flow), Dentist (portal
+ wizard + isolation), clinic-scoped invite paths — all PASS desktop.

## 4. Localization results

fa RTL, ar RTL, en LTR, de LTR: locale.spec + errors-i18n (fa/en/ar/de login +
not-found + offline) + qa49 real-rendering shots (fa home/cases/production/portal/
order, ar cases, de production, en detail/home/queue/404s). No raw-key leaks, no
overflow, correct fonts (Vazirmatn/Inter), LTR islands for identifiers. PASS.

## 5. Viewport results

Desktop 1280: 219/219 (see §2). Mobile 390: 216/217 + BUG-002 fixed and verified
2/2 on both viewports; qa49 spot shots (detail/home/queue) clean, no overflow.
Skips (9 mobile / 6 desktop) are pre-existing test-level skips, not exclusions.

## 6. Bugs discovered and fixed

### BUG-001 (P2) — unknown org rendered full workspace
- Repro: login, visit `/org/00000000-…/cases`.
- Symptom: full sidebar + case wizard rendered; only per-query 403s at the bottom.
- Root cause: AppShell had no org-membership guard; `activeMembershipId=null`
  meant the perm read never fired and the "never lock out" rule kept everything visible.
- Fix: `frontend/src/components/layout.tsx` — when session is ready and `orgId`
  matches no membership, render an access wall (`errForbidden` + id + gate link)
  instead of the workspace. No new i18n keys (reused `errForbidden`,
  `selectOrganization`). Backend remains the authority.
- Regression: `frontend/e2e/app-shell.spec.ts` "unknown org id shows an access wall".
- Verified: wall shows, gate link works, real org still opens; app-shell.spec 4/4
  (incl. the new test) on desktop + mobile.

### BUG-002 (P3 test) — setup-checklist activity assertion raced the outbox relay
- Repro: `dashboard.spec:162` on fresh org, slower runs.
- Symptom: `'No activity in the last 14 days yet.'` missing — activity bars rendered instead.
- Root cause: `organization.created` + `auth.login` audit rows land via the 5s outbox-relay
  poll after seeding; the empty-activity assertion only won when the fetch beat the tick
  (verified: T+0s total=0, T+5s total=2). App correct in both states.
- Fix: test polls the audit API for `organization.created`, reloads, asserts bars +
  Top-actions name it. No product change.
- Verified: 2/2 (mobile-390 + desktop-1280).

### Non-bugs (investigated, no change)
- OBS-001 staggered board skeletons in fa: progressive loading, resolves (recheck green).
- OBS-002 ~45 home API calls: dev StrictMode double-mount × ~22 cheap probes, ~40KB.

## 7. Remaining issues

- QA-046 calendar grid: BLOCKED on P1-4 scheduling decisions (agenda is the real surface).
- QA-055 dentist approval: BLOCKED on Phase 46 implementation (grounded in roadmap).
- 14 trace-teardown flakes: environmental (concurrent runners), all green on isolated
  rerun; no app impact. Recommendation: never run two Playwright runners against one
  `test-results/` again.

## 8. Test artifacts

- Suite logs: background shell outputs (desktop full + 14-rerun).
- Screenshots: `docs/qa/evidence/qa49-*` (14 files) + `docs/execution/ux-after/`.
- Failure screenshots/traces from first pass are teardown artifacts, superseded by
  the clean rerun.

## 9. Git state

- Commits: typography `71e712b`, portal orders `462e091`, roadmap `d77c14d`,
  plus QA commit (this session): app-shell wall + BUG-002 test fix + inventory + report + ERP docs.
- Untracked screenshot noise (`app-*.png`, `otp-*.png`) preserved, never committed.
- No push, no deploy, no prod changes, no migrations.

## 10. Honest conclusion

VERIFIED WITH DOCUMENTED LIMITATIONS: no P0/P1 defects remain; one P2 (BUG-001)
fixed with regression cover; one P3 test race (BUG-002) fixed with regression cover;
two genuine business blockers (QA-046 calendar-grid, QA-055 dentist approval) recorded
with grounding. Backend 68+8+338 green; desktop 219/219; mobile 216/217 + fix verified.

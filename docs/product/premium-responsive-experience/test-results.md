# Test Evidence — MP10 Premium Responsive Experience

Scope: `frontend/` workdir, Test stack `:5199`/`:5190`. Dev `:5173` untouched. No backend changes — backend suites not run (shared-DB risk).

| Suite | Command | Result |
|---|---|---|
| TypeScript | `npx tsc --noEmit` | clean |
| i18n parity | `npm run check-i18n` | 2400 keys × 4, 0 problems (no key changes) |
| Unit | 7 files (pager, notifications, locale, dataWorkspace, academyLearn, navMeta, dashboardWidgets) | 50/50 |
| Responsive E2E (new) | `playwright --config playwright.mock.config.ts e2e-mock/mp10.spec.ts` | 4/4 (overflow matrix 390/768/1440, drawer navigation, FA RTL) |
| Notification E2E | `mp08 + notifications` | 8/8 (unaffected by title/surface-2 changes) |
| Full mocked suite | `playwright --config playwright.mock.config.ts` | 135/136 — sole failure is the known pre-existing MP07 timing probe (`mp07.spec.ts:204`: seeds Normal, filters Rush, expects ref visible; fails identically in isolation; untouched) |
| Re-verification (this pass) | `tsc` clean; `check-i18n` 2400×4 clean; vitest 50/50 (7 files); `mp10` 4/4 | all green, no code changes since evidence capture |
| Evidence captures | real `playwright.config.ts` runs | 10 PNGs, all passing, all inspected |

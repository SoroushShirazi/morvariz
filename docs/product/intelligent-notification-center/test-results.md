# Test Evidence — MP08 Intelligent Notification Center

Scope: frontend workdir (`C:\...\proud-wolf\frontend`), Test stack API `:5199` / web `:5190`. Dev `:5173` untouched. No backend changes — backend suites not run (shared-DB risk); backend behavior verified through the API surface in browser tests.

| Suite | Command | Result |
|---|---|---|
| TypeScript | `npx tsc --noEmit` | clean |
| i18n parity | `npm run check:i18n` | 2400 keys × 4 locales, 0 problems (19 new notif* keys: workforce category, 5 workforce titles+hints, action-required, Today/Yesterday/Earlier, no-unread, no-match, channel title+body) |
| Unit | `npx vitest run src/notifications.test.ts` | 4/4 (action-required matrix incl. unknown-safe; day keys incl. invalid; category labels incl. workforce+raw fallback; workforce COPY incl. unknown fallback) |
| Unit neighbors | locale, dataWorkspace, academyLearn, navMeta, dashboardWidgets | 45/45 with notifications.test.ts (6 files) |
| MP08 mocked+real | `playwright --config playwright.mock.config.ts e2e-mock/mp08.spec.ts` | 4/4 on real Test backend: real assign → tech bell badge → center row + action-required pill → open canonical record → mark read persists + badge clears; bulk mark-selected-as-read per-record counts + unread cleared; workforce titles/category/module-link + unknown fallback + category filter (mock honors `?category=` like server); FA RTL + mobile header bell |
| Pre-existing mocked | `... e2e-mock/notifications.spec.ts` | 4/4 (incl. fixed final assertion: unread-filtered empty now expects differentiated `notifNoUnread`, not generic `noNotifications`) |
| Full mocked suite | `playwright --config playwright.mock.config.ts` | 131/132 — single failure is pre-existing MP07 timing probe (`mp07.spec.ts:204`: seeds Normal case, filters Rush, expects ref visible — contradictory; fails identically in isolation; untouched, out of MP08 scope) |
| Evidence captures | real `playwright.config.ts` runs | 10 PNGs, all passing |

Backend suites: not run (zero backend changes; shared-DB risk). Outbox/retry/dead-letter verified by code audit (generic relay, 5s poll, backoff, dead-letter, no notification handlers — left alone, documented in architecture.md).

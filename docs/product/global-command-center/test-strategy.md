# Test Strategy (MP03)

- Unit (`vitest run src/components/navMeta.test.ts`, 8 tests, ~230ms): landing validation/mapping, recents cap/dedupe/org-scope/malformed-drop, favorites toggle/remove/type-guard, pins cap/malformed.
- Mocked browser E2E (`e2e-mock/mp03.spec.ts`, 5 tests): scope filters modules vs records; exact identifier navigates to the record; permission-gated commands execute real navigation + suggestions show recents/pins; exact case match offers chart + studio related links; partial source failure is disclosed (route abort).
- Real browser E2E (isolated Test stack): existing `command-search.spec.ts` updated for the new UI contract (dedup rule, Commands section); app-shell/nav-scope/dashboard/account suites guard no-regressions (is-active uniqueness, link counts, jitter).
- Deliberately not added: backend integration tests (no backend changes); search-ranking fuzz tests (ranking is a fixed priority list, covered by the exact-match E2E + unit-adjacent MP02 tests); load tests (bounded pageSize=5 queries need none).

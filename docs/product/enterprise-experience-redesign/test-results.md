# Test Results (MP01)

Isolated Test stack (`:5199/:5190`), `frontend/`:
- `npx tsc --noEmit` — clean (before + after Wave 1).
- Mocked full suite — **102 passed** (post-Wave-1).
- Real: app-shell + nav-scope + command-search + dashboard — **42 passed / 8 pre-existing viewport skips**.
- Wave-1 verification spec (temp, since removed): EN eyebrow + FA eyebrow — **2 passed**; screenshots retained.
- Wave-2 verification spec (temp, since removed): light dashboard + members + dark dashboard — **2 passed**; screenshots retained.
- Post-Wave-2 regression: real app-shell + nav-scope + command-search + dashboard — **42 passed / 8 pre-existing skips** (same suites as Batch109 gate).
- No new tests added: Wave 1 changes display strings only and is covered by existing specs (none assert the old eyebrows — verified by grep pre-change).

Mocked vs real distinguished throughout; no test asserts a mock as E2E.

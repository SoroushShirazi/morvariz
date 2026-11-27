# Batch73 — Test Results

Isolated stack for all browser work: API `:5299` (DentalLabOs_Test_E2E) +
WEB `:5290`, run tags `b73real/b73fix*/b73mock/w73flow`. No Dev contact.
Test-DB `:5199` API used only for the Kestrel repro. Foreign `:5173` untouched.

## Real browser E2E, exact current worktree (playwright.config.ts) — 85/85
| Batch | Specs | Result |
|---|---|---|
| shell + auth | 21 tests | 21 passed |
| cases, queue, production, desk, governance | 40 tests | 40 passed (after fixes below) |
| finance, finance-ledger, portal, board, workspace | 24 tests | 24 passed (after fixes below) |

Initial failures (7) and dispositions — ALL test-side, product behavior verified intact:
- `production.spec.ts:339` **my regression**: prepended `E2E_RUN_TAG` broke
  `startsWith('e2e-proddep-')`. Fixed to append-scheme; re-ran green.
- `cases.spec` ×4 **pre-existing drift**: pagination footer changed
  (`1 · 25` era text gone; current `total: 25` + `1 / 1`) and per-line
  validation `<ul>` (added after the test) collides with `getByLabel(/Catalog
  item/)`. Updated to current-UI assertions (`total: N`) and `combobox` role.
- `portal.spec` ×2 (same validation-list collision in the order wizard) and
  `workspace.spec` ×1 (`getByText('Triangles')` now also matches the newer
  "Degenerate triangles" stat → exact match). Same class of pre-existing drift,
  fixed test-side; behaviors re-verified green.

## Mocked layer (playwright.mock.config.ts) — 35/35
32 pre-existing + 3 new `workflow73.spec.ts` (production board + start,
portal list + note reply, CaseDetail QC list + record) — all first-try green
except none; run against the isolated stack (E2E DB bootstrap).

## Backend (`dotnet test`, full solution)
- Unit 77/77, Arch 8/8, Integration **414/414** (was 403; +11 new: complete
  race, parallel dedup, dual relay/runner, transactional payment, 2
  resilience/security, 3 ProblemFactory codes, 1 perf baseline).
- One first-run-only finding during development (dual-relay probe ran twice):
  investigated, proven to be the documented at-least-once execution contract
  (single ownership held), test corrected to assert the true property.

## Not run
Full 47-spec gate (budget; mechanism supports it unchanged). Multi-project
(mobile-390) runs: desktop-1280 only in this batch.

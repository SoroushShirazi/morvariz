# Batch75 — Test Results

## Backend (`dotnet test`, full solution) — 503/503
- Unit 77/77, Arch 8/8, Integration **418/418** (+4 new `Batch75EquipmentTests`:
  search filters + validation; queue filters + window + validation;
  cross-org blindness; asset link/list/duplicate/unlink + cross-org blind).

## Mocked browser (`playwright.mock.config.ts`) — 37/37
- 35 pre-existing + 2 new `equipment75.spec.ts` (registry filter + queue/
  schedule render; link dialog search + link POST), run against own-tree
  vite `:5190` + Test API auth bootstrap.

## Real browser (isolated stack `:5290`→`:5299`, E2E DB) — `equipment.spec.ts` 2/2
- Registry/transitions/maintenance/overdue (extended with status + text
  filter assertions this batch).
- Documents link/unlink end-to-end (API PNG upload + UI link dialog + unlink
  confirm). One test-side fix during verification (dialog needed a Close
  button — added to product as well).

## Failures fixed in-batch (all test-side, product behavior verified intact)
- Mocked: two unscoped assertions (Status select ×2 sections; machine name
  also in queue rows) → section-scoped.
- Real: link dialog left open blocking Unlink click → added Close button.
- No product regressions introduced (full suite green before and after).

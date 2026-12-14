# Batch75 — Security & Tenant Verification

## New-attack-surface review (all additive, all gated)
- `GET /equipment?q&status&location`: `equipment.read`; org-path mismatch → 403
  before service; cross-org search → empty (service-level org scoping, proven
  by `Batch75EquipmentTests.Equipment_Search_And_Queue_Are_Blind_Cross_Org`).
- `GET /maintenance?status&dueFrom&dueTo`: `equipment.read`; same 403/blind
  shape; cap 200 bounds exposure.
- Asset links: list `equipment.read`; link/unlink `equipment.manage` +
  suspended-org write block; blind-404 on foreign equipment OR asset
  (including soft-deleted); duplicate → 409; concurrency → 409. Audit rows
  `equipment.asset-linked/unlinked` (no file bytes in audit).
- No new anonymous surface; no permission weakened; `downtime.record` left
  unused rather than wired to invented semantics.

## Reused guarantees (unchanged, green in full suite)
- Cross-org blind-404s, suspended-org write blocks, 422 validation, 409
  conflicts, audit-on-mutation, concurrency RowVersion — all covered by
  `EquipmentTests` (pre-existing 2 tests) + new `Batch75EquipmentTests` (4).
- CSV export: client-side over already-authorized rows, BOM + `csvCell`
  formula guard (`= + - @` + tab/CR), no secrets in columns.
- Copy-link: current filtered registry URL only (no tokens/PII — auth stays in
  memory + HttpOnly cookie); clipboard-denied fails silent.
- Palette equipment group: same permission-guarded search endpoint as the page
  (403/401 degrade to hidden group, never break navigation).
- Preview/download reuse `/files/{id}/content` authorization per file.

## Test inventory (Batch75)
- `Batch75EquipmentTests` (4): search filters + validation; queue filters +
  window + validation; cross-org blindness (search/queue/get); asset
  link/list/duplicate/unlink + cross-org blind + relink.
- `e2e-mock/equipment75.spec.ts` (2): registry filter + queue/schedule render;
  link dialog search + link POST.
- `e2e/equipment.spec.ts` (+1 real): registry filters; asset link/unlink
  end-to-end (isolated E2E DB).

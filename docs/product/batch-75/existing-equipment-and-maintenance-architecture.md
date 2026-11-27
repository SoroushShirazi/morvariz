# Batch75 — Existing Equipment & Maintenance Architecture (reused, not rebuilt)

Authoritative map (verified this batch via subagent + direct reads):

## Domain (`DentalLab.Domain.Equipment/Equipment.cs`)
- `Equipment`: OrgId tenant, Name/Model/Serial[UQ per org]/Location/Status/
  StatusReason/CreatedBy/RowVersion. No FKs anywhere (ADR-0008).
- `MaintenanceOrder`: OrgId, EquipmentId (logical Guid ref, re-checked by
  service), Title/Notes/DueDate real, Status Open→Done|Cancelled terminal,
  CloseNote mandatory 3–1000, ClosedBy/ClosedAt.
- `EquipmentAssetLink` (NEW Batch75, additive): OrgId/EquipmentId/AssetId/
  CreatedBy/CreatedAt + UX(Org,Equipment,Asset). No FKs, same ADR-0008 rule.
- Statuses: `EquipmentStatus{Active,OutOfService,Retired}`,
  `MaintenanceStatus{Open,Done,Cancelled}`.

## Services (`Application/Equipment/EquipmentService.cs`)
Reads need `equipment.read`; registry writes `equipment.manage`; retiring
`equipment.retire`; closing `maintenance.execute`; asset link/unlink
`equipment.manage` + suspended-org write gate; asset list `equipment.read`.
Every mutation audited; blind-404 cross-org; concurrency → 409.
New: `SearchAsync` (q/status/location + validation), `ListOrdersAsync`
(status/due window, cap 200), `Link/Unlink/ListAssetsAsync`.

## Endpoints (`Api/Endpoints/EquipmentEndpoints.cs`, 15 routes)
Legacy 11 unchanged. New: `GET /orgs/{id}/equipment?q&status&location`,
`GET /orgs/{id}/maintenance?status&dueFrom&dueTo` (cap 200),
`GET|POST /equipment/{id}/assets`, `DELETE /equipment/{id}/assets/{assetId}`.
Auth: org-group 403 on tenant mismatch; id-group 401 anonymous; perms
`equipment.read/manage/retire`, `maintenance.execute`. `LinkEquipmentAssetRequest`
+ validator registered in Program.cs.

## Stores & schema
Ports `IEquipmentStore.SearchAsync`, `IMaintenanceOrderStore.ListByOrgAsync`,
`IEquipmentAssetLinkStore` (Exists/List/Add/Remove). EF configs: existing
indexes untouched; new table `equipment.EquipmentAssetLinks` + UX + IX.
Migration `M75_EquipmentAssetLinks` contains ONLY the new table (verified).
`Program.cs` registers the new validator + existing DI covers the new store.

## Explicitly NOT built (verified absent, documented as boundaries)
- No equipment↔production/inventory/asset-link(workbench/notifications
  relations in domain or services (`downtime.record` permission unused).
- No calibration/OQ-S1, downtime windows, assignment guards (comments only).
- No portal equipment surface; no custom roles; no maintenance SLAs.

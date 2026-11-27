# Batch75 — Asset & Inventory Integration (T6/T7)

## Equipment documents (T6 — implemented)
New explicit link table `EquipmentAssetLinks` (migration `M75_EquipmentAssetLinks`,
additive only — verified the file contains just the new table + 2 indexes).
- Service: `Link/Unlink/ListAssetsAsync` (`equipment.manage` for writes,
  `equipment.read` for reads; blind-404 on foreign equipment OR asset
  (incl. soft-deleted); duplicate link → 409; concurrency → 409; audit rows
  `equipment.asset-linked/unlinked`).
- UI: per-machine Documents section (file name/version, image/PDF preview via
  blob URL in new tab, download via `apiDownload` blob anchor, unlink with
  confirm), link dialog (asset-library search, same-org results only,
  Link buttons per row). Bytes never move; permissions stay with the asset
  endpoints (preview/download reuse `/files/{id}/content` auth).
- Tests: link/list/duplicate/cross-org-blind/delete-block + unlink-relink.

## Inventory / spare parts (T7 — documented boundary)
Verified absent: no Equipment↔Item/Reservation/Procurement relation in domain,
services, or EF. No spare-parts table created (would be a second inventory
system), no name-based inference. Requires a business decision + domain design;
see known-limitations. Navigation between the pages exists via the sidebar;
no fake cross-links added.

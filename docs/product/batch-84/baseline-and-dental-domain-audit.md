# Batch84 — Baseline & Dental Domain Audit (Phase 0)

## Repository state at start

- HEAD `bacb410` (detached), 254 dirty entries (Batch79–83 work preserved).
- Only foreign `:5173` (PID 17168, calm-wolf) listening; verified by PID +
  command line, never touched. No own servers running.
- No commits, pushes, resets, or destructive ops. Dev read-only.
- Previous batches verified: MASTERs for 79/80/81/82/83 present; key
  Batch83 files re-verified (`CaseOperationsService`, 7 overview HTTP
  facts, mocked + real specs).

## Dental domain inventory (3 parallel source audits)

**Case & chart (exists, FDI-only):** `CaseLine{Tooth(FDI-validated),
Shade(mandatory string, no system), Material(free string), Quantity}` —
no implant, no arch, no group/role fields. `CaseChartService` derives
quadrant→arch display from tooth codes (52-code set, unmapped lines kept).
Frontend `Odontogram` is a derived selector (no chart table). Portal
order: tooth/shade/material free text + generic file upload.

**Inventory/equipment (exists, no lots-as-entities):** `InventoryItem`
has no lot/expiry/manufacturer (only free-text `Supplier`); lots live on
`StockMovement.Lot`/`Reservation.Lot` with receipt-first validation;
`HasAvailableAsync` + Serializable + RowVersion + opKey already prevent
negative/concurrent consumption. Equipment registry + maintenance +
asset links exist; no calibration/capability/workcell fields (explicitly
deferred). Catalog items are generic (code/name/category/price).

**Production/QC/files (exists, no operation steps):** tasks, checklist,
deps, comments(+attachments), verdict-only inspections, idempotent
rework. No operation/equipment/material links on tasks or inspections.
Formats: STL/OBJ/PLY/GLB parse (+local GLTF preview); server allowlist 9
types with magic-byte sniffing; provenance preserved; no CAD/STL export.
Shipments full lifecycle, no packaging fields. Labels/QR: none (G28 gap).
ISO 18618/DICOM/exocad/3Shape: zero implementation; roadmap PLANNED
stubs only.

## Design direction (from evidence, P0→P1 first)

Additive, non-invented, small-migration work only:
prescription fields (shade-system/implant/group/role as supplied text),
explicit numbering-system storage, material manufacturer/product-code +
declared-only expiry, equipment calibration dates (recorded, unenforced),
`ProductionOperation` traveler rows, `InspectionObservation` evidence
rows, measurement tooth context, handoff→revision link. No compatibility
engine, no tolerance tables, no ISO-conformity claims, no vendor
connectors, no QR hardware — all recorded as blocked/deferred with
reasons.

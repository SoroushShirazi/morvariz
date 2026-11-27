# Batch84 — Restoration Catalog (reuse decision)

No new catalog entity. `CatalogItem` (code/name/category/unit/price/
active) stays the product master; dental specificity lives on case
lines (tooth/shade(+system)/material/implant refs/group/role) and the
FDI chart. Rationale: categories are org-defined strings already;
inventing a fixed taxonomy would force clinical semantics no customer
asked for. `Manufacturer`/`ManufacturerProductCode` added to inventory
items (traceability), not to catalog items (commercial master).
Future human decision: per-category required-field profiles (needs a
real customer taxonomy first).

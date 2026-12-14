# Data Migration Rehearsal (Batch98 — procedure only, no real migration)

No real customer migration executed. Rehearsal path (synthetic destination only): source inventory (CSVs/legacy exports) → target mapping (clinic/dentist/case/asset/inventory/supplier/finance fields) → identifier mapping table → validation (required fields, FK targets exist) → duplicate detection (unique indexes per org) → missing-field report → unit review (declared units, no silent conversion) → currency review (per-currency, no conversion) → file integrity (hash before/after) → relationship validation → reconciliation report.
Unmappable: invented tolerances, inferred consumption, assumed identifier uniqueness, silent unit conversion, overwriting existing rows — all PROHIBITED. Every gap is reported, not filled.

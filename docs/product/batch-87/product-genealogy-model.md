# Batch87 — Product Genealogy Model (implemented)

`ProductGenealogyService` composes read-only views over persisted rows
— no new truth, no duplicate ledger:

- **Upstream:** case header (clinic/dentist/patientRef/status) →
  lines (tooth/shade/catalog/material) → revisions (number/reason/at)
  → case-linked assets (file/version/sha) → measurements (label/tooth)
  → handoffs (exact version + source revision + supersede).
- **Manufacturing:** tasks (kind/status/rework origin) → operations
  (type/state/equipment+name/operator/outcome, recorded timestamps
  only) → material movements (sku/lot/qty/unit/type).
- **Downstream:** inspections (verdict/template stamp/observations
  → NCRs with investigation flag) → linked rework tasks →
  reinspections (matched by timestamp, never assumed) → shipments →
  exchange packages → active holds.
- **Gaps:** every absent relationship renders an explicit
  "missing" marker naming the absent record (never guessed, never
  name-matched). Bounded (200-row caps, deterministic sorts).

Workflow link points reused: handoff `TaskId`, rework
`SourceInspectionId`, movement lot propagation, measurement tooth.

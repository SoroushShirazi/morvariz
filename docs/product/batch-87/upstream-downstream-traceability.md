# Batch87 — Upstream/Downstream Traceability (implemented)

Bidirectional navigation over existing foreign-guid links (no fake
reverse edges — every reverse hop re-validates org + case scope):

- Material batch → consumption movements → cases/tasks → inspections
  → NCRs → shipments (`LotImpactAsync`; proven links only, with
  "not proof of a defect" and "absence is not proof of absence"
  notes; never auto-marks products or blocks shipments).
- Equipment → operations with explicit `EquipmentId` in an optional
  window (`EquipmentImpactAsync`; unknown state stays unknown; a
  shared time window alone never attributes an issue).
- Design version → handoffs using it (handoff list per case, exact
  version match). Handoff → inspections (same case + task linkage).
  NCR → linked rework; rework → reinspection (timestamp-ordered Pass
  after rework creation, required before resolve).
- Prescription revision → handoffs pinning it
  (`SourceRevisionNumber`) and packages manifesting it.

Impact results carry the deterministic ordering and caps of the
underlying stores; nothing is inferred across unlinked records.

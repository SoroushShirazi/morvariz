# Batch87 — Inspection Execution & Observations (extended, not replaced)

Batch84 records are reused unchanged (append-only inspections +
observations, measure-vs-evaluation separation, case-linked
evidence). Batch87 adds the template stamp: optional
`(TemplateId, TemplateRevisionNumber)` on `RecordInspectionAsync`
(record both or neither), validated — template exists same-org,
currently Released, revision is its current one. The DTO, endpoint,
and details record carry the stamp; the UI lists it per inspection
and genealogy surfaces it.

Measurement provenance (Batch84) is preserved as-is: source model +
version + method + operator assertion + timestamp + linked inspection
context on demand. Screen measurements are never auto-promoted to QC
results — recording stays an explicit human step.

# Batch87 — Inspection Evidence Management (reuse verified)

No new evidence subsystem. Evidence is an optional case-linked asset
reference on observations, NCRs, and corrective actions — validated
identically everywhere (exists, same org, not deleted, linked to the
record's case). Bytes move only through the existing asset download
authorization (`assets.download`, tenant-scoped, no public URLs).

Rules enforced: no fabricated files (every reference resolves to a
stored asset with a hash); no silent substitution (immutable links);
no cross-case leakage (case-link check, blind 404s); retention
follows the existing soft-delete model (deleted assets invalidate
future links, history keeps its references).

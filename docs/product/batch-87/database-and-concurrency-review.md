# Batch87 — Database & Concurrency Review (implemented)

One migration `M80_QualityGenealogy`: 2 additive nullable columns on
`QualityInspections` (template stamp, no backfill needed) + 6 tables
(`quality` schema) + 10 indexes (incl. UX org+title, org+ncr,
org+template+number, org+opkey with NULL-tolerant uniqueness).
No FKs (ADR-0008); no data changes; snapshot consistent (generated,
unedited). Test + Test_E2E verified; Dev/Prod untouched.

Concurrency: RowVersion on all mutable aggregates; transitions load +
check + save in one unit of work with conflict surfacing as 409
(tested for NCR transitions); idempotency keys on NCR create replay
the original row including the race path; revisions/steps-equivalents
are append-only or set-replaced under the parent's lifecycle guard.
Sequential tests are not claimed as parallel proof (stated).

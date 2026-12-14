# Batch84 — API & Database Design

One migration `M77_DentalPrescription`: 13 additive nullable columns
(4 tables) + 2 new tables + 4 indexes; default `FDI` backfill for
`NumberingSystem`. Snapshot consistent (generated, unedited except a
verified default). No FKs added (ADR-0008 Guid refs, consistent with
the rest of the model). No existing columns altered. Concurrency:
RowVersion on operations (transitions) + existing reservation/task
patterns; observations append-only (no token needed). Endpoints nest
under case/task/inspection/equipment parents so every id is re-scoped.
Migrated to Test (auto) — E2E DB migration runs before real E2E below.

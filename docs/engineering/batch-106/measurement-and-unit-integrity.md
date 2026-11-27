# Measurement & Unit Integrity (Batch106)

Rules enforced: no millimetres displayed until scale confirmed (`assumeMm` explicit + per-model factor, never silent); model units labeled everywhere; unknown-unit warning visible; scale changes are explicit user actions with undoable scene state; persisted measurements carry value + unit + tooth + asset + scale flag (CaseMeasurement). No unit conversion without provenance; no clinical thresholds attached to numbers. Verified by measurement tests + persisted-row assertions.

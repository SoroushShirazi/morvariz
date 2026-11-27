# Quality & Rework Deep Audit

Classification: VERIFIED | FIXED (suspension guard on inspection/rework paths)

No `QcInspectionDraft`/checklist-version catalogs exist (per-task checklist items + append-only inspections are the model — verified, not missing). Draft/publish flow: n/a (records are direct). Required-negative rules: fail-requires-reason enforced server-side. Asset-version pinning: inspections reference case + optional task; design-version QC linkage via exact-version approvals. Overrides (`quality.override`) permission-gated where used. Rework: Fail-only, idempotent per inspection, linked via `SourceInspectionId`. Reinspection: new rows (history preserved). Concurrent completion: RowVersion + race tests; record-then-read suites green. Failed/completed records retain full evidence (reason, inspector, timestamps, audit). No clinical thresholds invented. Suspension bypass closed (Batch 52 inspection/rework + Batch 57 notes).

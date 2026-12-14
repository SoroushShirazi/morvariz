# Batch82 — Quality Control Integration

QC flow unchanged (`RecordInspectionAsync`, Fail→`CreateReworkAsync`
idempotent per inspection). Handoffs add source-version traceability:

- Inspection with `TaskId` → task's handoffs (`GET handoffs?taskId=`)
  name the exact asset versions the work was based on. Case-level
  inspections (no task) → case handoff list + version chain.
- No verdict is inferred from geometry: the service never reads models,
  and the handoff "ready" flag is technical completeness only.
- Failed inspection → rework task (`SourceInspectionId`) → revised asset
  (new version via `supersedesAssetId`) → new handoff (explicit supersede
  link) → reinspection. Every arrow is a persisted row; see
  `rework-traceability.md`.

Not built (no gap found): no QC-state change was needed — inspections are
already append-only and rework already idempotent.

# Batch75 — Production Coordination (T8)

Verified absent (domain grep + service grep, this batch): no EquipmentId on
`ProductionTask`, no task→equipment assignment flow, no maintenance-gated
production rules, no workbench maintenance buckets.

Delivered instead (honest, no invented relations):
- Maintenance queue/schedule rows carry `equipmentName` + per-machine history,
  so a technician can SEE which machines have open work while working
  production — without a fake dependency edge.
- Equipment status pills + reasons give the operational picture production
  planners actually have today.

Not built (requires domain + business decisions):
- Equipment assignment on tasks, maintenance-blocked task guards, maintenance
  workbench bucket (no responsible-user field exists — CreatedBy is audit, not
  assignment), downtime-gated scheduling.

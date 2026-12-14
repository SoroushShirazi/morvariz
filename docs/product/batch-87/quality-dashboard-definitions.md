# Batch87 — Quality Dashboard Definitions (implemented, honest)

Each metric carries unit, source, window, and exclusions in the
response; the UI renders all four lines. Definitions:

- inspections.total/passed/failed: rows in QualityInspections, org
  scope, 30d default window (1–365 clamped), capped at 200 newest.
- fail rate: failed ÷ total in window; "n/a" when total is 0
  (denominator always shown).
- open NCRs (+ by status): status ≠ Closed, current, cap 200 oldest.
- rework total: exact `Total` from the task search (kind = Rework),
  all time, no cap games.
- observations missing evidence: inspections in window with ≥1
  observation and ≥1 observation lacking evidence (scan cap stated).
- overdue corrective actions: due date passed, not closed (undated
  excluded, stated).
- active holds: status = Active, current.

No technician ranking exists or is planned without a defensible
model and explicit organizational approval. No targets, no
compliance percentages, no defect-rate inference beyond the stated
denominators.

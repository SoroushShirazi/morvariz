# Batch75 — Maintenance Calendar & Scheduling (T4 detail)

Covered in maintenance-command-center.md. Contract summary:
- Source of truth: `MaintenanceOrder.DueDate` (server `DateOnly`), filtered
  server-side (`dueFrom`/`dueTo` validated, inverted range → 422).
- "Upcoming 30 days" is a fixed honest window, not a policy: `dueFrom=today`,
  `dueTo=today+30`, `status=Open`.
- Week grouping is presentational (Monday-start ISO weeks, computed client-side
  from the same rows). No stored week entity, no recurrence rule.
- Explicitly NOT built: month grid (omitted for budget; week groups + queue
  cover the requirement), preventive schedules, due-date invention, SLA/overdue
  escalation, notifications on due dates (no recipient rule exists).

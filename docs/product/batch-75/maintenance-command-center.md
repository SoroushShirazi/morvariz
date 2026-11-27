# Batch75 — Maintenance Command Center (T2) + Lifecycle (T3) + Calendar (T4)

## Command center
- Org-wide queue endpoint `GET /orgs/{id}/maintenance?status&dueFrom&dueTo`
  (cap 200, `ListOrdersAsync`): the first cross-machine maintenance view in the
  product. Validation: unknown status / inverted range → 422.
- UI queue section with status select + due-from/to + Apply; creator attribution;
  truncation disclosure (`queueTruncated` at ≥200, role=status).
- Status/overdue pills reuse the existing overdue endpoint; no second engine.

## Lifecycle (no state-machine change)
- Per-order creator/closer names + closed-at (contract fields added additively).
- Existing guards untouched (terminal closes, mandatory close note, 409 paths);
  UI already surfaces conflicts via ErrorBox and refreshes after mutations.
- No equipment auto-status change on completion (domain defines none) — the
  completion-then-decide flow is preserved and documented.

## Schedule (T4 — only stored DueDates)
- New `ScheduleSection`: `status=Open&dueFrom=today&dueTo=+30d` server window,
  client week-grouping (Mon–Sun ISO ranges, dir=ltr, no words invented).
- Full queue due-range filters double as the list view. No month grid, no
  recurrence, no invented frequencies — missing preventive policy documented
  in known-limitations (requires a business decision + domain rule).

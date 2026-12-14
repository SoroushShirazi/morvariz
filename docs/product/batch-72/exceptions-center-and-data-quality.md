# Batch 72 — Exceptions Center (T3) + Data Quality Center (T9)

## Exceptions Center (`frontend/src/pages/Exceptions.tsx`, route `/exceptions`)
- The rule-based `ExceptionService` already covered 13 groups; the UI gap was a
  dedicated surface. The page renders every group with `total > 0` from
  `GET /orgs/{id}/exceptions` (permission-gated server-side: unreadable groups
  are absent, shown as no section — never an error, never fabricated).
- Each group drills into the owning list (`overdue-cases` → queue?due=overdue,
  `awaiting-acceptance` → cases?status=Submitted, `delivery-failed` →
  shipments?status=Failed, `out-for-delivery` → shipments?status=HandedOver,
  `unpaid-overdue` → finance, `low-stock`/`unusual-consumption` → inventory,
  `stalled-production`/`failed-qc`/`rework-spike`/`odd-durations` → production,
  `unhappy-customers` → cases, `open-revision-requests` → studio).
- Item links prefer the case detail; shipment items fall back to the shipments
  list (no shipment detail route exists — documented, not built).
- Truncation is disclosed (`shown / total`, role=status); summary pills up top.
- 4 known kinds reuse `excOverdueCases/excDeliveryFailed/unhappyCustomers/
  excUnpaidOverdue`; other kinds render the server-owned code verbatim (no
  invented labels).

## Data Quality Center (`frontend/src/pages/DataQuality.tsx`, route `/quality`)
- Read-only hygiene checks over real records; nothing writes or auto-fixes:
  1. Expired pending invitations (client UTC compare, disclosed in code).
  2. Duplicate pending invitation emails (case-insensitive group, count > 1).
  3. Tasks assigned to non-active members (tasks cap 200 + full roster join;
     `shown / total` disclosed when truncated).
  4. Dead-letter visibility (ops/health outbox + jobs dead-letter counts).
- Each failing source degrades its own check to ErrorBox; checks are
  independent. QC-fail-without-rework was NOT added: no bounded org-wide
  rework endpoint exists and per-case inspection reads would be N+1 — recorded
  as a blocker in the final report.

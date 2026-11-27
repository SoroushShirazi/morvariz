# Batch83 — Operational Metrics Definitions

Endpoint: `GET /orgs/{orgId}/operations/metrics` (perm `cases.read`;
per-section perm gates inside). All counts are bounded `pageSize=1`
totals or single store counts — no full-collection loads.

| Metric | Unit | Source filter | Excluded |
|---|---|---|---|
| `casesByStatus` | cases | 6 statuses, `includeClosed=true` | none (closed included by design) |
| `tasksByStatus` | tasks | 5 statuses, all kinds | subtasks included (they are tasks) |
| `reworkActive` | tasks | kind=Rework × Open/InProgress/Blocked | completed/cancelled rework |
| `handoffsByStatus` | handoffs | Active/Superseded/Cancelled store counts | none |
| `pendingQc` | cases | Accepted with zero inspections (existing definition, cap 200 scan) | inspected cases |
| `invoicesByStatus` | invoices | 5 statuses | voided (no void state in domain) |

Rules: never mix units (no case+task sums); per-currency money only in
the per-case finance section, never summed across currencies; time basis
= current snapshot (no trailing windows except the pre-existing
`case-flow` endpoint, untouched); null = not permitted (not zero).
Performance: ~20 indexed count queries per call; acceptable for an
on-demand ops page (measured below in `performance-and-query-review.md`).

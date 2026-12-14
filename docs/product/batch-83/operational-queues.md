# Batch83 — Operational Queues (backed queries only)

| Bucket | Backing query | Perm | Cap |
|---|---|---|---|
| `handoff-incoming` (new) | `DesignHandoffStore.ListIncomingAsync` (Active, TaskId null, newest-first) | tasks.read | 100 store, page ≤200 |
| `rework-team` (new) | `SearchTasks(kind=Rework, status=Open, all assignees)` | tasks.read | native paging |
| existing 11 | unchanged (WorkbenchService) | unchanged | unchanged |

Refused (no valid backing query): "designs ready for handoff"
(per-case fan-out), "cases awaiting shipment" (no unshipped-case query
without full scan), "failed QC" as a queue (covered by `rework-missing`
blocker + rework-team instead). Each refusal is a missing-query fact,
not a missing-UI opinion.

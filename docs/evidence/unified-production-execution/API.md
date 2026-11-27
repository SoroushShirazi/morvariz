# Phase 34 — API

Base `/api/v1/orgs/{orgId}/execution-center`. All routes require authentication;
`orgId` must match the server-side membership context. Permission:
`tasks.read` for every route.

| Method | Path | Purpose |
|---|---|---|
| GET | `/overview` | Bounded readiness counts and data notes |
| GET | `/queue?scope=me|all&status&page&pageSize` | Operator/supervisor queue |
| GET | `/readiness/tasks/{taskId}?stage=Preparation|Execution` | Readiness dimensions |
| POST | `/readiness/tasks/{taskId}/revalidate?stage=` | Re-read source facts |
| GET | `/workspace/tasks/{taskId}?stage=` | Workspace, operations, quality, timeline |
| GET | `/exceptions?limit=50` | Flattened current Blocked/Unknown dimensions |

`pageSize` is capped at 50; the queue is bounded to the first 100 open/in-progress
tasks. `limit` is capped at 100. `stage` defaults to Preparation; invalid values
return validation errors.

## Production material requirements

These routes live under the existing task group and are owned by production
planning, not by the execution-center read model.

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/tasks/{taskId}/materials?includeCancelled=false` | `tasks.read` | List planned requirements with Inventory item identity |
| POST | `/api/v1/tasks/{taskId}/materials` | `tasks.update` | Record item, quantity, unit, lot policy and notes |
| POST | `/api/v1/tasks/{taskId}/materials/{requirementId}/cancel` | `tasks.update` | Cancel with a reason; history is preserved |

Request: `{ itemId, quantity, unit, lotPolicy: "Any"|"EligibleLot", notes }`.
The service validates tenant/task/case, active inventory item, matching unit,
quantity limits and one active requirement per task/item. Cancellation is
idempotent. No route reserves, issues or consumes stock.

## Response semantics

- `decision`: Ready | ReadyWithWarnings | Blocked | Unknown
- `dimensions[].status`: Pass | Warning | Blocked | Unknown | NotApplicable
- Each dimension carries `sourceDomain`, optional `sourceReference`,
  `requiredAction` and details.
- `blockers`, `warnings`, `missingData` are derived from dimensions.
- Queue rows include counts and the primary blocker/warning.
- Workspace includes the current published schedule allocation only, operations,
  checklist, dependencies, quality holds, material requirements with stock /
  reservation / issue coverage, and a bounded timeline.
- Timeline entries identify source domain and source record. Planned schedule
  values are labelled as planned; actual material entries exist only when an
  operation has a linked `StockMovement`.

## Error mapping

| Situation | Result |
|---|---|
| No/invalid auth | 401 |
| Org mismatch | 403 |
| Missing task/case or foreign tenant | 404 (blind) |
| Caller branch mismatch | 403 |
| Missing tasks.read | 403 |
| Invalid stage/status/page | validation problem |
| Source unavailable | dimension Unknown where safe; otherwise source error |

No execution-center route writes schedule, equipment, inventory, quality or
execution-attempt state. The material requirement routes write only the
production-planning requirement source. Cross-domain readiness revalidation is
read-only; authoritative execution commands remain on their owning modules.

## Frontend routes

- `/org/{orgId}/execution-center` — Overview / My work / All work / Blockers +
  task workspace.
- `/org/{orgId}/control-tower` — linked existing Control Tower.
- Case link navigates to `/org/{orgId}/cases/{caseId}`.

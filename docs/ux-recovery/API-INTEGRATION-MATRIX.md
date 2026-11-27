# API integration matrix (new contracts, all `/api/v1`, org-scoped)

## Workflow engine (`WorkflowEngineEndpoints`)

| Method & path | Service call | Permission |
| --- | --- | --- |
| GET/POST `/orgs/{id}/workflow-definitions` | `ListAsync`/`CreateAsync` | `workflow.read` / `workflow.manage` |
| GET `/orgs/{id}/workflow-definitions/{defId}` | `GetAsync` | `workflow.read` |
| PATCH `…/{defId}/draft` | `UpdateDraftAsync` | `workflow.manage` |
| POST `…/{defId}/validate` | `ValidateAsync` | `workflow.read` |
| POST `…/{defId}/publish` | `PublishAsync` | `workflow.publish` |
| POST `/orgs/{id}/cases/{caseId}/workflow-instances` | `StartAsync` | `workflow.execute` |
| GET `/orgs/{id}/workflow-instances` | `ListInstancesAsync` | `workflow.read` |
| GET `/orgs/{id}/workflow-instances/{iid}` | `GetInstanceAsync` | `workflow.read` |
| POST `…/{iid}/pause|resume|cancel` | `Pause/Resume/CancelInstanceAsync` | `workflow.execute` (cancel: `workflow.manage`) |
| POST `/orgs/{id}/workflow-tasks/{tid}/start\|complete\|approve\|reject\|return\|pause\|resume` | task actions | `workflow.execute` |
| POST `…/assign` | `AssignTaskAsync` | `workflow.assign` |
| GET `/orgs/{id}/workflow-tasks?bucket=` | `ListTasksAsync` | `tasks.read` |

## Org structure (`OrgStructureEndpoints`)

Units CRUD + members add/remove, positions CRUD + membership assign/end.
Read → `org.structure.read`; writes → `org.structure.manage`.

## Global search / onboarding / role context

- GET `/orgs/{id}/search?q=&page=&pageSize=` (`GlobalSearchService`) — any of
  `workflow.read|cases.read|crm.read|users.read`; per-entity permission filter.
- GET `/orgs/{id}/onboarding-checklist` — `organization.manage`.
- GET/PUT `/orgs/{id}/members/{mid}/role-context` — read `users.read`, write
  `users.manage`; value is display-only, never evaluated by authorization.

## Permissions added (`PermissionCatalog`)

`workflow.execute`, `workflow.assign`, `org.structure.read`, `org.structure.manage`
(existing `workflow.read|manage|publish`, `tasks.read` reused).

## Data isolation

Every query pins `OrgId`; foreign ids are blind 404s via tenant filters +
explicit `OrgId` comparisons; notifications carry `OrgId`+`CaseId`; audit via
`IAuditWriter` inside the same unit of work.

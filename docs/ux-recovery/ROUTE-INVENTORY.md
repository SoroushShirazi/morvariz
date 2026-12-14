# Route inventory (actual codebase, 2026-11-14)

Legend: Complete = implemented + verified · Partial = works, gaps noted ·
Blocked = real dependency prevents completion.

## New routes (this cycle)

| Route | Page | Status | Notes |
| --- | --- | --- | --- |
| `/org/:orgId/org-structure` | OrgStructurePage | Partial | Units/positions CRUD; member picker = backend-driven next |
| `/org/:orgId/workflows` | WorkflowListPage | Complete | List/create/validate/publish, real API |
| `/org/:orgId/workflows/:definitionId` | WorkflowBuilderPage | Partial | Structural stage/transition editor; visual canvas = limitation |
| `/org/:orgId/workflow-instances/:instanceId` | WorkflowInstancePage | Complete | Live stages/tasks/history/actions, server-authorized |
| `/org/:orgId/tasks` | MyTasksPage | Complete | Buckets my/team/done/overdue/pending-approval |
| `/org/:orgId/onboarding` | OnboardingPage | Complete | 7-item real-state checklist |
| `/org/:orgId/search` | SearchPage | Complete | Cases/customers/members, permission-aware |

## Pre-existing routes (preserved, spot-verified)

`/`, `/login`, `/register`, `/forgot-password`, `/reset-password`,
`/confirm-email`, `/gate`, `/invitations/accept`, `/portal/*`,
`/orgs/new`, `/org/:orgId` (Home), members, account, clinics, clinics/:id,
customer-accounts, customer-accounts/:id, catalog, catalog/:id, cases,
cases/:id (+/presentation, /chart, /job-pack), intake, workflow (intelligence),
queue, production, control-tower, scheduling (+/:planId), cadcam, copilot,
shipments, procurement, finance, reports, exceptions, quality, desk, release,
imports, assets, documents (+/:id), forecasting, notifications, work
(workbench), overview, ops, price-lists, commercial, branding, customer-success,
inventory, inventory-center, execution-center, equipment, equipment-center
(+/:id), knowledge, knowledge-assistant, automations (+/:id), integrations,
quality-center, quality-intelligence, enterprise, academy, analytics, partners,
subscription, roles, invitations, branches, audit, records, studio, design/:id,
assets/:id/intelligence, cases/:id/measure/:id, assets/:id/compare,
reviews/new, reviews/:id.

All pre-existing routes remain mounted in `App.tsx`; none removed or renamed.
New nav key `orgStructure` added to `NAV_GROUPS` (organization group),
permission-gated by `org.structure.read`.

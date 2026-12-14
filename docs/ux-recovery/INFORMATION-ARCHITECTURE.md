# Information architecture

## Groups (`NAV_GROUPS` in `layout.tsx`)

workspace (home, work, overview, copilot, automations) · cases (cases, intake,
clinics, customers, queue, desk, catalog) · production (production, execution,
controlTower, scheduling, workflow, forecasting, cadcam, equipment, shipments,
inventory, procurement) · commercial (commercial, priceLists, finance,
subscription, reports) · digital (studio, assets, documents, quality,
qualityCenter, qualityIntelligence) · knowledge (knowledge, knowledgeAssistant,
integrations, partners, analytics) · organization (members, roles, invitations,
branches, **orgStructure (new)**, branding, enterprise, academy) · governance
(audit, records, ops, release, exceptions, imports, notifications, account).

## New IA nodes and their permission gates

- `org-structure` → `org.structure.read` (manage → `org.structure.manage`).
- `workflows`, `workflows/:id`, `workflow-instances/:id`, `tasks` →
  `workflow.read`; mutations → `workflow.manage` / `workflow.execute` /
  `workflow.assign` / `workflow.publish` per action (see API matrix).
- `onboarding` → `organization.manage`.
- `search` → any of `workflow.read|cases.read|crm.read|users.read`; results
  filtered per entity by the caller's permissions.

## Principles applied

- One destination per key; sidebar/drawer/palette share `NAV_GROUPS`.
- Admin surface hidden without `users.read`-family, but the server stays the
  authority (hidden nav is never a security boundary — QA49 wall retained).
- Active role context changes emphasis/defaults only; permission evaluation
  always uses the full role set server-side.

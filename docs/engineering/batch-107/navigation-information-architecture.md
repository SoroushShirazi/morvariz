# Navigation Information Architecture (Batch107)

Single registry `NAV_GROUPS` in `frontend/src/components/layout.tsx` — 8 workflow groups, 39 destinations, each dest in exactly one group. Desktop sidebar, collapsed rail, mobile drawer, tablet drawer, and nav search all render from it; no duplicate nav models.

1. **Workspace** (`home, work, overview`) — daily landing: Home, Workbench, Governance overview.
2. **Dental cases** (`cases, clinics, queue, desk, catalog`) — customer-facing case flow.
3. **Production & operations** (`production, equipment, shipments, inventory, procurement`) — lab operations.
4. **Commercial & finance** (`priceLists, finance, subscription, reports`) — money + SaaS. `subscription` was previously unreachable from nav (present in `dests`, absent from every group); Batch107 places it here.
5. **Digital lab** (`studio, assets, quality, qualityCenter`) — 3D/data workflows.
6. **Knowledge & integrations** (`knowledge, integrations, partners, analytics`).
7. **Organization** (`members, roles, invitations, branches, enterprise, academy`).
8. **Platform governance** (`audit, records, ops, release, exceptions, imports, notifications, account`).

Rules enforced: no dest in two groups; no empty groups (groups with zero permitted dests render nothing); detail routes (cases/:id, clinics/:id, catalog/:id) are NOT nav entries — they inherit parent context via breadcrumbs/tabs and keep the parent group open through `routeKeyOf`.

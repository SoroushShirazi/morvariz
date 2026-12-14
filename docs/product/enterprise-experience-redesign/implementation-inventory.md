# Implementation Inventory (MP01)

Wave 1 (only product-code change this batch): 26 page files, eyebrow prop remap to owning nav-group key (`t.navGroup*`, all 4 locales pre-existing — zero i18n additions, zero logic changes):
Cases/Clinics/ClinicDetail/Catalog/CatalogItemDetail/Desk/Queue → Cases; Equipment/Inventory/Production/Procurement/Shipments → Production & operations; Finance/Pricing → Commercial & finance; Import/Ops/Notifications/Release/Audit/Account → Platform governance; Members/Roles/Branches/Invitations/Overview → Organization/Workspace per route group; Assets → Digital lab; Studio → Digital lab; Workbench → Workspace.

Verification: tsc clean; mocked 102/102; real 42+8; wave-1 spec 2/2 (since removed); EN + FA screenshots inspected.

Deliberately unchanged: shell, nav registry, design tokens (values), Studio, dashboard logic, backend (zero changes), tests (zero changes — none needed).

Wave 2 (shared surfaces, product-wide): `Page` header divider + tracking-tight title; `Section` title 1rem + tracking-tight; `.table-scroll thead th` 2px `border-strong` bottom border. 3 edits across `ui.tsx` + `index.css`; tsc clean; mocked 102/102; real 42+8; wave-2 screenshots (light dashboard/members, dark dashboard) inspected.

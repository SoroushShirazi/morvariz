# Pilot Role & Permission Matrix (Batch98 — least privilege, maps to REAL roles/permissions)

Personas → actual role + permissions (from `roles-and-permissions.md`; Administrator seeded per org):
- Org Admin → Administrator (owner transfer only by owner; cannot touch own membership; TokenVersion revocation).
- Lab Manager → Member + manage grants (`cases.assign`, `procurement.approve`, `saas.manage` where needed).
- Intake → `cases.create/update`, `crm.read`, NO `orders.approve`.
- Design Tech → `design.upload`, `assets.upload` (own), NO `design.decide`.
- Reviewer → `design.review` + `design.decide` (internal) — SoD vs creator where enforced.
- Operator → `production.assign` (assigned tasks), `inventory.consume` (report), NO `workflow.publish`.
- QC Inspector → `quality.inspect` (+observations), `quality.override` separate grant; NCR verify by different person.
- Inventory/Procurement → `inventory.*` + `procurement.request/order` (approve separate), NO finance issue.
- Finance → `finance.*` (`finance.refund` separate approver); issued invoices immutable.
- Shipping → `shipping.*`; cannot mark delivered from label alone.
- Clinic Admin/Dentist (portal) → ceiling `portal.read` + `portal.orders.create` ONLY (own clinic; enforced server-side, proven live).
Too-broad risks flagged: `organization.manage` (role edits) restricted to Admin; `audit.export` Admin-only; `platform.admin` grants nothing. No permission is broadened for pilot convenience. Missing boundary: none found beyond documented grandfathering (P2).

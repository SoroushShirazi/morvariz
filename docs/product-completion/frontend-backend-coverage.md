# Frontend ↔ Backend Coverage (18 Endpoint Files × 35 Pages)

Mapping (route → endpoint group → service), all verified in source:
- /login /register /forgot-password /reset-password /confirm-email /invitations/accept → AuthEndpoints (12 routes) → AuthService/OtpService. Coverage: full (incl. CSRF/rate-limit paths).
- /portal (+order, cases/:id) → PortalEndpoints (11 routes) → PortalService (+CaseService delegation). Coverage: full; note dual-fetch 200-cap documented.
- /orgs/new → GovernanceEndpoints POST / (memberless). Full.
- Home → OpsEndpoints (/ops/health) + lists/totals endpoints. Full (read-only).
- Cases/CaseDetail → CaseEndpoints (~40 routes) → CaseService + related. Full incl. transitions/notes/revisions.
- Queue/Production/Desk → task/support endpoints → ProductionService/TaskSavedView/SupportDesk. Full incl. bulk/dependencies/checklist/comments.
- Shipments/Procurement/Finance/Inventory/Equipment → respective endpoints → Shipment/Procurement/Inventory/Finance/EquipmentService. Full incl. idempotency keys.
- Catalog/Pricing → catalog/price endpoints → Catalog/PricingService. Full (name-only edit limitation documented).
- Reports/Release/Ops → read endpoints → OpsService/AuditExport/Finance. Full (no invented KPIs).
- Import → ImportEndpoints → ImportService. Full (bounded CSV + sniffed types).
- Governance (members/invitations/roles/branches/audit) → GovernanceEndpoints → Membership/Role/OrganizationService + AuditExport. Full.
- Studio → StudioEndpoints → StudioService. Full for points API; no server mesh (correctly absent).
- AI endpoints (6) → copilot/advisor. Backend-only; no UI binds them (correct — unadvertised).
- No route lacks a backend contract; no endpoint lacks a UI caller except AI + a few admin bulk paths (covered by tests). No fake calls (no `href="#"`, no mocked responses in prod code).

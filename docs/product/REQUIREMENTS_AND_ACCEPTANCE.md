# Morvariz — Requirements & Acceptance (traceability index)

Full requirement texts: `docs/requirements/requirements-catalog.md`.
Capability truth: `docs/product/capability-map.md`. Module statuses below are
verified 2026-10-21 (backend 189/189, E2E 156/156).

| ID | Requirement | Implementation | Tests | Status |
|---|---|---|---|---|
| REQ-AUTH | Register/login/refresh/logout/lockout/recovery | AuthService + AuthEndpoints + session.tsx | M04, auth.spec, confirm-journey | Verified |
| REQ-ORG | Org/branch/members/roles/invites/ownership | Organization/Membership/RoleService + GovernanceEndpoints + Members/Governance/Org pages | M04 + workspace.spec | Verified |
| REQ-CRM | Clinics/dentists, deactivate guards | CrmService + CrmEndpoints + Clinics pages | M05 + crm.spec | Verified |
| REQ-CAT | Catalog/pricing/overrides/basis/snapshots | Catalog/PricingService + CrmEndpoints + Catalog/Pricing pages | M05 + crm.spec | Verified |
| REQ-CASE | Intake→accept→revise→complete, chart, notes | CaseService + CaseEndpoints + Cases/CaseDetail/Odontogram | M06/DentalChart + cases/chart/notes specs | Verified |
| REQ-PROD | Tasks lifecycle, assign, block, QC pass/fail, rework | ProductionService + CaseEndpoints + CaseDetail | ProductionTests + production.spec | Verified |
| REQ-FILE | Upload/download/delete, sniffing, links | DigitalAssetService + AssetEndpoints + CaseDetail | M07/FileStore + files.spec | Verified |
| REQ-STUDIO | Real mesh view, raycast measure, persist, rename, focus | StudioService + StudioEndpoints + Studio/ModelViewport | M10 + studio.spec | Verified |
| REQ-FIN | Draft→issued→partial→paid, idempotent payments | FinanceService + FinanceEndpoints + FinanceSection | FinanceTests + finance.spec | Verified (partial: no credit/refund/tax) |
| REQ-INV | Ledger, reserve/consume/waste/adjust/transfer | InventoryService + InventoryEndpoints + Inventory page | InventoryTests + inventory.spec | Verified (partial: no procurement/valuation) |
| REQ-I18N | fa/en/ar/de UI + error localization, RTL | strings.ts + errors.ts + ApiLocales | locale/errors-i18n/shell + audit | Verified |
| REQ-SHIP | Dispatch/POD/returns | — | — | Not implemented |
| REQ-PUR | Suppliers/requests/orders/receipts | — | — | Not implemented |
| REQ-PORTAL | External dentist boundary | — | — | Not implemented (needs auth design) |
| REQ-RPT | Historical reports/export | Ops KPIs only | dashboard.spec | Partial |
| REQ-NOTIF | In-app/email notifications | LoggingSender only | — | Partial (no provider) |
| REQ-PWA | Manifest, SW, install, offline honesty | This mission | New E2E | In progress |
| REQ-INSTALL | Windows install/uninstall/migrate/health | This mission | Install log | In progress |

Acceptance rule: a row is Verified only with green backend + E2E + i18n + docs.
Partial rows list exactly what is missing (no hidden caveats).

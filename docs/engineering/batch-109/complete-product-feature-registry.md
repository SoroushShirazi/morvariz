# Complete Product Feature Registry (Batch109)

Generated from source (endpoint grep + App.tsx routes + NAV_GROUPS), not hand-claimed. ~500 mapped endpoints across 33 areas; 43 org routes; 39 nav dests + 4 detail routes.

| # | Feature | Backend→API→DB | UI route → page | Nav group | Perm | Test | V1 |
|---|---|---|---|---|---|---|---|
| 1 | Auth (register/confirm/login/OTP/refresh) | AuthEndpoints 13 → identity.* | /login /register /portal… → Login/Register/MobileLinkCard | — (gate) | anon+self | M35/M36 suites | YES |
| 2 | Org context + branches | GovernanceEndpoints → org.* | /overview /branches | Workspace/Organization | users.read / branches.manage | BackendQuery | YES |
| 3 | Members / invitations / roles | GovernanceEndpoints 42 → identity.* | /members /invitations /roles | Organization | users.* / roles.manage | GovernanceHardening, dashboard.spec | YES |
| 4 | Clinics + dentists + portal scope | CrmEndpoints 27 → crm.* | /clinics(+/:id) + /portal | Dental cases | crm.* / portal.* | ClinicIsolation, DentistPortal* | YES |
| 5 | Catalog + price lists | Crm 27 → catalog.* | /catalog(+/:id) /price-lists | Cases/Commercial | catalog.* / pricing.* | M05CrmCatalog | YES |
| 6 | Cases lifecycle (submit/accept/revise/complete/cancel/draft) | CaseEndpoints 87 → cases.* | /cases(+/:id, /chart, /job-pack) | Dental cases | cases.* / orders.approve | CaseFlow, Task* suites, chart e2e | YES |
| 7 | Work queue / tasks / comments / views | CaseEndpoints(tasks) → cases.* | /queue /work | Workspace/Cases | tasks.* | TaskComment/Priority/Start suites | YES |
| 8 | Digital assets (upload/version/role/attach) | AssetEndpoints 9 → files.* | /assets + Studio | Digital lab | assets.* | AssetLibrary, AssetScanRole, batch106 | YES |
| 9 | Digital Studio 3D workspace | StudioEndpoints 4 + files | /studio | Digital lab | assets.read / design.* | batch106, StudioEndpoints | YES (scoped, see studio docs) |
| 10 | Design revisions + review notes | CaseEndpoints → cases.* | CaseDetail tabs + Studio panels | — (contextual) | cases.update / design.review | DesignRevision, DesignApproval | YES |
| 11 | Manufacturing handoff | CaseEndpoints → cases.* | Studio handoff panel + JobPack | — (contextual) | tasks.create per handoff | HandoffEndpointsTests | YES |
| 12 | Production ops/operations | CaseEndpoints ops → cases.* | /production | Production | workflow.* / production.* | Production, DentalOperations | YES |
| 13 | Quality inspections/NCR/pending | QualityEndpoints 33 → quality.* | /quality /quality-center | Digital/Governance | quality.* | QC dashboard specs | YES |
| 14 | Inventory (items/locs/receipts/balances/movements) | InventoryEndpoints 24 → inventory.* | /inventory | Production | inventory.* | Inventory, Batch77 | YES |
| 15 | Procurement (requests/orders/receipts) | ProcurementEndpoints 19 → procurement.* | /procurement | Production | procurement.* | ProcurementTests | YES |
| 16 | Shipments (ready/handover/track) | ShipmentEndpoints 9 → dispatch.* | /shipments | Production | shipping.* | ShipmentTests, DentistPortal | YES |
| 17 | Finance invoices/payments/PDF | FinanceEndpoints 9 → billing.* | /finance + CaseDetail invoices tab | Commercial | finance.* | FinanceTests, InvoicePdf* | YES |
| 18 | Reports + analytics + demand outlook | AnalyticsEndpoints 17 + Inventory demand | /reports /analytics | Commercial/Knowledge | reports.view | AnalyticsTests | YES |
| 19 | Knowledge + training/academy | KnowledgeEndpoints 27 → knowledge.* | /knowledge /academy | Knowledge | knowledge.* | KnowledgeTests | YES (thin content) |
| 20 | Service desk tickets | CaseEndpoints tickets → cases.* | /desk /exceptions | Cases/Governance | crm.* / support.* | SupportDesk, ExceptionTests | YES |
| 21 | Notifications center | NotificationEndpoints 4 | /notifications + topbar | — (shell) | notifications.read | Notification* suites | YES |
| 22 | Audit + records + governance | GovernanceRecords 24 + audit export | /audit /records /ops /release | Governance | audit.read / retention | AuditExport, Ops* | YES |
| 23 | Equipment + downtime | EquipmentEndpoints 16 → equipment.* | /equipment | Production | equipment.* | EquipmentTests, Batch75 | YES (no machine link) |
| 24 | Integrations / partners / webhooks | Integration 15 + Partner 20 | /integrations /partners | Knowledge | integrations.* / partners.* | PartnerPlatform, ManufacturingIntegration | YES (manual/disconnected honestly) |
| 25 | SaaS / subscription | SaasEndpoints 17 → saas.* | /subscription | Commercial | saas.* | SaasPlatformTests | YES (no billing provider) |
| 26 | Enterprise / workforce / skills | Enterprise 15 + Workforce 21 | /enterprise /academy tabs | Organization | organization.* | Enterprise* | YES |
| 27 | Import (file intake) | ImportEndpoints 4 | /imports | Governance | imports.execute | ImportTests | YES |
| 28 | AI copilot / Studio geometry AI | AiEndpoints 6 | Studio panels (where wired) | — | ai.* (scoped) | AiCopilotTests | POST-V1 (assist only, proposals) |
| 29 | CAD kernel / CAM / parametric authoring | — (none) | — (none; not exposed) | — | — | — | POST-V1 (correctly absent) |
| 30 | Portal (dentist) | PortalEndpoints 12 → portal.* | /portal/* | — (separate shell) | portal.* | DentistPortalScope | YES |

API-only by design (not user-facing, correctly unlinked): DevEndpoints, InfoEndpoints, OpsEndpoints, health/live/ready, outbox/worker internals, `platform.*` scaffolding. No business capability intended for users was found hidden without a route.

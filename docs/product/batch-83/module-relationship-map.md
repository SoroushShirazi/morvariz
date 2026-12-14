# Batch83 — Module Relationship Map (only real CaseId links)

| Module | Case link | Per-case read | Route |
|---|---|---|---|
| Cases | self | `CaseService.Get/Search` | `/cases/{id}`, `/orgs/{id}/cases` |
| Assets/files | `CaseAssetLink` M:N | `ListAssetsForCase`, `Get/ListForCase` | `/cases/{id}/attachments`, `/orgs/{id}/assets`, `/files/{id}[/content]` |
| Studio measurements/notes | `CaseId+AssetId` | `StudioService.List`, notes `List` | `/cases/{id}/measurements`, `/cases/{id}/notes` |
| Approvals/pins/reviews | `CaseId (+AssetId@version)` | `DesignApproval/RevisionService.List` | `/cases/{id}/approvals`, `/revision-requests` |
| Handoffs | `CaseId (+AssetId@version, TaskId?)` | `DesignHandoffService.List` | `/cases/{id}/handoffs` |
| Production | `CaseId` | `ListCaseTasks`, subtasks, checklist, deps, comments | `/cases/{id}/tasks`, `/tasks/{id}/*` |
| QC/rework | `CaseId (+TaskId?)` | `ListCaseInspections` | `/cases/{id}/inspections`, `.../rework` |
| Tickets | `CaseId` (required) | `SupportDeskService.Search` | `/cases/{id}/tickets` |
| Shipments | `CaseId` (required, 1 live) | `ShipmentService.ListByCase` | `/orgs/{id}/cases/{id}/shipments` |
| Finance | `CaseId` (invoices) | `FinanceService.Search(caseId)` | `/orgs/{id}/invoices?caseId=` |
| Inventory | `CaseId?` (moves/reserv.) | `ListMovements/SearchReservations(caseId)` | `.../movements?caseId=`, `.../reservations?caseId=` |
| Procurement | **none** | — | excluded from overview |
| Notifications | anchor only | — | excluded (no case query) |
| Audit | string refs only | — | excluded (events feed instead) |
| Portal | clinic-scoped cases | `PortalService` | `/portal/cases...` (separate boundary) |

Search today: frontend `CommandPalette` federates 9 list endpoints
(`pageSize=5`, 403-tolerant); no backend global endpoint (kept that way).

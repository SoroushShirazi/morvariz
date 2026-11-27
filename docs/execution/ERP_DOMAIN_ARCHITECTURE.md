# Morvariz — ERP Domain Architecture (Phase 50, verified against code)

Source of truth: `src/DentalLab.Domain/*`, `src/DentalLab.Application/*`,
`src/DentalLab.Api/Endpoints/*`, `PermissionCatalog`, `frontend/src/pages/*`.
Status date: 2026-10-31, HEAD `d77c14d`. No push/deploy; no prod changes.

## Module map (implemented)

| Module | Domain entities | Application services | API surface | UI |
|--------|----------------|----------------------|-------------|----|
| Catalog | `CatalogItem`, `PriceList`, `PriceListItem`, `ClinicPriceOverride` | `CatalogService`, `PricingService` | `CrmEndpoints` (`/catalog/*`, `/price-lists`) | Catalog, CatalogItemDetail, Pricing |
| Inventory | `InventoryItem`, `StockLocation`, `StockMovement` (append-only ledger, `StockMovementType`), `Reservation` (`ReservationStatus`) | Inventory services | `InventoryEndpoints` | Inventory |
| Procurement | `Supplier`, `PurchaseRequest` (`PurchaseRequestStatus`), `PurchaseOrder` (`PurchaseOrderStatus`), `PurchaseOrderLine`, `PurchaseOrderReceipt` | Procurement services | `ProcurementEndpoints` | Procurement |
| Finance | `Invoice` (`InvoiceStatus`), `InvoiceLine`, `Payment` (+ credit/refund perms) | Finance services | `FinanceEndpoints` | Finance |
| CRM | `Clinic`, `Dentist` (reused by portal scope + orders) | `Crm` services | `CrmEndpoints` | Clinics, ClinicDetail |
| Cases/Production | `Case`, `CaseLine`, tasks, inspections, shipments | `CaseService`, production, dispatch | `CaseEndpoints`, `ShipmentEndpoints` | Cases, CaseDetail, Production, Queue |
| Portal | `DentistPortalScope` (GUID refs, ADR-0008) | `PortalService` + intake gate | `PortalEndpoints` | Portal, PortalOrder |
| Identity/Org | `Organization`, `Branch`, `Membership`, `OrgRole`, invitations, skills, leave | Identity services | `GovernanceEndpoints`, `AuthEndpoints` | Members, Roles, Invitations, Branches, Audit, Account |
| Files | `DigitalAsset`, `CaseAssetLink` | `DigitalAssetService` | `AssetEndpoints` | (per-case) |
| Equipment | `Equipment`, `MaintenanceOrder` | Equipment services | `EquipmentEndpoints` | Equipment |
| Import/Ops | `ImportJob` (`ImportJobStatus`) | `ImportService`, `OpsService` | `ImportEndpoints`, `OpsEndpoints` | Import, Ops, Release |
| BI (read models) | No new entities — server-bucketed queries over existing tables | Quality/intelligence/forecast queries | existing + quality endpoints | Reports, Finance, Home, intelligence, forecast |

## Shared-entity rule (no duplicates)

- ONE `Clinic`/`Dentist` (CRM owns; portal + orders reference by Guid).
- ONE `CatalogItem` (inventory + procurement + pricing + portal catalog reference it).
- ONE `Case` (production, finance invoices, reservations reference it).
- ONE `Membership`/`OrgRole` (all authz).
- Cross-schema references are Guid-only (ADR-0008), checked by services, never FKs.

## Permission architecture (all in `PermissionCatalog`, enforced server-side)

- Catalog: `catalog.read/manage/retire/export`; pricing: `pricing.read/manage/approve`.
- Inventory: `inventory.read/item.manage/receive/adjust/reserve/consume/export`.
- Procurement: `procurement.request/approve/order (+ receive via inventory.receive)`.
- Finance: `finance.read/quote/invoice.issue/payment.record/allocate/credit.issue/refund/export`.
- CRM: `crm.read/write/deactivate/export`; support: `support.manage/assign`.
- Portal ceiling: `portal.read` + `portal.orders.create` (dentist role holds exactly this).
- Automation: `automation.read/manage/disable/approve-gate/export` (granted; NO engine yet).
- Integrations: `integrations.read/manage/revoke`, `imports.execute`, `webhooks.manage`
  (imports execute exists via `ImportService`; NO provider adapters yet).
- Design: `design.read/upload/review/decide`; dentist-side `portal.approve` defined but unused.

## Key workflows (verified end-to-end by E2E)

- Draft → Submitted → Accepted → Completed case machine with 409/422 negatives.
- Portal order: draft → submit → lab intake; idempotent submit; blind cross-clinic 404s.
- Finance Journey E (invoice → issue → partial/full payment), cross-org blind.
- Procurement Journey P (request → approve → order → receipt → match → close).
- Inventory Journey I (receive → reserve → consume → waste + lots + cross-org blind).
- Goods receipt → stock ledger movement; consumption → availability reduction.
- Import preview → row outcomes → replay; audit export CSV.

## Data ownership

- Tenant root: `OrgId` on every row + global query filters in `OperationsDbContext`.
- Money: amounts + currency on rows; historical invoices immutable (credit/refund, never rewrite).
- Stock: append-only `StockMovement` ledger; counts derive, never stored.
- Files: content-addressed assets + case links; terminal-case lock.

## Integration points (event/outbox)

- `IOutboxWriter` + `IntegrationEvents` exist; audit writer covers mutations.
- No automation rule table, no stored third-party credentials, no AI provider config.

## Unresolved / gap decisions

1. Phase 54 costing: NO recipe/BOM, NO cost-basis/overhead model, NO labor-rate model.
   Estimates vs actuals cannot be computed until these exist (additive migration needed).
2. Phase 58 automation: permissions + outbox exist, but NO rule/trigger/action store,
   NO scheduler, NO execution history. Needs additive migration + worker design.
3. Phase 59 integrations: NO provider adapters, NO secret store, NO webhook ledger.
   `ImportService` (file import) is the only real external-data path.
4. Phase 60 AI: NO provider, NO grounding pipeline; blocked until data + consent story exists.
5. Phase 57 BI depth: read-model queries exist; metric semantics documented per screen,
   no warehouse/materialized views (not needed at current volume).

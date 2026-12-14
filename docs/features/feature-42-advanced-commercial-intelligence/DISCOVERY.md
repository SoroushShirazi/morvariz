# Feature 42 — DISCOVERY.md (Advanced Commercial Intelligence)

Verified against the actual repository (branch `master`, HEAD `f856007`;
Features 36–41 present in the working tree, uncommitted, full integration
771/771 at last run).

## Existing commercial foundations (reused — no duplicates)

| Capability | Actual state | Files |
|---|---|---|
| Service catalog | `CatalogItem` (code unique/org, name, category string, unit, basePrice, currency, IsActive, retire-never-delete) + `CatalogService` (create/update/retire/reactivate/search) + portal listing | `Domain/Catalog/Catalog.cs`, `Application/Catalog/CatalogService.cs` |
| Price lists | `PriceList` (name, currency, ValidFrom/To, IsActive; single active window per org enforced) + `PriceListItem` upsert + `PricingService` (create/deactivate/set price/list/override list) | `Application/Catalog/PricingService.cs` |
| Org-specific pricing | `ClinicPriceOverride` (clinic+item price, no validity window) — resolution: override → covering list → base price, with basis string | same |
| Invoicing | `Invoice`/`InvoiceLine`/`Payment` — decimal(19,4), derived balances, immutable payments, **A1: accept-time case-line snapshots are the authoritative invoice prices** (never the live catalog); A5 one live invoice per case; A2 single currency; A10 payment idempotency | `Domain/Finance/Finance.cs`, `Application/Finance/FinanceService.cs` |
| Permissions | `pricing.read`, `pricing.manage`, `pricing.approve`, `finance.invoice.issue`, `audit.read` already in the catalog | `Application/Identity/PermissionCatalog.cs` |
| Audit | `IAuditWriter` append-only events with actor/org/correlation | `Application/Audit/Audit.cs` |
| Frontend | `Pricing.tsx` (price lists + overrides), `Finance.tsx`, `Catalog.tsx` pages; `priceLists` nav key | `frontend/src/pages/*` |

## Missing for Feature 42 (verified gaps)

1. **Pricing rules** — no rule engine beyond override/list/base; no simulation or structured explanation.
2. **Contracts** — nothing exists.
3. **Discounts** — nothing (invoice-level manual discount only).
4. **Negotiated pricing** — only the window-less clinic override; no lifecycle/approval/history.
5. **Historical prices** — no append-only price history; old values are overwritten by upserts.
6. **Price changes** — no request/approval/schedule/apply workflow.
7. **Approval rules** — `pricing.approve` exists but no configurable thresholds or decision records.
8. **Org price-list assignment** — only per-clinic item overrides.
9. **Invoicing integration** — snapshots exist (A1); no commercial provenance/breakdown captured on lines; no commercial preview endpoint.
10. **Commercial audit** — generic audit works; commercial events need consistent coverage.

## Design decisions

- New `Domain/Commercial/Commercial.cs` (11 small entities) + one store seam + one
  `CommercialService` + a pure `CommercialPricingEngine` (decimal math,
  documented precedence, structured explanation). Existing `PricingService`
  remains the legacy list/override manager; the engine extends it.
- Precedence: approved+active **negotiated price** → active **contract line**
  → **org price-list assignment** → **clinic override** (legacy) → **covering
  price list** (legacy) → **eligible pricing rules** (priority order) →
  **eligible discounts** (stacking policy) → **base price** fallback.
- Money: decimal; 4-dp display (matches decimal(19,4)); rounding per line.
- History: append-only `CommercialPriceHistory` with half-open effective
  intervals; written by every effective-price mutation in the new domain.
- Invoices keep A1 snapshots; Feature 42 adds `CommercialSnapshotJson` on
  `InvoiceLine` (provenance captured at creation) + a case-based commercial
  **preview** endpoint explicitly labeled as an estimate.
- Permissions: reuse `pricing.read/manage/approve`, `finance.invoice.issue`,
  `audit.read`. No new permission strings.
- Migration M119 (additive, schema `commercial` + one column on
  `billing.InvoiceLines`).

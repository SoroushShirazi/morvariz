# Feature 42 — Advanced Commercial Intelligence

Group 6 — Commercial / Enterprise · Feature 42 · Implemented in the Morvariz monolith.

## Scope

The twelve canonical components, all implemented and verified:

1. **Service Catalog** — reused the existing `CatalogItem`/`CatalogService` (retire-never-delete, per-org codes); the commercial engine resolves live prices only for active items.
2. **Pricing Rules** — configurable percentage/fixed rules with scope (All/Service/Category), clinic scope, priority, validity window and audit.
3. **Price Lists** — legacy `PriceList`/`PriceListItem` lifecycle reused; `allowOverlap` added for clinic-specific lists; org-scoped assignments layer on top.
4. **Contracts** — numbered, versioned, clinic-scoped contracts with structured lines (unit price and/or discount %), state machine and immutable version snapshots.
5. **Discounts** — percentage/fixed with min-amount/min-quantity, item/category/clinic scopes, explicit stacking policy (None/BestOnly/All), eligibility reasons exposed.
6. **Negotiated Pricing** — proposal → submit → (policy-gated) approval → activation, supersession, revocation; deviation preview vs current price.
7. **Historical Prices** — append-only `CommercialPriceHistory` with half-open effective intervals, written by every effective-price mutation.
8. **Price Changes** — draft requests over a target price list, policy-gated approval (auto below threshold), schedule/apply, idempotent apply, audit.
9. **Approval Rules** — configurable policies over four dimensions (price-change %, absolute, negotiated deviation %, discount %), separation of duties (no self-approval).
10. **Organization-Specific Pricing** — clinic-scoped price-list assignments with overlap conflict detection and deterministic resolution.
11. **Invoicing Integration** — additive `CommercialSnapshotJson` provenance on invoice lines; the A1 accept-time case snapshot stays the authoritative charged amount; case-level commercial preview is explicitly an estimate.
12. **Commercial Audit** — every mutation writes the existing append-only audit pipeline (`IAuditWriter`), with actor, org, action and reason.

## Entry points

- **Backend:** `CommercialService` (`src/DentalLab.Application/Commercial/CommercialService.cs`) + pure `CommercialPricingEngine` + `CommercialEndpoints` (`/api/v1/orgs/{orgId}/commercial/*`, `/api/v1/commercial/*`).
- **Frontend:** `CommercialPage` workspace (`frontend/src/pages/Commercial.tsx`), nav entry "Advanced Commercial Intelligence" in the Commercial group (`/org/{orgId}/commercial`), permission-gated by `pricing.read`.
- **Permissions:** no new permission strings — reuses `pricing.read`, `pricing.manage`, `pricing.approve`, `finance.read`.

## Verification snapshot (see TESTING-AND-VERIFICATION.md)

- Unit tests: 39 commercial engine/rule tests pass (full unit suite green).
- Integration: 16 `CommercialTests` scenarios pass; full integration suite **785/785**.
- Architecture: 10/10. Frontend: `tsc` clean, `check:i18n` 0 problems, `vite build` ok.
- Browser E2E: `mp42-evidence.spec.ts` 1/1 on desktop-1280 with 8 genuine screenshots (EN, FA RTL, mobile viewport, isolation).

## Known limitations

See KNOWN-LIMITATIONS.md (no external pricing provider, portal users cannot access commercial surfaces, single-currency evaluations, no contract document attachments).

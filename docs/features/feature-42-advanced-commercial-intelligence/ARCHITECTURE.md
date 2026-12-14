# Feature 42 — Architecture

## Boundaries

| Concern | Owner | Notes |
|---|---|---|
| Catalog (what we offer) | `Domain/Catalog` + `CatalogService` (existing) | Reused, not duplicated |
| Price lists & legacy overrides | `PricingService` (existing) | Extended with `allowOverlap` for clinic-specific lists |
| Commercial rules/contracts/discounts/negotiations/history/changes/approvals/assignments | `Domain/Commercial` + `CommercialService` | One cohesive service, one store seam |
| Price calculation | `CommercialPricingEngine` (pure, static) | The single calculation authority |
| Invoicing | `FinanceService` (existing) | A1 accept-time snapshots remain authoritative; Feature 42 only stamps provenance + estimates |
| Audit | `IAuditWriter` (existing outbox pipeline) | No second audit system |
| Permissions | `PermissionCatalog` (existing) | Reuses `pricing.*`, `finance.*`, `audit.read` — no new strings |

## Dependency direction

`Api → Application → Domain`; `Infrastructure → Application/Domain`. The pricing engine has no dependencies on stores or the database; `CommercialService` assembles a fully resolved `CommercialContext` (all store reads happen in the service), so engine ordering never depends on database retrieval order.

## Key flows

1. **Evaluate** — `CommercialService.EvaluateAsync` resolves, in order: approved+active negotiated price → active contract line → org price-list assignment → legacy clinic override → legacy covering price list → catalog base price; then the engine layers eligible pricing rules (priority asc, id tie-break) and eligible discounts (stacking policy), rounds to 4 decimals, and returns a structured breakdown.
2. **Negotiation** — propose → submit (deviation vs current price measured against `negotiated-deviation-percent` policies) → auto-approve below threshold or `PendingApproval` + `CommercialApproval` row → approve (non-requesting approver) → supersede overlapping rows → write price history.
3. **Price change** — draft request with per-line old/new prices → submit (max increase % vs `price-change-percent` policies) → approve/schedule → idempotent apply (list prices + history rows in one unit of work).
4. **Invoice** — unchanged A1 flow; `FinanceService` now stamps `CommercialSnapshotJson` ("accept-time-case-snapshot") on each line at creation. The commercial case preview endpoint is read-only and labelled as an estimate.

## Transactions & concurrency

Every mutation is a single `IUnitOfWork.SaveChangesAsync`; `RowVersion` on commercial roots maps to `ConcurrencyConflictException` → 409. Parallel applies are idempotent (status check + rowversion guard); verified by `CommercialTests.Concurrent_Apply_Is_Idempotent`.

## Integration points

- `CommercialSnapshot.AcceptTime(...)` — stamped by `FinanceService` at invoice-line creation.
- `CaseCommercialPreview` — `/orgs/{orgId}/cases/{caseId}/commercial-preview` (estimate only).
- Audit events use the existing `audit.WriteAsync` contract with commercial action names (`commercial.*`).

# Morvariz — ERP Expansion Roadmap (Phases 50–61)

Status ledger, verified against code at HEAD `d77c14d` (2026-10-31).
Rule: a phase is COMPLETE only with implementation + tests + browser verification.
No push/deploy; no prod changes; dev migrations need explicit approval (none created).

## Phase 50 — Foundation & architecture — NEARLY COMPLETE
- Verified: nav/sidebar (pinned footer, 24-dest geometry, wall for unknown orgs —
  Phase 49 QA), typography (script-aware, 4 locales), full regression green.
- Permission architecture covers every ERP scope (see ERP_DOMAIN_ARCHITECTURE.md).
- Remaining: commit Phase 49 QA (in progress); mobile suite + backend rerun.

## Phase 51 — Catalog — COMPLETE (verify, don't rebuild)
- `CatalogItem` + code/SKU/category/unit/active, search/filter/sort/page, item detail,
  create/edit/retire, price lists + clinic overrides, import with preview/outcomes,
  catalog E2E (crm.spec) + validation errors. No deletion of transacted items (retire).
- Portal catalog is price-stripped by design.

## Phase 52 — Inventory — COMPLETE (verify, don't rebuild)
- Warehouses/locations (`StockLocation`), on-hand/reserved/available semantics,
  append-only `StockMovement` ledger with typed movements, reservations with release,
  lot/expiry fields, receive/consume/waste/adjust with reasons+perms, Journey I E2E.
- Stocktaking sessions: NOT FOUND as a dedicated flow — verify whether variance
  approval is covered by adjustments; else record as gap.

## Phase 53 — Procurement — COMPLETE (verify, don't rebuild)
- Supplier records, PR → approval → PO → receipt → match → close (Journey P),
  partial receipts, discrepancy handling, cross-org blind. Separation of duties via
  `procurement.request` vs `procurement.approve`.

## Phase 54 — Recipes/pricing/costing — PARTIAL → GAP
- DONE: service catalog (catalog items), price lists + versions + clinic overrides,
  quote/invoice distinction in finance (`finance.quote`).
- GAP: NO recipe/BOM, NO estimated-vs-actual cost derivation, NO labor rates,
  NO overhead model. Next: design minimal recipe + cost-basis (additive migration
  with explicit approval). Do NOT show margins until actuals exist.

## Phase 55 — Finance — COMPLETE (verify, don't rebuild)
- Draft → issued invoices, case-linked lines, discounts, payments (partial supported),
  credit/refund (no rewrites), receivables/overdue views, Journey E E2E, CSV exports.
- Tax/currency: configurable per org conventions; no hardcoded jurisdiction rules.

## Phase 56 — CRM — COMPLETE (verify, don't rebuild)
- Clinic profiles + dentists + contacts + portal-user distinction, activity via
  cases/communications/finance, intelligence aggregates, no second clinic directory,
  internal notes never leak to portal (E2E-guarded).

## Phase 57 — BI/analytics — COMPLETE (verify depth)
- Reports (operations/statement/stock + CSV), forecast buckets, clinic intelligence,
  workload mix, quality strips — all server-computed with drill-downs, E2E-covered.
- Metric semantics live with each screen; no invented numbers (suite asserts).

## Phase 58 — Automation — GAP
- Permissions + outbox + audit exist. NO rule store, NO scheduler, NO history.
- Next: minimal rule model (trigger/condition/action-scope/enabled/version/owner)
  for informational actions only (no auto state/finance changes); additive migration.

## Phase 59 — Integrations — GAP (except file import)
- `ImportService` file import is real. NO provider adapters, NO secret store,
  NO webhook ledger. Next: integration abstraction + test adapters; mark real
  providers "not configured" until credentials exist.

## Phase 60 — AI — BLOCKED (external dependency)
- No provider, no grounding pipeline. Blocked until data-scope + consent + provider
  contract decisions exist. Honest "not configured" state required.

## Phase 61 — Integration acceptance — IN PROGRESS (via Phase 49 QA)
- Cross-module E2E (Journeys D/E/I/P/S, portal order, finance blind, inventory blind)
  all green desktop; mobile + backend rerun pending.

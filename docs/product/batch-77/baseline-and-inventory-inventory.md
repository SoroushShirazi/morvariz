# Batch77 — Baseline & Inventory Inventory (Phase 0)

## Batch76 reconciliation
`docs/product/batch-76/` exists (23 files incl. evidence): mobile + 3D program
verified (44 mocked, 503 backend, real equipment/responsive specs green).
Preserved untouched; Batch77 keeps all responsive patterns (cards, drawers,
44px targets) and does not restyle them.

## Starting state
HEAD `bacb410` (detached), ~216 dirty entries. `:5173` foreign (PID 17168,
untouched). No Batch77 code yet.

## Domain (verified, not assumed)
- Inventory: closed units (no conversions), ledger append-only, balances
  derived (`OnHand−Reserved`), `ReorderThreshold` advisory only, `Lot` only
  trace field (no expiry/serial), `Serializable` allocation txns, OpKey
  idempotency, RowVersion concurrency, blind-404s, suspended blocks, full audit.
- Procurement: Draft→Submitted→Approved/Rejected, order Draft→Sent→
  PartiallyReceived→Received→Closed; match-receipt never posts stock (link
  table + UQ on movement); over-receive rejected; idempotent re-match;
  SupplierIntel counts-only; DemandOutlook math-only (no SLA).
- Cross-links that exist: movements/reservations → case/task (Guid refs);
  requests/lines → item; receipts → movement+line; demand ← open POs.
- Verified absent: equipment↔inventory, asset↔inventory (Batch67 assets are
  files, not stock), workbench/notification inventory hooks, supplier↔item FK
  (free-text), stock-count model, valuation/costing, expiry/serial/lot-batch
  semantics beyond the trace lot.

## Capability gaps (Batch77 work)
1. No materials command center (compose from existing totals — no new endpoint).
2. Item detail is shallow (no per-item movements/reservations/procurement view).
3. Movement rows lack related-record navigation (fields exist in payload).
4. Procurement filters client-side/URL-less (server supports status filters).
5. Order↔item link missing server-side (`itemId` filter absent on order search).
6. Reservation↔movement trace missing server-side (`reservationId` filter absent).
7. Item search has no sort param (deterministic Sku order only).
8. Supplier search URL-less (server supports q).
9. No procurement/reservation reporting; movements CSV missing (stock CSV exists).
10. Palette has no inventory/procurement record groups (shapes compatible).
11. No stock-count domain (documented boundary, not built).

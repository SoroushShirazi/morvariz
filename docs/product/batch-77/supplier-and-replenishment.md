# Batch77 — Supplier & Replenishment (Tracks 7–8)

## Track 7 — Supplier operations

### Investigation outcome: thin domain, improved presentation only

The `Supplier` entity carries identity + contact fields + `IsActive` only —
no prices, lead times, performance scores, or item FKs (verified in
`src/DentalLab.Domain/Procurement/`). The supplier directory, editor, and
deactivate/reactivate flows pre-existed. Batch77 adds:

1. **URL-persisted supplier search** (`supQ`): the `?q=` server filter existed
   but the input was local-state-only; searching now survives refresh and is
   shareable. Includes Search/Reset with the Desk/Cases Apply pattern.
2. **Supplier palette group** (`layout.tsx` command palette): suppliers are
   now found by global record search; selecting one lands on
   `procurement?supQ=<name>` — the pre-filtered directory. Same
   permission-guarded endpoint as the page.
3. **Supplier intel section** (pre-existing `SupplierIntel`, verified kept):
   counted order/receipt/discrepancy facts — no scores invented.

Fabrication explicitly avoided: no vendor ratings, lead times, or
compatibility suggestions.

## Track 8 — Replenishment & stock attention

### Investigation outcome: advisory threshold only

`InventoryItem.ReorderThreshold` is the only replenishment-adjacent field,
and it is advisory (no auto-PO, no forecast dates — verified, no planning
entity exists). Batch77 implements the largest safe improvement:

1. **Command-center attention path**: `belowReorder` flags (computed
   server-side from the stored threshold in the balances payload) were
   already shown per row; the command center's stock-records + open-requests
   cards now sit directly above them, connecting attention → procurement
   action in one screen.
2. **Demand outlook** (pre-existing, verified kept): trailing-average × lead
   time vs on-hand + open-PO inflow, with the assumption labeled on the
   section and shortfall as a rule flag, never a predicted date.

Explicitly NOT built: reorder-point editing beyond the existing item form,
automatic purchase-request creation, predictive stockout dates, min/max
policies — all require business decisions recorded in
`known-limitations-and-business-decisions.md`.

## Verification

- Mocked: `supQ` commit + row filtering.
- Backend: threshold semantics covered by existing suites (Phase 10 rerun).

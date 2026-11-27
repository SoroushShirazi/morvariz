# Batch77 — Known Limitations & Business Decisions

## Deliberately not built (missing domain contracts)

- **D1 — Stock count / variance approval:** no count entity, states, or
  posting rules. Needed: count lifecycle, approver roles, adjustment posting
  (as `Adjust` movements with reason codes?).
- **D2 — Automatic replenishment:** no min/max/reorder policies beyond the
  advisory `ReorderThreshold`. Needed: threshold semantics per item/location,
  approval for auto-created requests.
- **D3 — Supplier intelligence:** no prices, lead times, or performance
  data. Needed: which facts may be stored (contracts forbid inventing them).
- **D4 — Workbench integration:** no user-owned inventory/procurement action
  defined. Needed: which transitions assign to a user.
- **D5 — Valuation / costing / currency conversion:** no costing model.
  Needed: costing method decision before any money math on stock.
- **D6 — Lot/expiry/serial traceability:** only a trace-only `lot` text
  field exists. Needed: lot/batch entity design if recall support is wanted.
- **D7 — Equipment/material compatibility:** no relation exists. Needed:
  spare-part-BOM domain design (Batch75 equipment links are asset files,
  not stock).

## Accepted limitations of what was built

- Command-center cards are point-in-time totals, not alerts.
- Movement export is bounded at 200 rows (disclosed).
- Reports drill links need list permissions; otherwise honest `—`.
- `newest` item sort is creation order (no UpdatedAt column); labeled as such
  in code, not exposed as "recently updated" in UI copy.
- Full 47-spec real-E2E gate not run (scoped verification instead).

## Pre-existing issues encountered (not introduced)

- Batch76 pager improvement (`page / pages`) left `inventory-paging.spec.ts`
  stale — fixed test-side.
- Foreign `:5173` occupant (PID 17168, calm-wolf) — untouched.
- Pre-existing untracked `AddNotificationCenter` migration — untouched.

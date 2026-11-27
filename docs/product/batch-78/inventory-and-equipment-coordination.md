# Batch78 — Inventory & Equipment Coordination (Track 7)

## Inventory coordination (Batch77 reused, not duplicated)

- Job Pack materials section uses the `caseId` reservation + movement
  filters: active reservations (SKU → catalog item links,
  remaining/ordered, location) and latest movement context with totals.
- No second ledger; backend availability derivation untouched; each
  inventory action still goes through its authoritative service.
- Transaction boundaries: the page is read-only (zero mutations).

## Verified boundaries (not built)

- **Equipment**: zero task↔equipment FKs exist in the domain (verified by
  source grep). No machine context shown, no assignment invented, no
  spare-part compatibility inferred.
- **Procurement-by-case**: `SearchRequestsAsync` filters by status/itemId
  only (verified in service signature) — no case link exists. The Job
  Pack omits a procurement section rather than inferring requirements.

## Material conflicts

Over-reserve/terminal-task guards stay server-side (existing inventory
suites green); the Job Pack surfaces reservation states with links but
computes no frontend balance.

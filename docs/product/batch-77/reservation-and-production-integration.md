# Batch77 — Reservation & Production Integration (Track 6)

## 1. Availability semantics (reused, surfaced honestly)

The authoritative formula (`available = onHand − reserved`, derived from the
append-only ledger and active reservations) is unchanged. Batch77 surfaces it
in two more places without creating a frontend formula:

- Item detail panel shows per-location `onHand · reserved · available` from
  the balances payload (same numbers as the Balances table).
- Movement rows and the trace dialog never state balances.

## 2. Reservation detail navigation (Feature B77-07, see Track 3 doc)

The trace dialog links reservation → catalog item and reservation → case
using IDs already in the payload. Reservation rows already linked item + case
(pre-existing, verified).

## 3. Case 360° / Workbench scoping decision (documented boundary)

Investigated: `Workbench.tsx` item kinds are user-owned actionable tasks
(tickets, approvals, Coffee break?). No procurement/inventory record kind
exists there, and no domain rule marks a reservation or order as "my action".
Per the batch rules ("do not create a Workbench item for every inventory
record"), no Workbench integration was added — fabricating one would invent
an ownership semantic the domain does not define. **Requires business
decision:** define which procurement/inventory transitions are assigned to a
user before a Workbench kind can be honestly added.

## 4. Concurrency behavior (preserved, covered by existing tests)

Serializable allocation transactions, OpKey idempotency, RowVersion
conflicts, and blind-404s are untouched. New filters are read-only predicates
and cannot affect write contention. Existing reservation/concurrency
integration suites remain the verification evidence (Phase 10 gate reruns
them).

## Verification

- Mocked: trace dialog movement chain; item detail reservation counts.
- Backend: existing reservation suites (rerun in Phase 10).

# Batch83 — Baseline & Source Audit (Phase 0)

## Repository state at start

- HEAD `bacb410` (detached), 250 dirty entries (Batch79–82 work preserved).
- Only foreign `:5173` (PID 17168, calm-wolf) listening; verified by
  command line, never touched. No own servers running.
- No commits, pushes, resets, or destructive ops. Dev read-only.
- Previous batches verified present: MASTERs for 79/80/81/82 all `True`;
  Batch82 key files re-verified with substance
  (`DesignHandoffService.cs` 13,881 B, `DesignHandoff.cs` 1,288 B,
  `HandoffEndpointsTests.cs` 18,574 B, `handoff.spec.ts` 6,731 B,
  `batch82.spec.ts` 8,145 B).

## What was inspected (no behavior assumed)

Two parallel source audits (evidence in `existing-case-lifecycle-map.md`
+ `module-relationship-map.md`):

1. **Case-linked modules** — Finance (invoices carry CaseId; payments
   via invoice only), Procurement (**no** CaseId anywhere — excluded),
   Inventory (movements/reservations optional CaseId), Shipments
   (required CaseId, one-live-per-case), Tickets (required CaseId),
   Notifications (nullable anchor, no case query — excluded from
   aggregation), Audit (no CaseId — excluded; history via case events).
2. **Frontend** — Portal (cases/shipments/files/notes; prices/assignees/
   internal notes excluded — the boundary reference), Workbench buckets
   + generic item rendering, Production Center tabs, CaseDetail sections
   (**no handoffs section** — only history labels; CRUD lives in Studio),
   Command palette (federated per-endpoint search, `pageSize=5`, no
   backend global endpoint).

## Headline findings

- **No overview endpoint** exists (`/cases/{id}` routes cover slices
  only). Closest: header-only `CaseDetails`, FDI chart projection,
  preflight readiness, personal (not per-case) workbench overview.
- CaseDetail is already a 12-anchor workspace; the gap is operational
  synthesis (state, blockers, next actions), not more record lists.
- Workbench bucket rendering is generic (`WorkItem` + kind-based links);
  new buckets fit without a second subsystem.
- Portal boundary is clean and stays untouched (contract doc only).
- Global search stays federated (no unsafe global endpoint invented).

## Design direction (from evidence)

One read-only composition service (`CaseOperationsService`) over
existing services (permissions/tenant inherited, failures → honest
"unavailable" sections) + 2 Workbench buckets backed by real bounded
queries + CaseDetail operations + handoffs sections. No new tables, no
migrations, no state-machine changes, no second event stream.

# Phase 29 — Production Control Tower integration

Status: **existing module; no operational Phase 34 event/read-model integration
was added.**

Verified: `ProductionControlService` and `/production-control/*` endpoints exist,
with a `ProductionControl.tsx` page and tests. Phase 34 links to the Control
Tower from its page but does not publish events or write its read model.

## What Phase 34 reuses

- Case/task identity for queue rows.
- Readiness decisions are available for a future Control Tower consumer, but no
  event/outbox signal is currently published.

## Not implemented

- No `production.execution.blocked` / `ready` events.
- No Control Tower consumer or projection.
- No duplicate Control Tower dashboard.

Contract only: a future event should carry tenant, branch, task, case, decision,
blocker source domain and source reference.

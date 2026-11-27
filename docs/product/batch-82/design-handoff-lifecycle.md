# Batch82 — Design Handoff Lifecycle

```
Studio (exact version vN + optional task)
  │  GET preflight → checks[] + ready + existingActive + review ctx
  ▼
POST /cases/{id}/handoffs ──► Active
  │  duplicate same version ──► 409 (filtered unique index)
  │  stale version ──► 422 (stored vN ≠ requested)
  │  forged asset/task/handoff ──► 404 (blind)
  │  suspended org ──► 403 (reads stay 200)
  ▼
Active ──create h2 with supersedesHandoffId=h1──► h1 Superseded + h2 Active
Active ──POST .../cancel (tasks.cancel)──► Cancelled
Superseded | Cancelled ──► terminal (cancel/supersede → 409)
```

History (all via `ICaseHistoryStore`, visible in CaseDetail timeline):
`case.handoff-created` (detail `vN → task` or `vN (incoming)`),
`case.handoff-superseded` (`vOld superseded by vNew`),
`case.handoff-cancelled`. Audit: `handoff.created|handoff.cancelled`.

Concurrency: RowVersion on update paths; unique-violation and
`DbUpdateConcurrencyException` both map to 409 "refresh and retry"
(`EfUnitOfWork` → `SaveTaskAsync`-style catch in
`DesignHandoffService.CreateAsync|CancelAsync`).

Idempotency: no client key — the unique index IS the dedupe rule for the
only dangerous duplicate (same exact version). Retried supersede chains
create distinct rows (distinct versions), which is correct, not a dup.

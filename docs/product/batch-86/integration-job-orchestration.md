# Batch86 — Integration Job Orchestration (implemented)

`IntegrationJob` rows are the durable operation log — not a broker
(no second queue was created; the existing `IJobQueue` seam remains
available for a future async connector):

- Identity: per-org unique idempotency key (replay returns the
  original row, never re-executes).
- Lifecycle: Queued → Running → Succeeded/Failed synchronously;
  terminal rows are never rewritten. `Cancelled`/`Unknown` exist for
  future async use (unreachable today, documented).
- Attribution: connector id + connector version that executed,
  case/package/asset/handoff refs, actor, timestamps, attempt count.
- Execution history per connector + recent-global list power the
  monitor; connector `LastSuccess/LastFailure` derive from the same
  rows (single source of truth).

Retry re-executes the same row's safe operation (attempt++),
re-reading live sources: exports re-validate the pin (broken pins
fail again without duplicating packages); failed validations re-run
their checks. Succeeded jobs refuse retry (conflict — submit a new
job instead). Disabled connectors block submit and retry.

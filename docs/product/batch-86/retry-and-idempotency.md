# Batch86 — Retry & Idempotency (implemented + tested)

Only provably safe operations are retryable (connection checks and
local validations — no external side effects exist to duplicate).
Non-idempotent physical operations do not exist in this batch, so
there is nothing to blindly resubmit; the architecture states the
rule for the future: unknown external outcomes reconcile manually,
never auto-retry.

Covered by tests: duplicate submit returns the original job
(single row); Succeeded retry conflicts; Failed retry re-executes
(attempts 2, 3, same row, no duplicate packages); disabled-connector
submit/retry conflicts; malformed keys rejected. Concurrency races
resolve to conflict results (RowVersion), and key races replay the
winner instead of duplicating work.

# AI Performance and Cost

Classification: VERIFIED (local measurements) | ASSUMPTION (external bounds)

## Local behavior (measured)

- Unit suite: `AiOutputValidatorTests` 9/9 in ~36ms (in-memory, no I/O).
- Integration suite: `AiCopilotTests` 6/6 in ~1–3s total on `DentalLabOs_Test` (real SQL, Respawn reset per test). Per-call cost: a handful of indexed store reads (counts + top-N lists) + one outbox row + `SaveChangesAsync`. No background jobs enqueued.
- Bounds enforced: `AiOptions{MaxAnswerChars=4000, MaxSources=20, MaxFailuresTake=10, ProviderTimeoutSeconds=15}`; service clamps `take` to 1–10; lists capped (revisions 5, fails 5, notes/threads 20, failures 5–10).

## External cost model (not activated)

- No token usage, no provider latency, no retry cost, no concurrency load exists (no external calls). Do NOT invent AI usage allowances, quotas, prices, or overage fees.
- If a provider is approved: measure input/output chars (already returned by `AiCompletionResponse`), context-assembly row counts, p50/p95 latency, failure/retry rates, concurrent-request caps, background-processing cost. Provide non-AI fallback (the underlying lists/screens already exist) on: unavailable, rate-limited, timeout, oversized context, invalid output, or missing entitlement.

## Risk controls

- Truncation at every layer (fields 200–500, answers 4000, audit 500/2000 with redaction).
- No silent expensive retries (no external path to retry). Cached-context risk: none (no cache).

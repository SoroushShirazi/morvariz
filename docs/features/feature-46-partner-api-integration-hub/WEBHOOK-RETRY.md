# Webhook Retry

Policy constants: `DeliveryService.MaxAttempts = 8`,
`MaxDelay = 30 min`; categories in `WebhookFailureCategories`
(`Ports/WebhookDeliveryPorts.cs:63`); schedule in `DeliveryBackoff`.

## Classification

| Category | Retryable? | Source |
|---|---|---|
| `timeout` (incl. HTTP 408) | Yes | `HttpWebhookDispatcher.Categorize` |
| `dns`, `tls`, `connection-refused` | Yes | `ClassifyTransport` (socket/SSL heuristics) |
| `http-5xx` | Yes | status ≥ 500 |
| `http-429` | Yes | explicit 429 branch |
| `http-4xx` (other) | **No — terminal** | client error never recovers |
| `invalid-response` (oversize payload, unexpected) | **No — terminal** | payload cap, catch-all |
| `simulated` | No (success path) | test-only fast path |
| `disabled` (missing/inactive sub, unconfigured signing) | **No — terminal** | `FailAsync(recordAttempt)` or silent |

`IsRetryable` encodes exactly this; unknown categories fall back to
retry iff `httpStatus >= 500`. Unit-covered in
`PartnerWebhookSigningTests.Retry_Classification_Matches_Policy`.

## Backoff and dead-letter

`DeliveryBackoff.Compute(attempt, MaxDelay)` = `5·2^attempt` seconds,
capped at 30 min (attempt is the post-increment count). Each failure sets
`NextAttemptUtc = now + backoff` and appends an attempt row; reaching
`MaxAttempts` (or any terminal category) moves the delivery to
`DeadLetter`, which is terminal per `DeliveryStatus.IsTerminal`.

## Scheduling and replay

`WebhookDeliveryWorker` (disabled by default, `WorkerEnabled=false`) polls
with a clamped interval (30–3600 s) plus jitter and calls
`ProcessDueGlobalAsync` (cap 500); the manual
`POST .../deliveries/process` endpoint shares the same path (cap 100).
`ReplayAsync` resets to `Pending` with `AttemptCount = 0` and the **original**
`EventId` (audit `partner.delivery.replayed`); attempt history is
append-only and never rewritten.

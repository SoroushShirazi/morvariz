# Webhook delivery reliability

Outbound partner webhooks (`DeliveryService` + `HttpWebhookDispatcher` +
`WebhookDeliveryWorker`) and provider receipt ingress (`DeliveryWebhookService`)
are **at-least-once** systems. This page records the guarantees, the retry
table, the signature schemes, and the operator recovery paths.

## 1. Delivery guarantees

- **At-least-once, never at-most-once.** A delivery row is claimed with a
  `RowVersion` race (`Pending`/`Failed` → `Processing`), so concurrent workers
  never double-process; but a crash between a successful partner POST and the
  DB commit re-sends the same business event on the next pass. Partners MUST
  deduplicate on `EventId` (and SHOULD honor the `Idempotency-Key` header,
  `{subscriptionId:N}:{eventId}`, stable across retries of one delivery).
- **Fan-out is idempotent.** `FanOutAsync` replays a business event to the
  existing row (`FindByEventAsync`); the same event never creates a second
  business delivery row, and `ReplayAsync` resets to `Pending` with the
  ORIGINAL event identity (never a new business event).
- **No ordering guarantee.** Due rows drain oldest-first per query, but retries
  re-enter the queue with future `NextAttemptUtc` values, so a later event can
  arrive before an earlier one is retried. Consumers must tolerate reordering
  (use `OccurredAtUtc` / `EventId` to reconcile).
- **Attempt history is append-only and durable.** One `WebhookDeliveryAttempt`
  row per attempt (`Simulated` / `Delivered` / `Failed`), never rewritten;
  `GET delivery detail` exposes them for triage.

## 2. Retry table

| Failure | Category | Retryable | Terminal state |
|---|---|---|---|
| Timeout (10 s default, clamped 1–60 s) | `timeout` | yes | `DeadLetter` after 8 attempts |
| DNS failure | `dns` | yes | `DeadLetter` after 8 attempts |
| Connection refused / reset | `connection-refused` | yes | `DeadLetter` after 8 attempts |
| TLS / certificate | `tls` | yes (see risk below) | `DeadLetter` after 8 attempts |
| HTTP 5xx, 408, 429 | `http-5xx` / `http-429` | yes | `DeadLetter` after 8 attempts |
| HTTP 4xx (other) | `http-4xx` | **no** | immediate `DeadLetter` |
| Oversized payload (> `MaxPayloadBytes`) | `invalid-response` | **no** | immediate `DeadLetter` |
| Missing signing config | `disabled` | **no** | `Failed` (re-tried; recovers when configured) |
| Test-only subscription | `simulated` | n/a | `DeliveredSimulated`, no network I/O ever |

Schedule (legacy): `NextAttemptUtc = now + min(5 * 2^attempt, 30 min)`, attempts
1–8 → roughly 10 s, 20 s, 40 s, 80 s, 160 s, 320 s, 640 s, then dead-letter.
The curve has **no jitter today** (`DeliveryBackoff.Compute`): after a mass
partner outage, all due deliveries become due simultaneously. The replacement
policy `WebhookRetryPolicy` (equal jitter, same envelope `[delay/2, delay]`,
seeded-`Random` overloads for tests) is implemented in
`Integration/Dispatch` and covered by `WebhookDeliveryReliabilityTests`;
adopting it in `DeliveryService.FailAsync` / `MarkFailedAsync` is a
one-line-per-site handoff to the owning workstream (this repo forbids
cross-workstream edits).

## 3. Signature scheme (outbound)

- Canonical input: `{unixTimestamp}.{eventId}.{sha256-hex(payload)}`,
  HMAC-SHA256 with the per-subscription derived secret
  (`WebhookSigner.NewSecret(master, subscriptionId, version)` — base64url,
  nothing recoverable stored).
- Verification is constant-time; timestamps must be within
  `TimestampToleranceSeconds` (300 s) of now and not more than 5 minutes in
  the future (future bound is hardcoded — candidate for config).
- Every attempt re-signs with a **fresh timestamp** (retries hours later
  still pass the window); the `Idempotency-Key` stays stable so freshness
  never breaks deduplication.
- Headers sent: `X-DentalLab-Signature`, `X-DentalLab-Timestamp`,
  `X-DentalLab-Event`, `X-DentalLab-Key-Version`, `X-DentalLab-Schema`,
  `X-DentalLab-Delivery` (subscription id), `Idempotency-Key`, `User-Agent`.
- Rejections carry a category (`missing-signature`, `invalid-timestamp`,
  `stale-timestamp`, `signature-mismatch`), never the secret.

## 4. Receipt ingress (inbound, provider → us)

- Separate scheme: HMAC-SHA256 over `{unixTimestamp}.{rawBody}` with the
  `DeliveryWebhooks:Secret` (`X-Morvariz-Signature`, `sha256=` prefix),
  skew window `MaxSkewSeconds` (300 s), hard body cap `MaxBodyBytes`
  (65 536 B, enforced while streaming — oversized bodies are rejected before
  buffering). Missing secret = fail closed (503).
- Receipts are append-only keyed by `(provider, providerEventId)`; duplicates
  ack `{ duplicate: true }` without regressing message state.
- `Bounced` / `Complained` receipts suppress the recipient hash permanently
  (expiry `null`); plain `Failed` receipts do not suppress.

## 5. Suppression list (platform Email/SMS)

- Checked at enqueue (`DbDeliveryQueue`: suppressed → terminal `Suppressed`
  message, metrics, **no job row**, business response shape unchanged) and
  **rechecked before send** (`DeliveryJobHandlerBase`: a bounce landing
  during queue latency never reaches a provider).
- Partner webhooks have no suppression concept: the analog is subscription
  state — inactive/missing subscriptions are skipped (`Failed`, category
  `disabled`, no attempt row). Poison endpoints are handled by the
  retryable/terminal classification above, not by suppression.

## 6. Secrets and PII hygiene

- Signing secrets are derived, never stored, shown once at issuance/rotation,
  and never logged: dispatch failures record only category + truncated
  one-line reason (≤ 200 chars, response bodies never stored); attempt rows
  and the delivery log carry hashes, never addresses or secrets; job payloads
  are redacted to `{}` on terminal state (including the poison path).
- Pinned by tests: attempt `Error` fields are asserted secret-free, and the
  status endpoint test asserts no code/address leaks.

## 7. Poison endpoints and metrics gaps (known)

- `tls` is classified retryable; a permanently broken certificate burns all
  8 attempts before dead-lettering — consider treating persistent TLS as
  terminal after N consecutive TLS failures.
- A `disabled` (unconfigured master secret) delivery retries to `DeadLetter`
  instead of parking; replay after configuration recovers it, but parking
  would be cheaper.
- The outbound webhook path emits **no OpenTelemetry metrics** today
  (platform delivery has `Enqueued/Sent/Failed/Expired/Suppressed/Receipt`;
  `DeliveryService` takes no metrics port). Attempt rows are the durable
  signal; a `IDeliveryMetrics`-style port on the dispatcher is the natural
  follow-up.

## 8. Operator recovery

1. **Dead letter triage:** `GET` delivery detail → attempt history shows the
   terminal category (`http-4xx` = fix the partner contract; `http-5xx` /
   `timeout` after 8 = partner outage; `tls` = certificate).
2. **Replay:** `ReplayAsync` resets to `Pending`, attempt count to 0, same
   `EventId` — safe to re-run after the partner recovers.
3. **Suppressions:** platform operator console lists/removes recipient
   suppressions (`delivery.suppression.remove`, audited); removal re-enables
   future sends, never retroactively.
4. **Secret rotation:** `RotateSecretAsync` bumps the version atomically; the
   old key stops working immediately, in-flight retries use the version
   pinned at dispatch time.
5. **Worker:** `WebhookDeliveryWorker` is disabled by default
   (`PartnerWebhooks:WorkerEnabled`); poll interval 30 s–1 h with jitter.
   Manual `ProcessDue(Global)Async` + replay cover environments without it.

# Delivery broker — operations guide

Transactional outbox for every outbound message (email OTP, SMS OTP, invite /
password-reset / email-confirm links, in-app notices). The API never calls a
provider inline: services enqueue a `delivery.*` job in the SAME unit of work
as the business write, and the existing `JobRunner` delivers it (retry with
backoff, dead-letter, idempotent enqueue, RowVersion claim). Provider receipts
and operator controls sit on top of that durable core.

Architecture decision: **ADR-0021** (`docs/architecture/architecture-decisions/
ADR-0021-delivery-service-boundary.md`). Delivery stays an in-process bounded
module for the Windows product; extraction is a later strangler migration with
explicit triggers.

## Topology

| Table (schema `platform`) | Role |
|---|---|
| `JobQueueItems` | Durable work item: `JobType` = `delivery.email|sms|inapp`, Priority Critical 100 / Normal 50 / Bulk 10, retry/backoff/dead-letter, RowVersion claim. Payload holds secrets only while queued/sending. |
| `DeliveryMessages` | First-class lifecycle state, one row per MessageId, written with the job in the same unit of work. Survives payload redaction. |
| `DeliveryLogs` | Terminal audit (Sent/Expired) used by throttling and legacy status fallback. Recipient **hash** only. |
| `DeliveryReceipts` | Append-only provider receipts; unique `(Provider, ProviderEventId)` makes webhook redelivery idempotent. |
| `DeliverySuppressions` | Global channel + recipient-hash suppression from bounce/complaint. No raw address. |

### State machine

```
Queued ──► Sending ──► Sent ──► Delivered
  │           │          │
  │           ├──► Expired (TTL passed before send)
  │           └──► Failed  (retries exhausted / provider receipt bounce|complaint|failed)
  ├──► Suppressed (recipient on the suppression list; no job row)
  └──► Cancelled  (operator cancelled before send)
```

`DeliveryMessages.Attempts` counts provider attempts. `FailureCode` is a stable,
PII-free code (`provider_timeout`, `provider_unavailable`, `invalid_payload`,
`throttled`, `expired`, `recipient_bounced`, `recipient_complained`,
`cancelled_by_operator`, `recipient_suppressed`, `unknown`). Raw exception text
stays in logs only.

Secret hygiene: payloads carry codes/tokens only while queued/sending; the
runner replaces the payload with `{}` on Done/DeadLetter
(`IRedactPayloadOnCompletion`). Providers must still never log secrets.

## Configuration

| Section | Key | Default | Notes |
|---|---|---|---|
| `Jobs` | `PollIntervalSeconds` | 5 (2 in Development) | worker cadence |
| `DeliveryThrottle` | `SmsPerRecipientPerHour` | 10 | cost/abuse guard |
| `DeliveryThrottle` | `SmsGlobalPerMinute` | 30 | cost/abuse guard |
| `DeliveryThrottle` | `EmailPerRecipientPerHour` | 20 | abuse guard |
| `Smtp` | `Provider` | — | `Smtp` = real delivery, `File` = dev inbox, unset = fail-closed 503 |
| `DeliveryWebhooks` | `Secret` | — | HMAC shared secret; unset = webhook 503 (fail closed). New installs get a random value from `Initialize-DentalLab.ps1`; existing installs set `DeliveryWebhooks__Secret`. |
| `DeliveryWebhooks` | `MaxSkewSeconds` | 300 | accepted timestamp window |
| `DeliveryWebhooks` | `MaxBodyBytes` | 65536 | hard receipt body cap |

Fail-closed contract: without a provider the request is rejected (503 for OTP,
dependency error for links) BEFORE any business row is written — never a fake
200. Anti-enumeration responses are unchanged (always-200 where they were).
Suppressed recipients keep the same response shape but produce a `Suppressed`
state and no provider call.

## Status API

`GET /api/v1/deliveries/{messageId}` (anonymous capability URL, no PII):

```json
{
  "messageId": "…",
  "channel": "email",
  "template": "otp-email",
  "state": "queued|sending|sent|delivered|expired|failed|suppressed|cancelled",
  "attempts": 1,
  "provider": "smtp|file|inapp",
  "createdAtUtc": "…",
  "updatedAtUtc": "…",
  "expiresAtUtc": "…",
  "sentAtUtc": "…",
  "failureCode": null
}
```

Unknown ids return 404. The response never contains the address, the code, the
token or a raw provider error.

## Provider receipts (webhook)

`POST /api/v1/deliveries/webhooks/{provider}` — anonymous, HMAC-authenticated.
Provider adapters map vendor payloads to this contract; vendors cannot hold a
Morvariz session.

Headers:

| Header | Value |
|---|---|
| `X-Morvariz-Timestamp` | Unix seconds |
| `X-Morvariz-Signature` | `sha256=` + HMAC-SHA256(`{timestamp}.{rawBody}`, secret), hex |

Payload:

```json
{
  "eventId": "provider-event-id",
  "messageId": "00000000-0000-0000-0000-000000000000",
  "providerMessageId": "optional-vendor-id",
  "status": "delivered|bounced|complained|failed",
  "occurredAtUtc": "2026-11-23T10:00:00Z",
  "reasonCode": "mailbox_full"
}
```

Either `messageId` or `providerMessageId` is required. `eventId` is required and
idempotent per provider. Responses: `202` accepted, `200` duplicate (same
`eventId`), `400` malformed, `401` signature/timestamp failure, `404` unknown
message, `503` secret not configured. `bounced` and `complained` add a permanent
suppression for the channel+recipient hash; `delivered` advances state to
`Delivered`; `failed` marks `Failed` without suppression.

## Platform-operator API

All routes require the `platform.admin` policy **and** a configured platform
operator (`Saas:Platform:AdminUserIds` / `AdminEmails`; the Development domain
is test-only). Organization ownership is not a platform credential.

| Route | Purpose |
|---|---|
| `GET /api/v1/platform/deliveries?state=&channel=&tenantId=&limit=` | Queue/DLQ list; no addresses, no secrets. |
| `GET /api/v1/platform/deliveries/summary` | Counts by state/channel, oldest queued age, receipts last 24h, active suppressions. |
| `POST /api/v1/platform/deliveries/{messageId}/cancel` | Cancels only a Queued message; closes the job, redacts its payload, writes `failureCode=cancelled_by_operator`. Audited. |
| `DELETE /api/v1/platform/deliveries/suppressions/{channel}/{recipientHash}?reason=` | Removes a false-positive bounce/complaint. Audited. |

Mutations write an audit event (`delivery.cancel`,
`delivery.suppression.remove`) through the same outbox as other audit rows.

## Metrics

OpenTelemetry `Meter("DentalLab")`:

| Metric | Type | Tags |
|---|---|---|
| `dentalab.delivery.enqueued` | Counter | channel, template, priority |
| `dentalab.delivery.sent` | Counter | channel, template |
| `dentalab.delivery.failed` | Counter | channel, template, code |
| `dentalab.delivery.expired` | Counter | channel, template |
| `dentalab.delivery.suppressed` | Counter | channel |
| `dentalab.delivery.receipts` | Counter | provider, status |
| `dentalab.delivery.send.duration` | Histogram (s) | channel, template |

Never add recipient addresses, tokens or message bodies as metric tags.

## Triage

- `state=failed` (retries exhausted / provider failure): read
  `DeliveryMessages.FailureCode` for the stable cause and `JobQueueItems.LastError`
  for the same code on delivery jobs. Fix the cause, then re-request from the
  product flow (secrets are redacted; a manual replay cannot resurrect an OTP
  or invite token).
- `state=expired`: intent lapsed (OTP TTL passed before delivery) — request a
  new code. Normal under provider outage, not data loss.
- `state=suppressed`: a bounce/complaint suppressed the recipient hash. Review
  the receipt, then remove the suppression with the operator API only if the
  address is valid.
- Growing `Queued` with old `NextAttemptUtc`: a second poller is competing
  (two API hosts on one database). There must be exactly one active poller per
  database; stop the stale host (check for orphaned `dotnet run` /
  `DentalLab.Api` processes, e.g. a forgotten E2E stack).
- SMS costs: throttle counters come from `DeliveryLogs`; per-recipient hourly
  and global per-minute caps return 429 at request time.
- Webhook 401: check the timestamp skew and that the secret matches the
  provider adapter. 503: configure `DeliveryWebhooks:Secret` before pointing a
  provider at the endpoint.

## Tests

- `DeliveryBrokerTests`: real queue → runner → provider capture → redaction →
  status; priority order; expiry; poison → dead-letter; in-app fan-out.
- `DeliveryLifecycleTests`: first-class state, receipt idempotency, delivered /
  bounce suppression, webhook signature/replay rejection, operator list/cancel
  and redaction.
- `DeliveryLifecycleTests` (unit): HMAC canonicalization, failure classification,
  recipient hashing, receipt status semantics.
- HTTP contract suites run against an inline dispatcher (same routing logic,
  synchronous) so 70+ specs stay deterministic; the durable loop is proven by
  the real-worker suites + E2E.
- E2E file-inbox helpers poll with a deadline (`E2E_INBOX_TIMEOUT_MS`, default
  30s; OTP spec waits for a *changed* code) because delivery is asynchronous.

## Known gaps (honest)

- Real SMS vendor adapter and production SMTP credentials are not part of this
  repository; Development uses the file inbox and production fails closed.
- Provider-specific receipt adapters (mapping a vendor's payload/signature to
  this contract) remain integration work; the core endpoint/contract is ready.
- One poller per database; multi-host leader election or an external broker is
  an extraction-phase concern (ADR-0021).
- No automatic retention purge for `DeliveryReceipts`/`DeliverySuppressions`;
  retention periods are an owner decision (ADR-0018).

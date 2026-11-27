# Feature 46 — Test Strategy

Synthetic fixtures only, isolated Test DBs, loopback-only network. No
external calls, no real secrets.

## Unit (`tests/DentalLab.UnitTests`)

- `PartnerWebhookSigningTests` (7 facts): sign/verify round-trip, tamper and
  wrong-key rejection, `stale-timestamp` / `invalid-timestamp` categories,
  derived-secret stability per (subscription, version), backoff schedule
  (10s/20s/…/30m cap, deterministic), retry classification
  (timeout/dns/tls/5xx/429 retryable; 4xx/simulated/disabled terminal),
  SSRF guard (private/loopback/non-default-port/http denied for live,
  allowed for test-only), orders scopes reserved.
- `PartnerContractTests` (5): scope catalog invariants.
- Run: `dotnet test tests/DentalLab.UnitTests -c Release`.

## Service-level integration (`tests/DentalLab.IntegrationTests`)

- `PartnerPlatformTests` (8): approval-before-credentials, revoke, scope
  enforcement, SSRF rejection, fan-out idempotency, dead-letter + replay,
  idempotent inbound tracking, cross-org blind 404.
- `PartnerWebhookDeliveryTests` (8): signature categories, live dispatch to
  loopback `HttpListener` (signed payload asserted), failure classification
  + backoff, attempt-history append-only + idempotent redelivery,
  retry-to-dead-letter + replay identity, `api.access` entitlement gate,
  atomic rotation, activity redaction + isolation + prune.
- Run: `dotnet test tests/DentalLab.IntegrationTests -c Release`
  with `DentalLab_TestConnection` → `DentalLabOs_Test_Mp26`.

## HTTP contract (`PartnerApiContractTests`, 10)

Versioned routes, 401 unknown-key without leak, scope allow/deny, revoke
and rotation at the wire, cross-org isolation, v2 404 problem, OpenAPI
path consistency, subscription secret rotation + delivery/activity
redaction, 429 with `Retry-After` + `rate-limited` code (tiny-rate
factory, `PartnerPerMinute=5`).

## E2E (`frontend/e2e/mp46-*.spec.ts`)

- `mp46-evidence`: scenarios A (register→approve→key→v1 read with real
  clinic/case), B (insufficient scope 403), C (revoke), D (rotation),
  E/F (webhook subscribe→secret rotate→process→history→replay), I
  (cross-org 403), K (suspension blocks keys, history retained), L
  (v2 404 + OpenAPI), N (activity redacted but correlated), M (developer
  tab EN+FA screenshots to `evidence/`).
- `mp46-performance`: times 11 endpoints (registry → activity), logs
  `PERF46` latency/bytes, asserts statuses only — no SLA invented.

## Concurrency and isolation

RowVersion claim races (worker double-claim, concurrent rotation),
replay-same-`EventId` idempotency, cross-partner/cross-org/cross-branch
negatives, redaction assertions (`DoesNotContain("dlp_")`, secret-prefix
absence) at service, HTTP, and E2E layers.

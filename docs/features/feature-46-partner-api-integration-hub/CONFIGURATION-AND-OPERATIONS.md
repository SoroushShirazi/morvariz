# Feature 46 — Configuration and Operations

## `PartnerWebhooks` options

Bound in `DependencyInjection.cs:270` from the `PartnerWebhooks` section
(`src/DentalLab.Application/Integration/PartnerWebhookOptions.cs`):

| Key | Default | Meaning |
|---|---|---|
| `WorkerEnabled` | `false` | Background delivery worker off unless enabled per environment. Manual `POST …/deliveries/process` and replay always available. |
| `IntervalSeconds` | `300` | Poll cadence; worker clamps to 30–3600s and adds jitter. Worst-case scheduling latency. |
| `HttpTimeoutSeconds` | `10` | Per-attempt live HTTP timeout, clamped to 1–60s. |
| `MaxPayloadBytes` | `65536` | Outbound payload cap; oversize fails `invalid-response` (never retried, never sent). |
| `TimestampToleranceSeconds` | `300` | Accepted signature age for verification guidance. |
| `ActivityRetentionDays` | `90` | Worker pass prunes older activity rows (cap 5000/pass). |
| `HmacMasterSecret` | `""` (empty) | Platform master for derived per-subscription secrets. **Fail-closed**: empty means live subscriptions cannot be created or dispatched; test-only still simulates. From a secret store, never source. |

## Rate limiting

`RateLimit:PartnerPerMinute`, default `300` (fixed window, per credential
prefix, IP fallback; `RateLimiting.cs:49,138`). Rejections are 429
`rate-limited` problem+json with `Retry-After`. Contract tests override to
`5` (`PartnerApiContractTests`, tiny-rate factory) to prove the 429 path.

## E2E stack recipe (isolated Test DB only)

```powershell
powershell -ExecutionPolicy Bypass -File scripts/setup-e2e-db.ps1
powershell -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290
# API http://127.0.0.1:5299/api/v1, web http://127.0.0.1:5290
# E2E_API_URL, E2E_DB_NAME (= DentalLabOs_Test_E2E), E2E_INBOX_DIR for file assertions
dotnet run --no-build -c Release            # from src/DentalLab.Api
npx playwright test e2e/mp46-evidence.spec.ts e2e/mp46-performance.spec.ts
```

Specs refuse non-test databases (`/test/i` guard on `E2E_DB_NAME`).

## Worker enablement

Set `PartnerWebhooks:WorkerEnabled=true` (+ `IntervalSeconds`,
`HmacMasterSecret`) in the target environment only. Test hosts keep it
`false` so deliveries never move implicitly. The worker logs processed and
pruned counts; failures are per-batch logged, never fatal.

## Retention prune

`IntegrationActivityService.PruneAsync(retention, cap)` runs inside the
worker pass. Manual equivalent: resolve the service in a scope and call
`PruneAsync(TimeSpan.FromDays(90), 5000)`. Delivery attempts are history
and are never pruned by the worker.

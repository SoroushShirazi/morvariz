# Feature 46 — Rate Limiting

Policy: `partner-api` fixed-window 300/min per credential prefix.
Source: `Api/RateLimiting/RateLimiting.cs` (`RateLimitOptions.PartnerPerMinute = 300`).

## Partitioning

- Authenticated: `partner:<first-12-chars-of-key>` from `X-Api-Key`.
- Unauthenticated / short key: `ip:<RemoteIpAddress>` fallback (`unknown` if absent).
- Window: 1 minute fixed, `QueueLimit = 0` (no queueing).
- Scope: single-instance in-memory (`FixedWindowRateLimiter`, per-process).
- Documented limit: NOT a distributed/global limiter; multi-instance
  deployments do not share counters. No change claimed here.

## Rejection contract

- Status `429`, header `Retry-After: 60`.
- Body: standard `problem+json` via `ProblemFactory` with
  `Errors.RateLimited()` (`code: "rate-limited"`) + correlation id.
- `OnRejected` logs best-effort `IntegrationActivity` (`rate-limited`)
  only when the presented key resolves to a known credential hash;
  unknown keys leave no org-scoped trace.

## Related policies (separate)

- `auth-login` (120/min/IP): login/refresh/logout.
- `auth-register` (120/min/IP): register/reset/confirm/invite-accept.
- Partner v1 group (`/api/v1/partner/v1`) uses `RequireRateLimiting(Partner)`.
- Business APIs otherwise have no global throttle by design.

## Rate limit vs quota vs metering

- Rate limit (this file): abuse brake against floods; generous by design.
- Entitlement gate (Feature 45): `api.access` checked per partner-API call
  (`PartnerApiService`); non-entitled orgs are excluded from fan-out.
- No per-plan quota/usage-metering headers are implemented; not claimed.

## Test

- Config section `RateLimit` is bound lazily per request so tests can set
  a tiny window (e.g. `PartnerPerMinute = 5`), fire ~6 rapid requests,
  and assert at least one `429` with `Retry-After` present.

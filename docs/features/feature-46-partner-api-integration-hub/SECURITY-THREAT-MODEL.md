# Feature 46 — Security Threat Model

Scope: partner API keys, webhooks, delivery worker, activity logs.

| # | Threat | Attack path | Control | Test |
|---|---|---|---|---|
| 1 | Brute-force key | Guess `dlp_` key | 256-bit random (32B), SHA-256 hash-only, 300/min brake | Auth-failure + 429 tests |
| 2 | Key leakage | Log/DB exposure | Hash-only storage, once-only reveal, prefix-only reads | Redaction test |
| 3 | Replay (API) | Reuse stolen key | Revoke/rotate/expiry, `TouchAsync` hygiene | Revoked-denied test |
| 4 | Scope escalation | Call beyond grant | Per-call scope check on every v1 route | Insufficient-scope test |
| 5 | Tenant breakout | Forge orgId | Credential-derived `OrgId`, org-pinned queries | Cross-org blind-404 test |
| 6 | IDOR | Guess delivery/sub id | Ownership re-check per row | Cross-partner denied test |
| 7 | SSRF via callback | Internal URL | `CallbackUrlValidator` (private/loopback/metadata block; live https+default-port+public DNS) | Validator tests |
| 8 | DNS rebinding | TOCTOU on host | Documented limitation; live dispatch allow-list guidance | Docs + review |
| 9 | Signature forgery | Fake webhook | HMAC-SHA256 + timestamp (300s) + key id; constant-time verify | Signing tests |
| 10 | Flooding | Key flood | Per-prefix 300/min fixed window + `Retry-After: 60` | 429 contract test |
| 11 | Retry amplification | Forced redelivery storm | `MaxAttempts=8`, `5·2^attempt` cap 30m, DeadLetter | Backoff/worker tests |
| 12 | Oversized payload | Memory exhaustion | `MaxPayloadBytes` (64KB) bound at fan-out + HTTP timeout 10s | Payload-cap test |
| 13 | Secret leakage (webhook) | Old secret reuse | Per-subscription derived secret, versioned, rotate bumps | Rotate-secret test |
| 14 | Log injection | Malicious endpoint strings | Endpoint truncated 200, no headers/payloads/patient data | Redaction test |
| 15 | Rotation race | Concurrent rotate | Same-UoW atomicity + `RowVersion`; loser gets `409` | Concurrency test |
| 16 | Entitlement bypass | Non-paying org fan-out | `api.access` (Feature 45) gate retained on API + fan-out | Entitlement test |

## Residual limits (accepted, documented)

- Limiter is per-instance in-memory; no distributed/global enforcement.
- No mTLS / OAuth for partners (API keys are the M2M mechanism).
- HMAC master secret lives in config/secret store (`HmacMasterSecret`);
  empty means live dispatch fail-closed (test-only still simulates).
- Worker disabled by default (`WorkerEnabled=false`); manual process
  endpoint remains for single-purpose/test deployments.

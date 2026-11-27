# Feature 46 — API Documentation

Source: ASP.NET Core OpenAPI (`Program.cs: AddOpenApi` / `MapOpenApi`).
Served at `/openapi/v1.json` in Development only. No Scalar/Redoc in prod.

## What Feature 46 adds

- `WithSummary` / `WithDescription` on management + v1 routes:
  - `RotatePartnerCredential`: atomic rotate, old key dies immediately,
    new raw key shown once.
  - `CreateSubscription`: SSRF-validated callback, per-subscription HMAC
    secret returned once.
  - `RotateSubscriptionSecret`: version bump, old secret stops verifying.
  - `GetDelivery`: state + immutable attempt timeline, no payloads/secrets.
  - `ListIntegrationActivity`: redacted operational diagnostics only.
- Per-route scope requirements documented alongside each v1 endpoint
  (`cases.read`, `handoffs.read`, `shipments.read`, `catalog.read`,
  `invoices.read`).

## Accuracy contract

- A contract test asserts the served `/openapi/v1.json` contains the
  implemented partner paths (management + `/api/v1/partner/v1/*`) so docs
  cannot drift from routes. Failing paths fail the test; no hand-kept list.

## Safe examples

- All human examples use fake values only: keys like
  `dlp_example_...`, hosts like `https://hooks.example.com/...`.
- No real credential, real org id, or real patient data appears in docs.

## Error catalog (from the real contract)

From `Domain/Common/Error.cs` + `Api/Errors/ProblemFactory.cs`:

| Code | HTTP | Meaning |
|---|---|---|
| `authentication-failed` | 401 | Missing/unknown `X-Api-Key` |
| `forbidden` | 403 | Revoked/expired/suspended/scope-denied/org mismatch |
| `not-found` | 404 | Blind-404 for cross-tenant credential/partner reads |
| `conflict` | 409 | Revoked-rotated, concurrent change, unapproved partner |
| `validation` | 400 | Bad URL, label, status, idempotency key |
| `rate-limited` | 429 | Fixed-window exceeded; honours `Retry-After` |

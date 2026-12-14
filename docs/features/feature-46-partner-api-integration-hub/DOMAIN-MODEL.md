# Feature 46 — Domain Model

Source: `src/DentalLab.Domain/Integration/PartnerEcosystem.cs`,
`IntegrationActivity.cs`. All entities carry `OrgId` (tenant pin).

## Entities

- `PartnerApplication` — identity row: `Name`, `ApplicationName`, `Contact`,
  `Documentation`, `ApprovedScopes` (CSV), `Status`, `IsTest`,
  `DecidedBy/At`, `DecisionNote`, `RowVersion`.
- `PartnerCredential` — one API key: `KeyHash` (SHA-256 hex, only stored
  form), `KeyPrefix` (12 chars, lookup narrowing), `Label`, `ExpiresAtUtc`,
  `RevokedAtUtc`, `LastUsedAtUtc` (hygiene, best-effort `TouchAsync`).
- `WebhookSubscription` — `EventType`, `SchemaVersion` (`v1`), `CallbackUrl`,
  `IsTestOnly`, `IsActive`, `SecretVersion` + `SecretCreatedAtUtc` (M126).
  The derived HMAC secret itself is never stored.
- `WebhookDelivery` — one row per (subscription, `EventId`): stable `EventId`
  (never regenerated), `ResourceRef`, `PayloadJson`, `Status`,
  `AttemptCount`, `NextAttemptUtc`, `LastError`.
- `WebhookDeliveryAttempt` — append-only history: `AttemptNumber`, `Outcome`,
  `HttpStatus`, `DurationMs`, `FailureCategory`, `Error` (truncated, never a
  payload/secret), `RowVersion`.
- `IntegrationActivity` — redacted diagnostics: `PartnerId?`, `CredentialId?`,
  `Kind`, `Endpoint` (route template, ≤200), `Outcome`, `HttpStatus`,
  `ErrorCategory`, `CorrelationId`. Never secrets/headers/payloads.
- `PartnerCallbackLog` — inbound `shipment-tracking` receipts with
  `IdempotencyKey` + `ValidationResult`; duplicates return the stored action.

## Statuses and transitions

- Partner: `Draft → PendingReview → Approved`, plus `Suspended`/`Revoked`.
  Registration always lands in `PendingReview` with empty scopes; `DecideAsync`
  grants scopes only on `Approved` (≥1 scope required).
- Delivery: `Pending → Processing → Delivered | DeliveredSimulated | Failed`,
  `Failed → … (≤8 attempts) → DeadLetter`. `Processing` is the worker claim;
  `Delivered/DeliveredSimulated/DeadLetter` are terminal (`IsTerminal`).
- Attempts: outcomes `Delivered/Failed/Simulated`; rows are never mutated.
- Subscription secret: `SecretVersion` bumps on `RotateSecretAsync`; the old
  secret stops verifying immediately. Credential `RotateAsync` is atomic:
  new key issued + old revoked in one unit of work.

## Invariants

Hash-only storage, one-time reveal (raw key/secret returned exactly once),
constant-time hash compare, SSRF-validated callbacks, blind-404 isolation,
`MaxAttempts=8` with `5·2^attempt` backoff capped at 30 min.

## Explicitly NOT added

No order domain (`partner.orders.*` scopes stay reserved — see
`PartnerWebhookSigningTests.Orders_Scopes_Remain_Reserved_Without_Endpoints`);
no parallel identity/OAuth (API keys are the M2M mechanism, see
`OAUTH-STATUS.md`); callbacks never transition shipment status.

# Delivery History

## `WebhookDelivery` fields (`PartnerEcosystem.cs:153`)

`DeliveryId`, `OrgId`, `SubscriptionId`, `PartnerId`, stable `EventId`,
`EventType`, `SchemaVersion`, `ResourceRef`, `PayloadJson`, `Status`
(`Pending|Processing|DeliveredSimulated|Delivered|Failed|DeadLetter`),
`AttemptCount`, `NextAttemptUtc`, `LastError` (truncated to 500 chars),
`CreatedAtUtc`, `UpdatedAtUtc`, `RowVersion`.

## `WebhookDeliveryAttempt` rows (append-only)

`AttemptId`, `DeliveryId`, `OrgId`, `AttemptNumber`, `Outcome`
(`Delivered|Failed|Simulated`), `HttpStatus`, `DurationMs`,
`FailureCategory` (machine-readable, never a secret), `Error`,
`StartedAtUtc`, `FinishedAtUtc`. Attempts are never mutated — redelivery
appends or (when already terminal) adds nothing
(`ProcessDue_..._Idempotent_Redelivery` assertions).

## Endpoints (internal, `perm:partners.read` or `perm:webhooks.manage`)

- `GET /api/v1/orgs/{orgId}/partners/subscriptions/{subId}/deliveries` —
  list, server cap **50** (`ListForSubscriptionAsync`).
- `GET /api/v1/orgs/{orgId}/partners/deliveries/{deliveryId}` —
  `GetDetailAsync`: current state + attempt timeline (attempts cap **100**).
  Summary: "Response never contains payloads or secrets."
- `POST .../deliveries/{id}/replay` — manual replay (`perm:webhooks.manage`).
- `POST .../deliveries/process` — manual due processing, cap 100.
- `GET .../partners/activity?cap=` — redacted diagnostics, cap ≤ 100
  (service clamps 1–500).

## UI

`frontend/src/pages/Partners.tsx` — `deliveries` tab (attempt timeline +
replay), `activity` tab (redacted log), `developer` tab (quickstart).
One-time secrets render via `SecretReveal` and are kept in component state
only, never refetched.

## Retention

`IntegrationActivityService.PruneAsync(retention, cap)` deletes rows older
than the cutoff (worker pass: `ActivityRetentionDays` 90, cap 5000 in
`WebhookDeliveryWorker`). Delivery/attempt rows are operational history and
are preserved; only the redacted activity log is pruned.

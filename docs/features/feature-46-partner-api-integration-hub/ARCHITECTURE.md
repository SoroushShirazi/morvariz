# Feature 46 — Architecture

Layering follows the repo's Domain → Application → Infrastructure → Api cut.
Partner code adds no new cross-cutting framework; it reuses `IUnitOfWork`,
`IClock`, `IAuditWriter`, and membership auth.

## Layers

- **Domain** (`src/DentalLab.Domain/Integration/PartnerEcosystem.cs`,
  `IntegrationActivity.cs`): pure entities + policy constants. No I/O, no HTTP,
  no secrets logic beyond shape (hash-only credentials, secret version ints).
- **Application** (`src/DentalLab.Application/Integration/`): `PartnerService`,
  `PartnerCredentialService`, `SubscriptionService`, `DeliveryService`,
  `CallbackService`, `PartnerAuth`, `WebhookSigner`,
  `IntegrationActivityService`, `PartnerWebhookOptions`, `PartnerApiService`.
  All org-pinned; cross-org access returns blind 404.
- **Infrastructure** (`src/DentalLab.Infrastructure/Integration/Dispatch/`):
  `HttpWebhookDispatcher`, `WebhookDeliveryWorker`. Stores live under
  `Infrastructure/Persistence`; options bound in `DependencyInjection.cs:270`.
- **Api** (`src/DentalLab.Api/Endpoints/PartnerEndpoints.cs`): internal
  management (`MapPartners`, `perm:partners.*` / `webhooks.manage`) plus
  versioned external surface (`MapPartnerV1`, `/api/v1/partner/v1`,
  `X-Api-Key`, per-route scope, `RequireRateLimiting(Partner)`).

## Seams (ports)

- `IWebhookDispatcher` — outbound transport. Test-only subscriptions never
  reach it; they take the simulated fast path in `DeliveryService`.
- `IWebhookSigner` (`WebhookSigner`) — HMAC-SHA256 over
  `{timestamp}.{eventId}.{sha256(payload)}`, constant-time verify.
- Stores — `IPartnerStore`, `IPartnerCredentialStore`,
  `IWebhookSubscriptionStore`, `IWebhookDeliveryStore`,
  `IWebhookDeliveryAttemptStore`, `IPartnerCallbackStore`,
  `IIntegrationActivityStore`. Application depends on ports only.

## Worker design

`WebhookDeliveryWorker` is a `BackgroundService`, **disabled by default**
(`WorkerEnabled=false`). When enabled: 20s startup delay, poll interval
`IntervalSeconds` clamped to 30–3600s with jitter, batch cap 100 via
`ProcessDueGlobalAsync`, claim-per-row through `Processing` + `RowVersion`
so concurrent workers cannot double-process. Each pass also prunes
`IntegrationActivity` older than `ActivityRetentionDays` (cap 5000).

## Entitlement gate

`DeliveryService.FanOutAsync` evaluates `api.access` per org first; orgs
without it fan out nothing. Covered by
`PartnerWebhookDeliveryTests.FanOut_Skips_Orgs_Without_ApiAccess_Entitlement`.
No quota duplication (Feature 45 owns quotas).

## No duplicate systems

- No second audit: `IAuditWriter` reused for lifecycle events; activity log
  is operational diagnostics only (Feature 47 boundary).
- No parallel identity: member JWT/membership unchanged (Feature 48).
- No duplicate scheduler/diagnostics platform (Features 49/50).
- Feature 42–44 boundaries: read-only aggregates, org/branch scope kept,
  no second reporting engine (see TRACEABILITY.md).

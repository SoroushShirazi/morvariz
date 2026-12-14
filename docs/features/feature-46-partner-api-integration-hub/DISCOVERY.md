# Feature 46 — DISCOVERY (Partner API & Integration Hub)

Authoritative source: `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md`
§Feature 46 (line 1625, Status: Mostly Implemented 74.0) + backlog acceptance
(reporting-adjacent P1-08 does not cover 46; §H remaining work is the scope).
Canonical 14 components (§1 of the master prompt): versioned API, API keys, OAuth
(conditional), partner registry, access scopes, webhooks, webhook retry, delivery
history, rate limiting, API documentation, developer experience, integration logs,
credential rotation, partner isolation.

## Existing implementation (reused, not duplicated)

| Area | Location | State |
|---|---|---|
| Domain | `Domain/Integration/PartnerEcosystem.cs` | `PartnerApplication` (Draft/PendingReview/Approved/Suspended/Revoked), `PartnerCredential` (hash-only), 7 scopes (no admin scope), 5 v1 events (`SchemaVersion=v1`), `WebhookSubscription`, `DeliveryStatus` (Pending/DeliveredSimulated/Failed/DeadLetter), `WebhookDelivery` (stable `EventId`), `PartnerCallbackLog` |
| Domain | `Domain/Integration/ExternalSystem.cs` | Connector registry (FileBased/TestAdapter), exchange packages, jobs (Queued/Running/Succeeded/Failed/Cancelled/Unknown-reserved) |
| Auth | `Application/Integration/PartnerAuth.cs` | `X-Api-Key: dlp_` + 32 random bytes, SHA-256 hash + 12-char prefix, constant-time compare; SSRF validator (blocks loopback/private/metadata; live requires https+default port+public DNS); backoff `5·2^attempt` cap 30min |
| Partner API | `Application/Integration/PartnerApiService.cs` | Read-only v1 DTOs (clinics/cases/handoffs/shipments/catalog/invoices), per-call scope + `api.access` entitlement gate |
| Lifecycle | `Application/Integration/PartnerService.cs` | Register (PendingReview) → Decide (Approved/Suspended/Revoked); issue (approved only, raw key once); revoke (idempotent, blind-404); audit |
| Webhooks | `Application/Integration/SubscriptionService.cs` | Subscribe (SSRF-validated), enable/disable, fan-out idempotent per (org,subscription,eventId), `MaxAttempts=8`, `MarkFailedAsync`, `ReplayAsync` (same EventId), inbound tracking callback (idempotent, never transitions status) |
| Endpoints | `Api/Endpoints/PartnerEndpoints.cs` | Internal mgmt (`perm:partners.*`, `webhooks.manage`, org-pinned 403) + `MapPartnerV1` (`/api/v1/partner/v1`, `RequireRateLimiting(Partner)`, per-route scope) |
| Rate limiting | `Api/RateLimiting/RateLimiting.cs` | Fixed-window 300/min per credential-prefix (IP fallback), 429 + `Retry-After: 60` problem+json |
| Connectors/exchange | `Application/Integration/{IntegrationService,ExchangeService,IntegrationJobService,Connectors/*}` | Registry, packages, jobs, retry; TestAdapter loopback |
| Frontend | `pages/Partners.tsx` (registry, credentials w/ one-time reveal, subscriptions, deliveries, contracts tab, simulated notes), `pages/Integrations.tsx` (connectors, packages, jobs, monitor) | Real API, simulated labels |
| Tests | `PartnerPlatformTests` (8), `PartnerContractTests` (5, in UnitTests), `partner.spec.ts`, `integration.spec.ts`, `ManufacturingIntegrationTests` (ApiFactory), `ApiContractTests` (ApiFactory) | Green baseline: full suite 811/811 (Release) |
| OpenAPI | `Program.cs:333 AddOpenApi`, `:382 MapOpenApi` in Development only | No Scalar/Redoc; no production docs |

## Verified gaps (code, not assumption)

1. **Outbound delivery simulated**: `ProcessDueAsync` only writes `DeliveredSimulated`; no `HttpClient` anywhere (`SubscriptionService.cs:174-200`). No HMAC signing, no worker (`ProcessDueAsync` only via manual endpoint; no `AddHostedService` for deliveries).
2. **No retry worker/scheduler**: backoff math exists but nothing runs it automatically.
3. **No delivery attempt history**: only counters (`AttemptCount`, `LastError`) — no per-attempt rows.
4. **No credential rotation**: issue + revoke exist, but no atomic rotate; `LastUsedAtUtc` never written.
5. **Rate limiting is one policy**: 300/min credential-prefix fixed window, in-memory (per-instance), no per-endpoint/per-plan tiers, no usage headers.
6. **Docs**: dev-only OpenAPI JSON, no human portal, no signature examples, no troubleshooting guide.
7. **No integration activity log**: operational diagnostics live only in delivery rows + audit; no redacted request log with search.
8. **Dead scopes**: `OrdersSubmit`/`OrdersRead` catalogued but no endpoint consumes them (no order API in domain); `GetHandoffAsync` requires both `handoffs.read` + `cases.read` (documented, unchanged).
9. **OAuth absent**: no OAuth/OIDC client code for partners; only user JWT bearer + opaque refresh rotation (`AuthService`, `AuthCookies`). Member-to-machine API keys are the supported M2M mechanism.
10. **Test-only vs live**: validator distinguishes them; live requires public-DNS https. Existing tests/E2E use test-only + manual process.

## Reuse decisions

- Keep: domain entities, stores, validators, rate-limit policy, SSRF validator, entitlement gate, audit writer, `IUnitOfWork`/`IClock`, design system, i18n pattern (`saasBillingStrings.ts` merge precedent), E2E helpers.
- Extend (no duplicates): `DeliveryStatus` (+`Delivered`, `Processing`), `WebhookSubscription` (+secret hash/version), `DeliveryService` (real dispatch path), `PartnerCredentialService` (+rotate/touch), new `WebhookDeliveryAttempt` + `IntegrationActivity` tables, new `WebhookDeliveryWorker`, new `IWebhookDispatcher` (+Http impl + options), OpenAPI descriptions on existing routes, developer/activity UI tabs.
- New migration M126 (additive only). No historical migration touched. Test DBs only.

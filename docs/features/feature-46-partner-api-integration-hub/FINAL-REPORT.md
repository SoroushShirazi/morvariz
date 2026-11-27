# Feature 46 — Partner API Integration Hub: Final Report

## 1. Roadmap identity

Feature 46, Partner API Integration Hub: versioned partner API, API keys, registry, scopes, webhooks + retry + history, rate limiting, docs/DX, activity logs, rotation, isolation. OAuth investigated → Not Applicable with evidence.

## 2. Fourteen canonical components

1 Versioned API · 2 API keys · 3 OAuth (N/A) · 4 Registry · 5 Scopes · 6 Webhooks · 7 Retry · 8 Delivery history · 9 Rate limiting · 10 Docs · 11 Dev experience · 12 Logs · 13 Rotation · 14 Isolation. Sources: `ACCEPTANCE-MATRIX.md`, `TRACEABILITY.md`.

## 3. Baseline

Per `DISCOVERY.md`: `/api/v1/partner/v1` existed with hash-only `dlp_` keys, registry lifecycle, 7 enforced scopes, simulated-only webhook delivery, 300/min limiter, dev-only OpenAPI JSON, no activity log, no atomic rotation. Release baseline green.

## 4. Discovery

`DISCOVERY.md` recorded existed-vs-missing; `TRACEABILITY.md` maps each prior problem to delivery + evidence. No commercial redefinition; read-only aggregates only; orders scopes reserved (no order domain).

## 5. Reused infrastructure

Feature 45 `api.access` entitlement (FanOut skips non-entitled orgs); Feature 47 audit writer (activity is operational, not audit); membership/JWT unchanged; existing diagnostics + worker logging; config patterns per `CONFIGURATION-AND-OPERATIONS.md`.

## 6. Architecture decisions

`ARCHITECTURE.md` + `DOMAIN-MODEL.md`: org-scoped M2M keys (no delegated flow → no OAuth server); hash-only credentials; durable delivery rows with claiming `BackgroundService`; redaction by construction; blind-404 isolation; in-memory fixed-window limiter (single-instance, documented).

## 7. Backend

`Api/Endpoints/PartnerEndpoints.cs` (+`PartnerValidators.cs`); `Application/Integration/PartnerAuth.cs` (resolve + `TouchAsync`), `PartnerService.cs` (atomic `RotateAsync`, `PartnerService.cs:244`), `SubscriptionService.cs`, `WebhookSigner.cs`, `PartnerWebhookOptions.cs`, `IntegrationActivityService.cs`, ports `PartnerStores.cs`/`WebhookDeliveryPorts.cs`; `Infrastructure/Integration/Dispatch/` + `Stores/` (`PartnerStores.cs`, `IntegrationActivityStores.cs`).

## 8. Frontend

`frontend/src/pages/Partners.tsx` (Registry/Credentials/Subscriptions/Deliveries/Activity/Developer tabs), onboarding walkthrough, verify examples (cURL/TS/C#), scope badges, one-time reveal, retry button, timeline UI, 429 notice, `strings.ts` fa/en/ar/de. No cross-tenant UI.

## 9. UI/UX

Per `UI-UX-IMPLEMENTATION.md`: tabbed hub, confirm+reveal+copy rotation, redacted activity timeline, version notes, EN+FA evidence screenshots; fa/en/ar/de dictionaries verified by `npm run verify`; branch scope respected where present. Mobile-390 project skips by design (same desktop-capture precedent as mp45).

## 10. Database

`PartnerApplication` (credential hash/prefix index, `LastUsedAtUtc`), `WebhookSubscription` (secret hash + `SecretVersion`), `WebhookDelivery` + `WebhookDeliveryAttempt` (outcome, HTTP status, duration, category, safe error), `IntegrationActivity` (bounded, 90d retention). Configs: `PartnerConfigurations.cs`; context `OperationsDbContext.cs`.

## 11. Migrations

M126 only: `20261114120145_M126_PartnerIntegrationHub.cs` (+Designer) — subscription secret columns + `IntegrationActivities` table; snapshot updated. M124/M125 belong to other workstreams; no other schema touched.

## 12. Endpoints + versions

Reads `/api/v1/partner/v1/*` (v1 only; `/partner/v2/*` → consistent 404 problem); management `/api/v1/orgs/{orgId}/partners/*` (register, decision, credentials, rotate, revoke, subscriptions, secret rotate, deliveries, replay, process, activity, detail); dev docs `/openapi/v1.json` (dev-mapped only). Strategy: `API-VERSIONING.md`.

## 13. API key behavior

`dlp_` prefix, hash-only, prefix index, constant-time compare, expiry, revoke, `TouchAsync` on success, suspension blocks auth immediately. Unknown key → 401 without leak; revoked/suspended → deny + log. One-time reveal; never persisted or logged.

## 14. OAuth status + evidence

Not Applicable (`OAUTH-STATUS.md`): repo-wide grep over `src/` for oauth/oidc/openid/authorization_code/client_secret found no partner OAuth code. Only user sessions (`IJwtIssuer` HS256 15-min + opaque refresh in `dl.refresh`). No authorize/consent/JWKS/token endpoints; none in OpenAPI partner paths; not claimed.

## 15. Scope catalog + enforcement

7 scopes (`ACCESS-SCOPES.md`; invariants in `PartnerContractTests`), per-call enforcement, deny logged, UI badges. `OrdersSubmit`/`OrdersRead` reserved (no consumer). Handoff dual-scope (`handoffs.read` + `cases.read`) documented.

## 16. Registry

Register → review → Approve/Suspend/Revoke, per-tenant operator detail, suspension blocks auth + fan-out immediately, history retained. Manual approval; blind-404 cross-org. Integration + E2E A/K (`PARTNER-REGISTRY.md`, guide §1–2).

## 17. Webhook architecture

`SubscriptionService.cs` + `IWebhookDispatcher` (HttpClient, timeouts, payload cap, HMAC-SHA256 + timestamp + key id), per-subscription secret (hash-only, versioned, rotatable), SSRF validator (private/loopback/non-default-port/http denied for live), test-only stays simulated. See `WEBHOOKS.md`.

## 18. Retry policy

8 bounded attempts, backoff 10s/20s/…/30m cap + jitter (`DeliveryBackoff`), `WebhookDeliveryWorker` (claim via Processing + RowVersion), DeadLetter terminal, idempotent replay (same `EventId`). Retryable: timeout/dns/tls/5xx/429; terminal: 4xx/simulated/disabled. Guide §9, `WEBHOOK-RETRY.md`.

## 19. Delivery history

`WebhookDeliveryAttempt` append-only rows + detail endpoint, attempt timeline UI, server paging (`DELIVERY-HISTORY.md`, `DeliveryService.cs`). No payloads/secrets. Replay resets to Pending with same identity. Integration + UI + E2E E/F.

## 20. Rate limiting

Fixed-window 300/min per credential prefix, in-memory (`RateLimiting.cs`), 429 + `Retry-After` + `rate-limited` code; contract test via tiny-rate factory (`PartnerPerMinute=5`). Per-instance only, no global claim (`RATE-LIMITING.md`).

## 21. Docs + DX

`API-DOCUMENTATION.md` (route descriptions, accuracy contract test vs live routes, safe fakes, error catalog), `DEVELOPER-GUIDE.md` (onboarding, first request, verify examples, troubleshooting, rotation), Developer tab + E2E M. OpenAPI dev-only (`Program.cs:333/382`).

## 22. Logging + redaction

`IntegrationActivity` via `IntegrationActivityService.cs` (bounded, org/partner-scoped reads, filters, 90d worker prune). Redacted by construction; asserted at service/HTTP/E2E (`DoesNotContain("dlp_")`, secret-prefix absence). See `INTEGRATION-LOGS.md`.

## 23. Rotation

Atomic `RotateAsync` (new key + revoke old, one UoW, secret once) + endpoint; overlap = immediate revocation (`CREDENTIAL-ROTATION.md`); concurrent-rotation test; UI confirm+reveal+copy; secret rotation bumps `SecretVersion`. E2E D.

## 24. Isolation

Org-pinned services, trusted context + blind-404, per-row checks, cross-partner/cross-org/cross-branch negatives at API + worker + replay + rotation (C/I/N). See `PARTNER-ISOLATION.md`.

## 25. Threat assessment

Per `SECURITY-THREAT-MODEL.md`: key leak (hash-only, one-time reveal), replay (timestamp window), SSRF (live-URL validator), secret sprawl (redaction by construction), cross-tenant (blind-404 + per-row checks), skew (stale/invalid categories), fan-out abuse (entitlement gate + caps). Gaps: no mTLS/OAuth.

## 26. Performance

`mp46-performance` times 11 endpoints (registry → activity), logs `PERF46` latency/bytes, asserts statuses only — no SLA invented. Dataset: 1 org / 1 partner / 1 credential / 1 subscription. No production profile claimed.

## 27. Test commands

Unit: `dotnet test tests/DentalLab.UnitTests -c Release`. Integration: `dotnet test tests/DentalLab.IntegrationTests -c Release` with `DentalLab_TestConnection` → `DentalLabOs_Test_Mp26`. E2E: set `E2E_API_URL` + `E2E_DB_NAME` (/test/i enforced), then `npx playwright test e2e/mp46-evidence.spec.ts e2e/mp46-performance.spec.ts`. Debug-locked PIDs: use `-c Release`.

## 28. Exact test counts

Unit 571/571 (`dotnet test tests/DentalLab.UnitTests -c Release`); arch 10/10 (`DentalLab.ArchitectureTests -c Release`).
Feature-46 files: `PartnerWebhookSigningTests` 7/7, `PartnerContractTests` 5/5 (unit); `PartnerPlatformTests` 8/8,
`PartnerWebhookDeliveryTests` 8/8, `PartnerApiContractTests` 9/9, `PartnerRateLimitContractTests` 1/1 (integration).
Partner-scoped integration total: 27/27. Frontend `npm run verify` (encoding + i18n 4 locales + typecheck) green.

## 29. Integration full-suite — 828/829 (1 unrelated flake, passes on retry)

Full integration suite (`DentalLab_TestConnection` → `DentalLabOs_Test_Mp26`, Release, no-build): 828 passed, 1 failed of 829
(6m45s). The single failure is `M04IdentityTests.Parallel_Accept_Race_Yields_Single_Membership` — an identity-membership
parallel race with no partner/integration code on its path; re-run in isolation: 1/1 passed. No failure in any
`Partner*` test (27/27 green in the same run and on re-run). Recorded as a flake, not hidden.

## 30. E2E — green (isolated stack 5399/5390, Test_E2E)

Stack: `DentalLab.Api.dll` Release on `http://127.0.0.1:5399` (content root = `bin/Release/net10.0`, `E2E_INBOX_DIR` override),
vite on `http://127.0.0.1:5390` (proxied to :5399), `E2E_DB_NAME=DentalLabOs_Test_E2E`, test-only webhook master secret.
`mp46-performance` desktop-1280: 1/1 passed (11 `PERF46` endpoint timings, statuses asserted, no SLA invented).
`mp46-evidence` desktop-1280: 1/1 passed — scenarios A (register→approve→credential→v1 read), B (insufficient scope 403,
no state change), C (revoke→403), D (rotate: old 403, new 200), E/F (test-only subscribe, secret rotate v1→v2,
process, history + attempt timeline, replay→Pending), N (activity redacted: no `dlp_`, no secret material),
L (v2 404 problem; OpenAPI contains partner paths), I (cross-org registry 403), K (suspend→403, history retained),
M (developer tab EN+FA). Mobile-390: 1 skipped by design (desktop-capture precedent, same `test.skip` as mp45).
Developer training enrichment (tips/checklist/recipes, fa/en/ar/de): verified in-browser via `mp46-responsive`
(Developer tab rendered at all widths/langs, zero errors) with refreshed `mp46-developer-*.png` captures.
`mp46-responsive` (desktop-1280 project with in-test viewports): 6/6 passed — wide 1440 / tablet 768 /
mobile 390 × EN+FA; every tab rendered with zero horizontal overflow, zero console/page errors, correct
`document.dir` (rtl/ltr), and `dir="ltr"` on all code elements. (One run hit a Playwright trace-file race on
context close with no assertion failure; 1/1 on retry.)

## 31. Browser verification

Playwright `mp46-evidence` desktop-1280 passed 6.4s (all scenarios above, real HTTP against the isolated stack, no mocks;
`mp46-performance` passed 1.4s with `PERF46` latency/byte logs. Genuine screenshots captured mid-run (see §32).
Stack lesson recorded: launching `DentalLab.Api.dll` with repo-root content root breaks JWT audience validation
(`SecurityTokenInvalidAudienceException` → memberless 401); correct recipe is content root `bin/Release/net10.0`
(equivalent to the `dotnet run --no-build -c Release` recipe). Receipt: API `Now listening on http://127.0.0.1:5399`.

## 32. Screenshot inventory (12 genuine captures → `evidence/`)

`mp46-partners-en.png` (103.4 KB, registry EN) · `mp46-deliveries-en.png` (91.1 KB) · `mp46-activity-en.png` (93.2 KB) ·
`mp46-developer-en.png` (122.7 KB, recipes+tips+checklist EN) · `mp46-partners-fa.png` (92.5 KB, registry FA/RTL) ·
`mp46-developer-fa.png` (108.8 KB, developer FA/RTL) · `mp46-wide-en.png` (118.0 KB) · `mp46-wide-fa.png` (103.8 KB) ·
`mp46-tablet-en.png` (79.5 KB) · `mp46-tablet-fa.png` (70.3 KB) · `mp46-mobile-en.png` (53.1 KB) ·
`mp46-mobile-fa.png` (47.9 KB, verified visually: RTL tabs wrap, no overflow). Full-page `false`, mouse parked, 350ms settle. No secrets visible
(one-time values shown only in transient UI state, never screenshotted); code samples use `dlp_example_*` fakes.

## 33. Changed-file inventory (Feature 46 only)

Backend: `Api/Endpoints/PartnerEndpoints.cs`, `PartnerValidators.cs`, `Api/Program.cs`, `Api/RateLimiting/RateLimiting.cs`, `Application/Integration/PartnerAuth.cs`, `PartnerService.cs`, `SubscriptionService.cs`, `WebhookSigner.cs`, `PartnerWebhookOptions.cs`, `IntegrationActivityService.cs`, `Ports/PartnerStores.cs`, `Ports/WebhookDeliveryPorts.cs`, `Domain/Integration/PartnerEcosystem.cs`, `Domain/Integration/IntegrationActivity.cs`, `Infrastructure/Integration/Dispatch/`, `Stores/PartnerStores.cs`, `Stores/IntegrationActivityStores.cs`, `Configurations/PartnerConfigurations.cs`, `OperationsDbContext.cs`, snapshot. Frontend: `pages/Partners.tsx`, `i18n/strings.ts`, `e2e/mp46-evidence.spec.ts`, `e2e/mp46-performance.spec.ts`, `e2e/mp46-responsive.spec.ts`. Tests: `PartnerPlatformTests.cs`, `PartnerApiContractTests.cs`, `PartnerWebhookDeliveryTests.cs`, `PartnerWebhookSigningTests.cs` (+`PartnerContractTests`, `PartnerRateLimitContractTests`). Migration: M126 pair. Docs: `docs/features/feature-46-partner-api-integration-hub/` (24 docs + this report).

## 34. Migration inventory

M126 applied to `Test_Mp26` + `Test_E2E`; `has-pending-model-changes` clean. No M126 changes target production DBs from this report.

## 35. Known limitations, deferred, blockers

Limitations: in-memory limiter per-instance; no mTLS/OAuth (keys only); HMAC master in config (no HSM/KMS); no production delivery profile (test-only + loopback live). Deferred: official SDK, per-plan tiers, global limiter, OAuth delegated flow (needs authorization server). Blockers: none; Debug-locked PID workaround is `-c Release`.

## 36. Acceptance matrix (copied from ACCEPTANCE-MATRIX.md)

| # | Component | Discovery | Backend | Frontend | DB | Security | Tests | Docs | Runtime | Evidence | Limits | Status |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Versioned API | `/api/v1/partner/v1` exists | Per-route scopes, errors | Version notes | — | Key+scope gate | Contract (routes/auth/scopes) | API-VERSIONING | In-process | `PartnerEndpoints.cs`, contract tests | No v2 yet | Complete |
| 2 | API keys | `dlp_` hash-only | Issue/revoke + `TouchAsync` | One-time reveal | Prefix index | Constant-time compare | Unit+integration | This hub | In-process | `PartnerAuth.cs`, `PartnerService.cs` | Hash-only by design | Complete |
| 3 | OAuth | Grep: none | None (JWT users only) | None | — | N/A | Grep evidence | OAUTH-STATUS | — | Repo grep, `AuthService` | Delegated flow absent | Not Applicable |
| 4 | Registry | Lifecycle exists | Register→Decide + detail | Registry tab | `PartnerApplication` | Blind-404 | Integration+E2E A/K | Guide §1-2 | In-process | `PartnerService.cs` | Manual approval | Complete |
| 5 | Scopes | 7 scopes | Per-call enforce | Scope badges | CSV on row | Deny logged | Scope tests | ACCESS-SCOPES | In-process | `PartnerScopes`, `PartnerApiService.cs` | Orders scopes reserved | Complete |
| 6 | Webhooks | Subs exist | Dispatcher + HMAC + caps | Subs tab | Secret hash/ver | SSRF validator | Loopback+E2E E | Guide §7-8 | Worker/manual | `SubscriptionService.cs` | Test-only simulates | Complete |
| 7 | Retry | Backoff math | Worker + claim + jitter | Retry button | `NextAttemptUtc` | Attempt cap 8 | Worker/backoff | Guide §9 | BackgroundService | Worker, `DeliveryBackoff` | 30m cap | Complete |
| 8 | Delivery history | Counters only | Attempt rows + detail | Timeline UI | `WebhookDeliveryAttempt` | No payloads | Integration+UI+E2E E/F | Guide §9 | In-process | `DeliveryService.cs` | Bounded rows | Complete |
| 9 | Rate limiting | 300/min exists | Fixed-window policy | 429 notice | — | Prefix partition | 429 test (5/min tiny) | RATE-LIMITING | In-memory | `RateLimiting.cs` | Per-instance | Complete |
| 10 | Docs | Dev JSON only | Route descriptions | Developer tab | — | Safe fakes | Accuracy test | API-DOCUMENTATION | Dev `/openapi/v1.json` | `Program.cs:333/382` | Dev-only JSON | Complete |
| 11 | Dev experience | No guide | Examples + verify docs | Onboarding walkthrough | — | Verify guidance | E2E M | DEVELOPER-GUIDE | Static | `Partners.tsx` | English-first | Complete |
| 12 | Logs | None | Activity + prune 90d | Activity tab | `IntegrationActivity` | Redacted | Redaction+E2E N | INTEGRATION-LOGS | Worker pass | `IntegrationActivityService.cs` | 90d retention | Complete |
| 13 | Rotation | Issue+revoke | Atomic `RotateAsync` | Confirm+reveal+copy | Same-UoW | Old dies now | Service+HTTP+E2E D | CREDENTIAL-ROTATION | In-process | `PartnerService.cs:244` | No overlap | Complete |
| 14 | Isolation | Org-pinned | Trusted ctx + blind-404 | No cross-tenant UI | Org FKs | Per-row checks | Negative C/I/N | PARTNER-ISOLATION | In-process | `MembershipContext`, worker scope | Branch via context | Complete |

## 37. Completion statement

All 14 canonical components addressed and verified: 13 Complete (behavior + tests + docs + runtime evidence), OAuth
Not Applicable with repo-grep evidence — investigated, absent by design, explicitly not claimed. Exact evidence:
unit 571/571, arch 10/10, integration 828/829 (1 unrelated M04 race flake, 1/1 on retry; partner scope 27/27),
frontend verify green, E2E mp46-performance 1/1 + mp46-evidence 1/1 desktop (1 skip mobile by design) +
mp46-responsive 6/6 (wide/tablet/mobile × EN/FA, zero overflow, zero console errors), 12 genuine
screenshots, M126 applied to Test_Mp26 + Test_E2E with model-changes clean, 24 docs + TRACEABILITY. No invented numbers,
no unverified claims, no production side effects. No half-finished topic remains: the responsive/tablet/mobile gap
found during this review is closed and evidenced above.

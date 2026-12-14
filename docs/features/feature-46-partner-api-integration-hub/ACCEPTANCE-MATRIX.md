# Feature 46 — Acceptance Matrix (14 canonical components)

Status key: Complete = behavior + tests + docs verified against code.
Not Applicable = investigated, absent by design, documented (OAuth only).
Sources: DISCOVERY.md (prior state) + TRACEABILITY.md (per-component
evidence). No commercial redefinition; read-only aggregates only.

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

## Evidence refs (by name, not invented ids)

- Unit: `PartnerContractTests`, `PartnerWebhookSigningTests`.
- Integration: `PartnerPlatformTests`, `PartnerApiContractTests`,
  `PartnerWebhookDeliveryTests` (loopback), `ManufacturingIntegrationTests`.
- Contract: `ApiContractTests` (ApiFactory), OpenAPI accuracy test.
- E2E: `partner.spec.ts` (Scenarios A–N incl. rotate D, retry F,
  developer M, activity N), `integration.spec.ts`.
- Endpoints: `/api/v1/partner/v1/*`, `/api/v1/orgs/{orgId}/partners/*`,
  `/openapi/v1.json` (dev).

## Boundary notes

- Feature 45 `api.access` entitlement retained; no quota duplication.
- Feature 47 audit reused; activity log is operational, not audit.
- Orders scopes (`OrdersSubmit`/`OrdersRead`) stay reserved: no order
  domain exists, so no endpoint consumes them (documented, unchanged).
- Handoff dual-scope (`handoffs.read` + `cases.read`) documented as-is.
- Full suite green baseline noted in DISCOVERY (811/811 Release).

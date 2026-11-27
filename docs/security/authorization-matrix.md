# Authorization Matrix — Morvariz API

**Workstream:** W1-3 (authorization correctness and endpoint coverage)
**Branch:** `w1-authz` (base `e502d9d`)
**Verified:** 2026-11-23, against the real host (`WebApplicationFactory<Program>`, `EndpointDataSource`)
**Test:** `tests/DentalLab.IntegrationTests/AuthorizationMatrixTests.cs`
**Allowlist:** `tests/DentalLab.IntegrationTests/AuthorizationMatrixAllowlist.cs`
**Generator:** `tools/authz-matrix.ps1`

## What this document is

A reproducible inventory of every HTTP endpoint the API host maps, the authorization
metadata attached to it, and the permission scope(s) it enforces — plus the reviewed list
of endpoints that are reachable without an ASP.NET Core authorization policy. The inventory
is generated from the running host, not from a source-code grep, so it cannot drift from
what Kestrel actually enforces.

Two facts make this necessary:

1. A `RequireAuthorization(...)` call guarantees only that *some* policy exists. It does not
   guarantee the policy is the correct scope for the resource, that the scope exists in
   `PermissionCatalog`, or that a group-level policy was not forgotten on a new subgroup.
2. The host has **no fallback authorization policy**. An endpoint with no `[Authorize]`
   metadata is anonymous. The allowlist is the only thing standing between a forgotten
   `RequireAuthorization` and a public endpoint, and it is compared for exact set equality.

## Enforcement model (as verified)

```
JWT bearer  →  MembershipScopeMiddleware  →  UseAuthorization  →  endpoint
```

* `AddJwtBearer` validates issuer/audience/lifetime/signature from configuration; there is no
  fallback signing key (`Program.cs:83-103`).
* `MembershipScopeMiddleware` resolves a fresh membership row, organization status, token
  version, permissions and portal clinic scope on every request, opens the tenant scope, and
  stores `MembershipContext` (`Middleware/MembershipScopeMiddleware.cs:27-89`). Memberless
  tokens (authenticated, no membership yet) are rejected everywhere except endpoints marked
  `AllowMemberless`; today that is exactly `POST /api/v1/orgs` (`Authorization/AllowMemberlessAttribute.cs`,
  `Endpoints/GovernanceEndpoints.cs:24-35`, asserted by `Memberless_Endpoints_Still_Require_Authentication`).
* `PermissionPolicyProvider` turns `perm:{scope}` into an authenticated-user policy with a
  `PermissionRequirement` (`Authorization/PermissionAuthorization.cs:39-58`); `PermissionHandler`
  succeeds only when `MembershipContext.Has(scope)` (`:19-37`). Organization owners bypass the
  handler by design (`:23-31`), so every owner-reachable platform route also has a service-layer
  operator gate (`Application/Saas/SaasPlatformAccess.cs`, `Application/Delivery/DeliveryLifecycle.cs:439-512`).
* `ProblemAuthResultHandler` renders 401/403 as problem+json (`:61-78`), so HTTP status is a
  reliable signal in the tests.

## How to regenerate

```powershell
# one-time environment (only if the database does not exist yet)
powershell -NoProfile -File scripts/ensure-database.ps1 -Database Morvariz_W1_3_Authz
$env:ConnectionStrings__Default = 'Server=localhost;Database=Morvariz_W1_3_Authz;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True'
dotnet run --project src/DentalLab.Api -- --migrate

# regenerate matrix artifacts + splice the block below
./tools/authz-matrix.ps1

# CI: fail if the committed document is stale (no write)
./tools/authz-matrix.ps1 -CheckOnly
```

The script builds `DentalLab.IntegrationTests`, runs only
`AuthorizationMatrixTests.GenerateMatrixArtifacts`, writes
`artifacts/authz/authorization-matrix.{csv,md}` (gitignored) and replaces the region between
the `BEGIN/END GENERATED MATRIX` markers in this file. The findings below the markers are
hand-written and preserved.

## Findings

No P0/P1 authorization bypass was found: every endpoint is either policy-protected or on the
reviewed public list, every referenced policy resolves to a real catalog scope, no endpoint
combines `AllowAnonymous` with a policy, and no route is duplicated. The gaps below are
least-privilege and structural issues that the matrix now makes visible.

| ID | Severity | Finding | Evidence | Impact |
|---|---|---|---|---|
| F1 | **P2** | Governance record registers (risks, changes, controls, incidents, privacy inventory, retention policies, data requests, reviews, evidence, regulatory sources, scope) are gated on `users.read` / `users.manage`, not on the compliance scopes that exist in the catalog (`audit.read`, `retention.manage`, `organization.manage`). | `src/DentalLab.Api/Endpoints/GovernanceRecordsEndpoints.cs:42,64,89,124,158,182,216,239,261,285,308`; `src/DentalLab.Application/Identity/OrganizationService.cs:35` (`MemberPermissions = ["users.read","notifications.read"]`); `src/DentalLab.Application/Identity/PermissionCatalog.cs:44-46`. The Governance nav is gated the same way in `frontend/src/components/layout.tsx:427`, so this is a consistent product choice rather than a forgotten attribute. | Every ordinary Member (all staff) can read the org's risk register, incident log, privacy inventory, retention policy and GDPR-style data requests, while the audit log itself correctly requires `audit.read`. All reads are tenant-scoped, so this is intra-tenant over-exposure. Recommend deciding explicitly: compliance reads on `audit.read`, retention writes on `retention.manage`. |
| F2 | **P2** | Partner API v1 authenticates outside ASP.NET Core authorization. The group carries only rate limiting; each handler calls `PartnerAuth` inline and every partner endpoint is therefore "custom authentication" in the matrix. | `src/DentalLab.Api/Endpoints/PartnerEndpoints.cs:243-245` (group: `MapGroup(...).RequireRateLimiting(...)`, no `RequireAuthorization`), `:246-274` (inline `Partner()` helper), `:346-364` (callback repeats the inline check). | Correct today (anonymous callers get 401, proven by `Custom_Authentication_Endpoints_Reject_Anonymous_Callers`), but a new route added to `/api/v1/partner/v1` without the inline helper is anonymous. The matrix deliberately lists these as custom-auth so they cannot hide in the public allowlist; the structural fix is an `AuthenticationHandler` + policy so the framework gate applies. |
| F3 | **P3** | 19 public endpoints are implicitly anonymous (no `AllowAnonymous` metadata, no policy). The 13 sign-in/registration endpoints are the important ones: their public intent exists only in this allowlist. | `src/DentalLab.Api/Endpoints/AuthEndpoints.cs:24` (group maps without `RequireAuthorization`; only `otp/link` and `change-password` add it), `InfoEndpoints.cs:15`, `Program.cs:405,418-425`, `GovernanceEndpoints.cs:497-509`, `DeliveryEndpoints.cs:27-50`. | Safe today because the host has no fallback policy. Any future `FallbackPolicy` would lock every user out of sign-in. The implicit set is frozen in `AuthorizationMatrixAllowlist.cs` so a silent addition fails the suite; the recommended hardening is to add `.AllowAnonymous()` to those 19 endpoints. |
| F4 | **P3** | Delivery status is a public capability URL: anyone holding a message GUID can read channel, template key, state, attempts, provider, failure code and timestamps. | `src/DentalLab.Api/Endpoints/DeliveryEndpoints.cs:3` (documented trust boundary), `:27-50` (anonymous GET, no PII). | GUIDs are unguessable and no recipient/content is returned; acceptable for provider receipts. Consider signed, short-TTL links or moving status behind the tenant session if the URL can leak via logs/Referer. |
| F5 | **P3** | 28 `PermissionCatalog` scopes are referenced nowhere in the codebase (no endpoint policy, no service check, no role seed, and no `frontend/src` reference), yet `RoleService` will happily grant them. | `src/DentalLab.Application/Identity/PermissionCatalog.cs:11-49`; exact list in the generated section below; `RoleService.CreateAsync/SetPermissionsAsync` accept any catalog member (`RoleService.cs:40,61`). | Catalog entries that enforce nothing create false confidence in the permission model and make `perm:` coverage look broader than it is. Remove them or wire them. |
| F6 | **P3** | `users.suspend` and `users.export` are seeded into the Administrator role but never enforced; suspend actually requires `users.manage`. | `src/DentalLab.Application/Identity/OrganizationService.cs:24`; `src/DentalLab.Api/Endpoints/GovernanceEndpoints.cs:212-244` (`users.manage` on suspend/remove/reactivate); generated dead-scope list includes both. | An administrator appears to hold suspension/export authority that no code checks. Either wire the scopes or drop them from the role seed. |
| F7 | **P3** | Any Member can read any colleague's academy records (assessments, enrollments, equipment authorizations, acknowledgments) and the full effective-permission/capability view, because all of these are gated on `users.read` — the same scope every Member holds. | `src/DentalLab.Api/Endpoints/WorkforceEndpoints.cs:139-147,175-183,210-218,267-276`; `src/DentalLab.Application/Workforce/AssessmentAuthService.cs:45-52,204-211,308-315,546`; `src/DentalLab.Api/Endpoints/GovernanceEndpoints.cs:313-334`. | HR-flavoured personal data and the authorization model are visible to all staff (tenant-scoped). This may be intended for a small lab; if not, add `users.manage` to assessment/authorization reads and split effective-permissions behind `roles.manage`. |
| F8 | **Info** | 31 endpoints are authenticated-only (no route permission). Each class was verified to be self-service or to filter per-section inside the service. | List in the generated section; verified gates: `HomeLayoutService.CheckAccessAsync` (`HomeLayoutService.cs:170-186`), `EnterpriseService.GetOverviewAsync` (`EnterpriseService.cs:129-316`), `ExceptionService.ListAsync` (`ExceptionService.cs:42-233`), `ExecutiveService.GetAsync` (`ExecutiveService.cs:32-89`), `WorkflowIntelligenceService` (`WorkflowIntelligenceService.cs:194-253`), `QualityPatternService.GetReportAsync` (`QualityPatternService.cs:31-34`). | No unscoped data exposure found. Risk: a route added to one of these groups inherits authentication only; the matrix will not distinguish it from an intentional self-service route. Reviewed case by case below. |
| F9 | **Info** | `perm:platform.admin` is owner-bypassable at the policy layer, so the policy alone admits any organization owner. | `src/DentalLab.Api/Authorization/PermissionAuthorization.cs:23-31`; `src/DentalLab.Application/Saas/SaasPlatformAccess.cs:18-34`; `src/DentalLab.Application/Delivery/DeliveryLifecycle.cs:439-512`. | All 18 platform routes are additionally gated by the operator check in the service (verified by code; the 403 test proves a non-owner member is denied, not the owner path). Keep the comment in `PermissionAuthorization.cs` truthful if this changes. |

### Permission-scope review notes (not findings)

* **109 of 140 catalog scopes are enforced by at least one endpoint policy.** No policy string
  is unknown, misspelled, or dead: `Every_Policy_Is_A_Known_Permission_From_The_Catalog` passes
  for all 109 distinct policies across 935 method-route pairs.
* **Cross-module scopes are mostly deliberate workflow reuse**: cases use `tasks.*` for task
  queues, supply uses `procurement.*`, analytics uses `reports.view`, documents use
  `assets.*`/`knowledge.*`, equipment intelligence uses `equipment.*`/`downtime.*`/`maintenance.*`.
* **Global search** is gated on `cases.read` but filters each entity by its own scope inside
  `GlobalSearchService.SearchAsync` (`src/DentalLab.Application/Search/GlobalSearchService.cs:35-58`),
  so a cases-only caller receives no clinic or roster rows.
* **Leave** reads are intentionally reachable by Members (asserted by the pre-existing
  `NewEndpointsSecurityTests.Least_Privilege_Member_Reaches_Own_Rows_But_No_Gated_Routes`).
* **Academy** and **Governance** reuse `users.read` consistently on both API and navigation, so
  they are classified as scope-design findings (F1/F7), not accidental omissions.

### Verified service-layer gates for authenticated-only routes

| Route class | Gate |
|---|---|
| `GET/PUT /api/v1/memberships/{id}/home`, `GET/PUT /api/v1/orgs/{orgId}/members/{membershipId}/role-context`, `GET .../roles` | Self or `users.manage` (`HomeLayoutService.CheckAccessAsync`); cross-member requests return 403 — asserted by `Token_With_A_Different_Permission_Is_Forbidden_On_Sampled_Endpoints`. |
| `GET /api/v1/orgs/{orgId}/enterprise/overview` | Sections filtered by `cases.read`, `tasks.read`, `quality.read`, `inventory.read`, `finance.read`, `shipping.read`, `procurement.request`, `equipment.read`, `crm.read`, `knowledge.read`, `users.read`; unavailable sections are returned as `Unavailable`, never data. |
| `GET /api/v1/orgs/{orgId}/analytics/executive` | Same per-section model (`cases.read + tasks.read`, `quality.read`, `inventory.read`, `finance.read`). |
| `GET /api/v1/orgs/{orgId}/exceptions` | Categories filtered by `cases.read`, `tasks.read`, `quality.read`, `inventory.read`, `finance.read`, `shipping.read`. |
| `GET/POST /api/v1/orgs/{orgId}/workflow-intelligence/*` | Workflow keys filtered by `tasks.read`, `cases.read`, `quality.read`, `equipment.read`; review requires at least one. |
| `GET /api/v1/orgs/{orgId}/quality-intelligence/metrics` | `quality.read` inside the service. |
| `/api/v1/me/*`, `/api/v1/workbench/*`, leave submit/cancel, change-password, OTP link | Self-service by construction (user id from validated token); no tenant data selected by caller-supplied id. |
| `POST /api/v1/customer-accounts/{id}/lifecycle` | `crm.write` inside `CustomerAccountService.TransitionAsync`. |
| `GET /api/v1/orgs/{orgId}` and `/branches` | Org shell data needed by every member; path org must equal the membership org. |

## Anonymous endpoint summary

Public surface = 19 implicitly anonymous (no `AllowAnonymous`, no policy) + 3 explicitly
anonymous + 9 custom-authentication (partner API key / billing HMAC) = 31 endpoints.
The exact list, with a one-line justification per entry, is in the generated section and in
`AuthorizationMatrixAllowlist.cs`. Nothing else is reachable without authentication.

## What this matrix does not prove

* **Cross-tenant object checks** for all 935 endpoints. The tests prove the 21 sampled routes
  plus the existing suites' coverage; a path `orgId` that disagrees with the token is rejected
  by handler guards, not by the framework.
* **Partner API scope enforcement** inside handlers: the matrix proves anonymous rejection,
  not that every credential scope gate is correct.
* **Production surface parity.** `MapOpenApi` and the two `/api/v1/dev/*` endpoints exist only
  in Development; production has 3 fewer endpoints than the inventory below.
* **Malformed-request behavior.** ASP.NET Core rejects a JSON body on a multipart endpoint
  with 415 before authorization runs (observed and handled in
  `No_Endpoint_Returns_Success_Without_Authentication_Outside_The_Allowlist`); real multipart
  callers still receive 401. This is framework behavior, not an endpoint bypass.
* **Owner reachability.** The policy layer deliberately lets owners through; service gates are
  reviewed by code reading and sampled, not exhaustively tested with an owner token.

<!-- BEGIN GENERATED MATRIX -->
_Generated by the authz-matrix tool from the live EndpointDataSource; do not edit by hand._

## Counts

| Measure | Count |
|---|---|
| Endpoints (method x route) | 935 |
| Protected by ASP.NET Core authorization | 904 |
| Authenticated-only (no permission scope) | 31 |
| Permission-scoped | 873 |
| No authorization metadata | 31 |
| Explicitly anonymous (AllowAnonymous) | 3 |
| Implicitly anonymous (public by omission) | 19 |
| Custom authentication (partner key / webhook HMAC) | 9 |
| Distinct permission scopes enforced | 109 |
| Distinct policies enforced | 109 |
| Catalog scopes never referenced by an endpoint | 31 |

## Allowlisted anonymous surface

| Method | Route | Module | Posture | Justification |
|---|---|---|---|---|
| GET | `/api/v1/auth/csrf` | Auth | ImplicitAnonymous | Mints the antiforgery pair required by cookie-authenticated mutations; the token is not a session credential. |
| POST | `/api/v1/auth/email-otp/request` | Auth | ImplicitAnonymous | Signs an existing user in by email OTP; the delivered one-time code is the credential. |
| POST | `/api/v1/auth/email-otp/verify` | Auth | ImplicitAnonymous | Verifies the email OTP and issues a session; existing accounts only, generic failures. |
| POST | `/api/v1/auth/email/confirm` | Auth | ImplicitAnonymous | Consumes a single-use email-confirmation token; the token is the credential. |
| POST | `/api/v1/auth/email/request-confirm` | Auth | ImplicitAnonymous | Resends the email-confirmation link from the signed-out confirmation screen; no enumeration. |
| POST | `/api/v1/auth/login` | Auth | ImplicitAnonymous | Credential exchange is the entry point of the session; failures are generic and rate-limited. |
| POST | `/api/v1/auth/logout` | Auth | ImplicitAnonymous | Idempotent session teardown; only revokes the refresh token presented in the HttpOnly cookie. |
| POST | `/api/v1/auth/otp/request` | Auth | ImplicitAnonymous | Signs a user in by SMS OTP; the delivered one-time code is the credential. |
| POST | `/api/v1/auth/otp/verify` | Auth | ImplicitAnonymous | Verifies the SMS OTP and issues a session; generic failures, rate-limited. |
| POST | `/api/v1/auth/password-reset/confirm` | Auth | ImplicitAnonymous | Consumes a single-use reset token sent to the account email; the token is the credential. |
| POST | `/api/v1/auth/password-reset/request` | Auth | ImplicitAnonymous | Forgot-password entry point for signed-out users; always 200, no account enumeration. |
| POST | `/api/v1/auth/refresh` | Auth | ImplicitAnonymous | Rotates the HttpOnly refresh cookie; possession of the cookie is the credential, reuse revokes the family. |
| POST | `/api/v1/auth/register` | Auth | ImplicitAnonymous | Account creation must work before any account exists; guarded by validation, rate limiting and mandatory email confirmation. |
| POST | `/api/v1/saas/billing/webhook` | Billing | CustomAuthentication | Billing provider webhook; the handler verifies the HMAC signature against Saas:Billing:WebhookSecret; anonymous without a signature (422), never state-changing. |
| GET | `/api/v1/deliveries/{messageId:guid}` | Deliveries | ImplicitAnonymous | Capability URL for a delivery receipt: the unguessable message GUID is the credential; the payload carries channel/template/state only, no recipient or content (design documented in DeliveryEndpoints.cs). |
| POST | `/api/v1/deliveries/webhooks/{provider}` | Delivery | ExplicitAnonymous | Delivery provider receipt; the HMAC signature over the raw body is verified before any state changes (replay window enforced). |
| GET | `/api/v1/dev/confirmation/{userId:guid}` | DevTools | ExplicitAnonymous | Development-only: reads a local dev-inbox confirmation token so the browser signup journey can finish without an email provider. |
| GET | `/api/v1/dev/inbox` | DevTools | ExplicitAnonymous | Development-only: reports the local token inbox path; group is mapped only in Development with DevTools enabled. |
| GET | `/openapi/{documentName}.json` | DevTools | ImplicitAnonymous | Development-only OpenAPI document generated by MapOpenApi; the host maps it exclusively inside app.Environment.IsDevelopment(). |
| * | `/health/live` | Health | ImplicitAnonymous | Liveness probe consumed by the host supervisor before any credential exists. |
| * | `/health/ready` | Health | ImplicitAnonymous | Readiness probe consumed by deployment tooling; exposes only healthy/unhealthy. |
| POST | `/api/v1/invitations/accept` | Invitations | ImplicitAnonymous | The invitee has no account yet; the single-use invitation token delivered to the invited email is the credential. |
| GET | `/api/v1/partner/v1/cases` | PartnerV1 | CustomAuthentication | External partner API; X-Api-Key credential + cases.read scope enforced by PartnerAuth inside the handler. |
| GET | `/api/v1/partner/v1/cases/{caseNumber}` | PartnerV1 | CustomAuthentication | External partner API; X-Api-Key credential + cases.read scope enforced by PartnerAuth inside the handler. |
| GET | `/api/v1/partner/v1/catalog/items` | PartnerV1 | CustomAuthentication | External partner API; X-Api-Key credential + catalog.read scope enforced by PartnerAuth inside the handler. |
| GET | `/api/v1/partner/v1/clinics` | PartnerV1 | CustomAuthentication | External partner API; PartnerAuth resolves the X-Api-Key credential and enforces the cases.read scope inside the handler. |
| GET | `/api/v1/partner/v1/handoffs` | PartnerV1 | CustomAuthentication | External partner API; X-Api-Key credential + handoffs.read scope enforced by PartnerAuth inside the handler. |
| GET | `/api/v1/partner/v1/invoices` | PartnerV1 | CustomAuthentication | External partner API; X-Api-Key credential + invoices.read scope enforced by PartnerAuth inside the handler. |
| GET | `/api/v1/partner/v1/shipments/{shipmentNumber}` | PartnerV1 | CustomAuthentication | External partner API; X-Api-Key credential + shipments.read scope enforced by PartnerAuth inside the handler. |
| POST | `/api/v1/partner/v1/callbacks/shipment-tracking` | PartnerV1 | CustomAuthentication | External partner callback; X-Api-Key credential + shipments.read scope verified inline before recording tracking. |
| GET | `/api/v1/info` | Platform | ImplicitAnonymous | Service identity probe (assembly version, environment, framework, clock); no tenant or business data. |

## Coverage by module

| Module | Endpoints | Protected | Permission-scoped | Anonymous | Catalog scopes used |
|---|---|---|---|---|---|
| AI | 6 | 6 | 6 | 0 | 2 |
| Academy | 21 | 21 | 21 | 0 | 3 |
| Analytics | 26 | 26 | 25 | 0 | 11 |
| Assets | 9 | 9 | 9 | 0 | 4 |
| Auth | 15 | 2 | 0 | 13 | 0 |
| Automation | 23 | 23 | 23 | 0 | 4 |
| Branding | 17 | 17 | 17 | 0 | 3 |
| CaseIntake | 11 | 11 | 11 | 0 | 4 |
| CasePresentation | 2 | 2 | 2 | 0 | 2 |
| CaseTracking | 2 | 2 | 2 | 0 | 2 |
| Cases | 59 | 59 | 59 | 0 | 13 |
| Collaborative Review | 15 | 15 | 15 | 0 | 2 |
| Commercial | 39 | 39 | 39 | 0 | 4 |
| Copilot | 3 | 3 | 3 | 0 | 1 |
| Credentials | 1 | 1 | 1 | 0 | 1 |
| CrmCatalog | 27 | 27 | 27 | 0 | 8 |
| Customer | 17 | 17 | 16 | 0 | 4 |
| CustomerSuccess | 6 | 6 | 6 | 0 | 2 |
| Deliveries | 2 | 0 | 0 | 2 | 0 |
| Delivery Platform | 4 | 4 | 4 | 0 | 1 |
| Design | 3 | 3 | 3 | 0 | 2 |
| DevTools | 2 | 0 | 0 | 2 | 0 |
| Documents | 15 | 15 | 15 | 0 | 5 |
| Enterprise | 21 | 21 | 20 | 0 | 10 |
| Equipment | 16 | 16 | 16 | 0 | 4 |
| Equipment Intelligence Center | 38 | 38 | 38 | 0 | 8 |
| Exceptions | 1 | 1 | 0 | 0 | 0 |
| Finance | 9 | 9 | 9 | 0 | 3 |
| GlobalSearch | 1 | 1 | 1 | 0 | 1 |
| Governance | 24 | 24 | 24 | 0 | 3 |
| Health | 2 | 0 | 0 | 2 | 0 |
| IdentityCenter | 7 | 7 | 0 | 0 | 0 |
| Imports | 4 | 4 | 4 | 0 | 2 |
| Integration | 15 | 15 | 15 | 0 | 4 |
| Inventory | 26 | 26 | 26 | 0 | 6 |
| Invitations | 2 | 1 | 1 | 1 | 1 |
| Knowledge | 27 | 27 | 27 | 0 | 4 |
| Knowledge Assistant | 6 | 6 | 6 | 0 | 1 |
| Leave | 4 | 4 | 2 | 0 | 1 |
| Memberships | 12 | 12 | 10 | 0 | 3 |
| Mesh Intelligence | 5 | 5 | 5 | 0 | 3 |
| Model Comparison | 3 | 3 | 3 | 0 | 2 |
| Notifications | 4 | 4 | 4 | 0 | 1 |
| Onboarding | 1 | 1 | 1 | 0 | 1 |
| OpenAPI | 1 | 0 | 0 | 1 | 0 |
| Ops | 1 | 1 | 1 | 0 | 1 |
| OrgStructure | 11 | 11 | 11 | 0 | 2 |
| Organizations | 19 | 19 | 14 | 0 | 8 |
| PartnerV1 | 8 | 0 | 0 | 8 | 0 |
| Partners | 16 | 16 | 16 | 0 | 3 |
| Platform | 1 | 0 | 0 | 1 | 0 |
| Portal | 14 | 14 | 14 | 0 | 2 |
| PortalCollaboration | 24 | 24 | 24 | 0 | 3 |
| PortalTracking | 4 | 4 | 4 | 0 | 1 |
| Precision Measurement | 10 | 10 | 10 | 0 | 2 |
| Procurement | 20 | 20 | 20 | 0 | 3 |
| Production | 25 | 25 | 25 | 0 | 5 |
| Production Control | 4 | 4 | 4 | 0 | 2 |
| Production Execution | 6 | 6 | 6 | 0 | 1 |
| Production Scheduling | 11 | 11 | 11 | 0 | 4 |
| ProductionForecasting | 18 | 18 | 18 | 0 | 2 |
| Quality | 44 | 44 | 44 | 0 | 4 |
| QualityIntelligence | 3 | 3 | 2 | 0 | 2 |
| RoleContext | 3 | 3 | 0 | 0 | 0 |
| Roles | 4 | 4 | 4 | 0 | 1 |
| SaaS | 29 | 28 | 28 | 1 | 2 |
| SaaS Platform | 14 | 14 | 14 | 0 | 1 |
| Shipments | 9 | 9 | 9 | 0 | 3 |
| Smart Inventory | 35 | 35 | 35 | 0 | 9 |
| Studio | 4 | 4 | 4 | 0 | 2 |
| Supply | 10 | 10 | 10 | 0 | 5 |
| Support | 8 | 8 | 8 | 0 | 2 |
| Workbench | 2 | 2 | 0 | 0 | 0 |
| Workflow | 21 | 21 | 21 | 0 | 6 |
| WorkflowIntelligence | 3 | 3 | 0 | 0 | 0 |

## Permission usage

| Permission | Endpoints |
|---|---|
| tasks.read | 48 |
| portal.read | 43 |
| cases.read | 38 |
| users.manage | 34 |
| inventory.read | 28 |
| quality.read | 25 |
| users.read | 25 |
| equipment.manage | 23 |
| pricing.manage | 23 |
| quality.inspect | 20 |
| procurement.request | 19 |
| cases.update | 18 |
| platform.admin | 18 |
| pricing.read | 18 |
| tasks.update | 18 |
| crm.read | 17 |
| knowledge.manage | 17 |
| equipment.read | 16 |
| knowledge.read | 16 |
| saas.manage | 16 |
| crm.write | 13 |
| assets.read | 12 |
| design.upload | 12 |
| saas.read | 12 |
| automation.manage | 11 |
| inventory.item.manage | 11 |
| support.manage | 10 |
| workflow.execute | 10 |
| branding.manage | 9 |
| finance.read | 9 |
| maintenance.execute | 9 |
| reports.view | 9 |
| ai.read | 8 |
| assets.upload | 8 |
| automation.read | 8 |
| downtime.record | 8 |
| inventory.consume | 8 |
| org.structure.manage | 8 |
| pricing.approve | 8 |
| webhooks.manage | 8 |
| design.read | 7 |
| integrations.read | 7 |
| procurement.order | 7 |
| quality.override | 7 |
| roles.manage | 7 |
| branding.read | 6 |
| integrations.manage | 6 |
| capa.manage | 5 |
| cases.assign | 5 |
| catalog.manage | 5 |
| customer-success.read | 5 |
| inventory.count.perform | 5 |
| partners.manage | 5 |
| portal.orders.create | 5 |
| scheduling.manage | 5 |
| scheduling.read | 5 |
| workflow.read | 5 |
| branches.manage | 4 |
| catalog.read | 4 |
| design.review | 4 |
| notifications.read | 4 |
| orders.approve | 4 |
| tasks.create | 4 |
| assets.download | 3 |
| automation.disable | 3 |
| equipment.retire | 3 |
| finance.invoice.issue | 3 |
| inventory.adjust | 3 |
| inventory.count.approve | 3 |
| inventory.receive | 3 |
| knowledge.verify | 3 |
| org.structure.read | 3 |
| partners.read | 3 |
| procurement.approve | 3 |
| reports.schedule | 3 |
| shipping.confirm | 3 |
| shipping.dispatch | 3 |
| shipping.read | 3 |
| users.invite | 3 |
| workflow.manage | 3 |
| audit.read | 2 |
| cases.cancel | 2 |
| inventory.reserve | 2 |
| knowledge.approve | 2 |
| organization.manage | 2 |
| tasks.cancel | 2 |
| ai.execute | 1 |
| assets.delete | 1 |
| assets.share | 1 |
| audit.export | 1 |
| automation.approve-gate | 1 |
| cases.create | 1 |
| catalog.retire | 1 |
| crm.deactivate | 1 |
| equipment.calibrate.approve | 1 |
| equipment.return-to-service | 1 |
| finance.payment.record | 1 |
| imports.execute | 1 |
| integrations.revoke | 1 |
| ownership.transfer | 1 |
| portal.approve | 1 |
| production.export | 1 |
| reports.export | 1 |
| scheduling.approve | 1 |
| scheduling.publish | 1 |
| support.assign | 1 |
| tasks.assign | 1 |
| workflow.assign | 1 |
| workflow.publish | 1 |

## Catalog scopes not referenced by any endpoint policy

These are either service-layer checks or dead catalog entries; see the findings in the doc.

- `ai.approve-actions`
- `assets.retention-manage`
- `assets.version`
- `automation.export`
- `billing.manage`
- `cases.export`
- `catalog.export`
- `crm.export`
- `design.decide`
- `finance.credit.issue`
- `finance.export`
- `finance.payment.allocate`
- `finance.quote`
- `finance.refund`
- `inventory.export`
- `meetings.cancel`
- `meetings.organize`
- `meetings.read`
- `messages.customer`
- `messages.internal`
- `minutes.approve`
- `notifications.broadcast`
- `notifications.manage-templates`
- `production.assign`
- `quality.export`
- `retention.manage`
- `shipping.claim-manage`
- `shipping.export`
- `subscription.view`
- `users.export`
- `users.suspend`

## Full endpoint matrix

| Module | Endpoint | Method | Route | Posture | Authorization | Permissions |
|---|---|---|---|---|---|---|
| Mesh Intelligence | ListMeshAnalyses | GET | `/api/v1/assets/{assetId:guid}/mesh-analysis` | protected | authenticated-only + perm:assets.read | assets.read |
| Mesh Intelligence | RunMeshAnalysis | POST | `/api/v1/assets/{assetId:guid}/mesh-analysis` | protected | authenticated-only + perm:design.upload | design.upload |
| Mesh Intelligence | GetMeshAnalysis | GET | `/api/v1/assets/{assetId:guid}/mesh-analysis/{analysisId:guid}` | protected | authenticated-only + perm:assets.read | assets.read |
| Mesh Intelligence | CreateMeshDerivedAsset | POST | `/api/v1/assets/{assetId:guid}/mesh-analysis/{analysisId:guid}/derived` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Mesh Intelligence | ReviewMeshFinding | PATCH | `/api/v1/assets/{assetId:guid}/mesh-analysis/{analysisId:guid}/findings/{findingId:guid}` | protected | authenticated-only + perm:design.upload | design.upload |
| Model Comparison | GetModelComparisonWorkspace | GET | `/api/v1/assets/{assetId:guid}/mesh-comparisons` | protected | authenticated-only + perm:assets.read | assets.read |
| Model Comparison | RunModelComparison | POST | `/api/v1/assets/{assetId:guid}/mesh-comparisons` | protected | authenticated-only + perm:design.upload | design.upload |
| Model Comparison | GetModelComparison | GET | `/api/v1/assets/{assetId:guid}/mesh-comparisons/{comparisonId:guid}` | protected | authenticated-only + perm:assets.read | assets.read |
| Auth | ChangePassword | POST | `/api/v1/auth/change-password` | protected | authenticated-only |  |
| Auth | GetCsrfToken | GET | `/api/v1/auth/csrf` | implicit-anonymous | (no authorization metadata) |  |
| Auth | RequestEmailOtp | POST | `/api/v1/auth/email-otp/request` | implicit-anonymous | (no authorization metadata) |  |
| Auth | VerifyEmailOtp | POST | `/api/v1/auth/email-otp/verify` | implicit-anonymous | (no authorization metadata) |  |
| Auth | ConfirmEmail | POST | `/api/v1/auth/email/confirm` | implicit-anonymous | (no authorization metadata) |  |
| Auth | RequestEmailConfirm | POST | `/api/v1/auth/email/request-confirm` | implicit-anonymous | (no authorization metadata) |  |
| Auth | Login | POST | `/api/v1/auth/login` | implicit-anonymous | (no authorization metadata) |  |
| Auth | Logout | POST | `/api/v1/auth/logout` | implicit-anonymous | (no authorization metadata) |  |
| Auth | LinkMobile | POST | `/api/v1/auth/otp/link` | protected | authenticated-only |  |
| Auth | RequestOtp | POST | `/api/v1/auth/otp/request` | implicit-anonymous | (no authorization metadata) |  |
| Auth | VerifyOtp | POST | `/api/v1/auth/otp/verify` | implicit-anonymous | (no authorization metadata) |  |
| Auth | ConfirmPasswordReset | POST | `/api/v1/auth/password-reset/confirm` | implicit-anonymous | (no authorization metadata) |  |
| Auth | RequestPasswordReset | POST | `/api/v1/auth/password-reset/request` | implicit-anonymous | (no authorization metadata) |  |
| Auth | Refresh | POST | `/api/v1/auth/refresh` | implicit-anonymous | (no authorization metadata) |  |
| Auth | Register | POST | `/api/v1/auth/register` | implicit-anonymous | (no authorization metadata) |  |
| Enterprise | AcceptBranchTransfer | POST | `/api/v1/branch-transfers/{id:guid}/accept` | protected | authenticated-only + perm:cases.assign | cases.assign |
| Enterprise | DeclineBranchTransfer | POST | `/api/v1/branch-transfers/{id:guid}/decline` | protected | authenticated-only + perm:cases.assign | cases.assign |
| Design | SaveDesignBrief | PUT | `/api/v1/cases/{caseId:guid}/design` | protected | authenticated-only + perm:design.upload | design.upload |
| Design | GetDesignWorkspace | GET | `/api/v1/cases/{caseId:guid}/design-workspace` | protected | authenticated-only + perm:cases.read | cases.read |
| Design | CreateDesignRevision | POST | `/api/v1/cases/{caseId:guid}/design/revisions` | protected | authenticated-only + perm:design.upload | design.upload |
| Studio | ListCaseMeasurements | GET | `/api/v1/cases/{caseId:guid}/measurements` | protected | authenticated-only + perm:design.read | design.read |
| Studio | CreateCaseMeasurement | POST | `/api/v1/cases/{caseId:guid}/measurements` | protected | authenticated-only + perm:design.upload | design.upload |
| Studio | DeleteCaseMeasurement | DELETE | `/api/v1/cases/{caseId:guid}/measurements/{measurementId:guid}` | protected | authenticated-only + perm:design.upload | design.upload |
| Studio | RenameCaseMeasurement | PATCH | `/api/v1/cases/{caseId:guid}/measurements/{measurementId:guid}` | protected | authenticated-only + perm:design.upload | design.upload |
| Precision Measurement | GetPrecisionMeasurementWorkspace | GET | `/api/v1/cases/{caseId:guid}/precision-measurements` | protected | authenticated-only + perm:design.read | design.read |
| Precision Measurement | CreatePrecisionMeasurement | POST | `/api/v1/cases/{caseId:guid}/precision-measurements` | protected | authenticated-only + perm:design.upload | design.upload |
| Precision Measurement | ComparePrecisionMeasurements | POST | `/api/v1/cases/{caseId:guid}/precision-measurements/compare` | protected | authenticated-only + perm:design.read | design.read |
| Precision Measurement | ComputePrecisionSection | POST | `/api/v1/cases/{caseId:guid}/precision-measurements/section` | protected | authenticated-only + perm:design.read | design.read |
| Precision Measurement | ComputePrecisionAxisSection | POST | `/api/v1/cases/{caseId:guid}/precision-measurements/section-axis` | protected | authenticated-only + perm:design.read | design.read |
| Precision Measurement | ComputePrecisionSurfacePath | POST | `/api/v1/cases/{caseId:guid}/precision-measurements/surface-path` | protected | authenticated-only + perm:design.read | design.read |
| Precision Measurement | DeclarePrecisionUnit | POST | `/api/v1/cases/{caseId:guid}/precision-measurements/unit-declaration` | protected | authenticated-only + perm:design.upload | design.upload |
| Precision Measurement | GetPrecisionMeasurement | GET | `/api/v1/cases/{caseId:guid}/precision-measurements/{measurementId:guid}` | protected | authenticated-only + perm:design.read | design.read |
| Precision Measurement | UpdatePrecisionMeasurement | PATCH | `/api/v1/cases/{caseId:guid}/precision-measurements/{measurementId:guid}` | protected | authenticated-only + perm:design.upload | design.upload |
| Precision Measurement | ArchivePrecisionMeasurement | POST | `/api/v1/cases/{caseId:guid}/precision-measurements/{measurementId:guid}/archive` | protected | authenticated-only + perm:design.upload | design.upload |
| Collaborative Review | ListReviewSessions | GET | `/api/v1/cases/{caseId:guid}/review-sessions/` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | CreateReviewSession | POST | `/api/v1/cases/{caseId:guid}/review-sessions/` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | GetCase | GET | `/api/v1/cases/{id:guid}` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | AcceptCase | POST | `/api/v1/cases/{id:guid}/accept` | protected | authenticated-only + perm:orders.approve | orders.approve |
| Cases | ListDesignApprovals | GET | `/api/v1/cases/{id:guid}/approvals` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | ApproveDesign | POST | `/api/v1/cases/{id:guid}/approvals` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | PinDesignApproval | POST | `/api/v1/cases/{id:guid}/approvals/pin` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | UnpinDesignApproval | POST | `/api/v1/cases/{id:guid}/approvals/unpin` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | AssignCase | POST | `/api/v1/cases/{id:guid}/assign` | protected | authenticated-only + perm:cases.assign | cases.assign |
| Enterprise | AssignCaseBranch | POST | `/api/v1/cases/{id:guid}/assign-branch` | protected | authenticated-only + perm:cases.assign | cases.assign |
| Assets | ListCaseAttachments | GET | `/api/v1/cases/{id:guid}/attachments` | protected | authenticated-only + perm:assets.read | assets.read |
| Assets | AttachAsset | POST | `/api/v1/cases/{id:guid}/attachments` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Assets | DetachAsset | DELETE | `/api/v1/cases/{id:guid}/attachments/{assetId:guid}` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Assets | SetAttachmentRole | POST | `/api/v1/cases/{id:guid}/attachments/{assetId:guid}/role` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Enterprise | RequestCaseBranchTransfer | POST | `/api/v1/cases/{id:guid}/branch-transfer` | protected | authenticated-only + perm:cases.assign | cases.assign |
| Enterprise | ListCaseBranchTransfers | GET | `/api/v1/cases/{id:guid}/branch-transfers` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | CancelCase | POST | `/api/v1/cases/{id:guid}/cancel` | protected | authenticated-only + perm:cases.cancel | cases.cancel |
| Cases | CaseChart | GET | `/api/v1/cases/{id:guid}/chart` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | CompleteCase | POST | `/api/v1/cases/{id:guid}/complete` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | UpdateDraft | PUT | `/api/v1/cases/{id:guid}/draft` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | ListCaseEvents | GET | `/api/v1/cases/{id:guid}/events` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | ListCaseFeedback | GET | `/api/v1/cases/{id:guid}/feedback` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | SubmitCaseFeedback | POST | `/api/v1/cases/{id:guid}/feedback` | protected | authenticated-only + perm:cases.update | cases.update |
| Quality | GetCaseGenealogy | GET | `/api/v1/cases/{id:guid}/genealogy` | protected | authenticated-only + perm:quality.read | quality.read |
| Cases | ListCaseHandoffs | GET | `/api/v1/cases/{id:guid}/handoffs` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | CreateCaseHandoff | POST | `/api/v1/cases/{id:guid}/handoffs` | protected | authenticated-only + perm:tasks.create | tasks.create |
| Cases | PreflightCaseHandoff | GET | `/api/v1/cases/{id:guid}/handoffs/preflight` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | CancelCaseHandoff | POST | `/api/v1/cases/{id:guid}/handoffs/{handoffId:guid}/cancel` | protected | authenticated-only + perm:tasks.cancel | tasks.cancel |
| Cases | ListCaseInspections | GET | `/api/v1/cases/{id:guid}/inspections` | protected | authenticated-only + perm:quality.read | quality.read |
| Cases | RecordCaseInspection | POST | `/api/v1/cases/{id:guid}/inspections` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Cases | ListInspectionObservations | GET | `/api/v1/cases/{id:guid}/inspections/{inspectionId:guid}/observations` | protected | authenticated-only + perm:quality.read | quality.read |
| Cases | AddInspectionObservation | POST | `/api/v1/cases/{id:guid}/inspections/{inspectionId:guid}/observations` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Cases | CreateReworkTask | POST | `/api/v1/cases/{id:guid}/inspections/{inspectionId:guid}/rework` | protected | authenticated-only + perm:tasks.create | tasks.create |
| Quality | InspectionWorkspace | GET | `/api/v1/cases/{id:guid}/inspections/{inspectionId:guid}/workspace` | protected | authenticated-only + perm:quality.read | quality.read |
| Cases | ListCaseLines | GET | `/api/v1/cases/{id:guid}/lines` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | AddCaseLine | POST | `/api/v1/cases/{id:guid}/lines` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | CancelCaseLine | POST | `/api/v1/cases/{id:guid}/lines/{lineId:guid}/cancel` | protected | authenticated-only + perm:cases.cancel | cases.cancel |
| Quality | ListCaseNonconformances | GET | `/api/v1/cases/{id:guid}/ncrs` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | CreateNonconformance | POST | `/api/v1/cases/{id:guid}/ncrs` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Cases | ListCaseNotes | GET | `/api/v1/cases/{id:guid}/notes` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | AddCaseNote | POST | `/api/v1/cases/{id:guid}/notes` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | CaseOperationsOverview | GET | `/api/v1/cases/{id:guid}/operations/overview` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | CasePreflight | GET | `/api/v1/cases/{id:guid}/preflight` | protected | authenticated-only + perm:cases.read | cases.read |
| Quality | ListQualityReleases | GET | `/api/v1/cases/{id:guid}/quality-releases` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | RequestQualityRelease | POST | `/api/v1/cases/{id:guid}/quality-releases` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Cases | RejectCase | POST | `/api/v1/cases/{id:guid}/reject` | protected | authenticated-only + perm:orders.approve | orders.approve |
| Cases | ReviseCase | POST | `/api/v1/cases/{id:guid}/revise` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | ListRevisionRequests | GET | `/api/v1/cases/{id:guid}/revision-requests` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | CreateRevisionRequest | POST | `/api/v1/cases/{id:guid}/revision-requests` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | RejectRevisionRequest | POST | `/api/v1/cases/{id:guid}/revision-requests/{requestId:guid}/reject` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | ResolveRevisionRequest | POST | `/api/v1/cases/{id:guid}/revision-requests/{requestId:guid}/resolve` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | ListCaseRevisions | GET | `/api/v1/cases/{id:guid}/revisions` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | SubmitCase | POST | `/api/v1/cases/{id:guid}/submit` | protected | authenticated-only + perm:cases.update | cases.update |
| Cases | ListCaseTasks | GET | `/api/v1/cases/{id:guid}/tasks` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | CreateCaseTask | POST | `/api/v1/cases/{id:guid}/tasks` | protected | authenticated-only + perm:tasks.create | tasks.create |
| Cases | ListTaskOperations | GET | `/api/v1/cases/{id:guid}/tasks/{taskId:guid}/operations` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | CreateTaskOperation | POST | `/api/v1/cases/{id:guid}/tasks/{taskId:guid}/operations` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Cases | CompleteTaskOperation | POST | `/api/v1/cases/{id:guid}/tasks/{taskId:guid}/operations/{operationId:guid}/complete` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Cases | SkipTaskOperation | POST | `/api/v1/cases/{id:guid}/tasks/{taskId:guid}/operations/{operationId:guid}/skip` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Cases | StartTaskOperation | POST | `/api/v1/cases/{id:guid}/tasks/{taskId:guid}/operations/{operationId:guid}/start` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Cases | ListCaseTickets | GET | `/api/v1/cases/{id:guid}/tickets` | protected | authenticated-only + perm:support.manage | support.manage |
| Cases | CreateCaseTicket | POST | `/api/v1/cases/{id:guid}/tickets` | protected | authenticated-only + perm:support.manage | support.manage |
| CrmCatalog | GetCatalogItem | GET | `/api/v1/catalog/items/{id:guid}` | protected | authenticated-only + perm:catalog.read | catalog.read |
| CrmCatalog | UpdateCatalogItem | PUT | `/api/v1/catalog/items/{id:guid}` | protected | authenticated-only + perm:catalog.manage | catalog.manage |
| CrmCatalog | GetEffectivePrice | GET | `/api/v1/catalog/items/{id:guid}/price` | protected | authenticated-only + perm:pricing.read | pricing.read |
| CrmCatalog | ReactivateCatalogItem | PATCH | `/api/v1/catalog/items/{id:guid}/reactivate` | protected | authenticated-only + perm:catalog.manage | catalog.manage |
| CrmCatalog | RetireCatalogItem | PATCH | `/api/v1/catalog/items/{id:guid}/retire` | protected | authenticated-only + perm:catalog.retire | catalog.retire |
| Customer | SetContactActive | POST | `/api/v1/clinics/contacts/{contactId:guid}/status` | protected | authenticated-only + perm:crm.write | crm.write |
| CrmCatalog | GetClinic | GET | `/api/v1/clinics/{id:guid}` | protected | authenticated-only + perm:crm.read | crm.read |
| CrmCatalog | UpdateClinic | PUT | `/api/v1/clinics/{id:guid}` | protected | authenticated-only + perm:crm.write | crm.write |
| Customer | ClinicCommercial | GET | `/api/v1/clinics/{id:guid}/commercial` | protected | authenticated-only + perm:crm.read | crm.read |
| Customer | ListClinicContacts | GET | `/api/v1/clinics/{id:guid}/contacts` | protected | authenticated-only + perm:crm.read | crm.read |
| Customer | CreateClinicContact | POST | `/api/v1/clinics/{id:guid}/contacts` | protected | authenticated-only + perm:crm.write | crm.write |
| Customer | GetClinicCustomerAccount | GET | `/api/v1/clinics/{id:guid}/customer-account` | protected | authenticated-only + perm:crm.read | crm.read |
| CrmCatalog | DeactivateClinic | PATCH | `/api/v1/clinics/{id:guid}/deactivate` | protected | authenticated-only + perm:crm.deactivate | crm.deactivate |
| CrmCatalog | ListDentists | GET | `/api/v1/clinics/{id:guid}/dentists` | protected | authenticated-only + perm:crm.read | crm.read |
| CrmCatalog | CreateDentist | POST | `/api/v1/clinics/{id:guid}/dentists` | protected | authenticated-only + perm:crm.write | crm.write |
| CrmCatalog | ClinicIntelligence | GET | `/api/v1/clinics/{id:guid}/intelligence` | protected | authenticated-only + perm:crm.read | crm.read |
| Customer | ListClinicNotes | GET | `/api/v1/clinics/{id:guid}/notes` | protected | authenticated-only + perm:crm.read | crm.read |
| Customer | CreateClinicNote | POST | `/api/v1/clinics/{id:guid}/notes` | protected | authenticated-only + perm:crm.write | crm.write |
| CrmCatalog | ClinicOnboarding | GET | `/api/v1/clinics/{id:guid}/onboarding` | protected | authenticated-only + perm:crm.read | crm.read |
| CrmCatalog | ListClinicOverrides | GET | `/api/v1/clinics/{id:guid}/price-overrides` | protected | authenticated-only + perm:pricing.read | pricing.read |
| CrmCatalog | SetClinicOverride | POST | `/api/v1/clinics/{id:guid}/price-overrides` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| CrmCatalog | ReactivateClinic | PATCH | `/api/v1/clinics/{id:guid}/reactivate` | protected | authenticated-only + perm:crm.write | crm.write |
| Customer | ReorderSuggestion | GET | `/api/v1/clinics/{id:guid}/reorder/{caseId:guid}` | protected | authenticated-only + perm:cases.read | cases.read |
| Customer | ClinicTimeline | GET | `/api/v1/clinics/{id:guid}/timeline` | protected | authenticated-only + perm:crm.read | crm.read |
| Commercial | UpdateApprovalPolicy | PUT | `/api/v1/commercial/approval-policies/{id:guid}` | protected | authenticated-only + perm:pricing.approve | pricing.approve |
| Commercial | EndAssignment | POST | `/api/v1/commercial/assignments/{id:guid}/end` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | GetCommercialContract | GET | `/api/v1/commercial/contracts/{id:guid}` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | AmendCommercialContract | POST | `/api/v1/commercial/contracts/{id:guid}/amend` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | SetCommercialContractLine | POST | `/api/v1/commercial/contracts/{id:guid}/lines` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | SetCommercialContractStatus | POST | `/api/v1/commercial/contracts/{id:guid}/status` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | UpdateCommercialDiscount | PUT | `/api/v1/commercial/discounts/{id:guid}` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | SetCommercialDiscountStatus | POST | `/api/v1/commercial/discounts/{id:guid}/status` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | ApproveNegotiation | POST | `/api/v1/commercial/negotiations/{id:guid}/approve` | protected | authenticated-only + perm:pricing.approve | pricing.approve |
| Commercial | RejectNegotiation | POST | `/api/v1/commercial/negotiations/{id:guid}/reject` | protected | authenticated-only + perm:pricing.approve | pricing.approve |
| Commercial | RevokeNegotiation | POST | `/api/v1/commercial/negotiations/{id:guid}/revoke` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | SubmitNegotiation | POST | `/api/v1/commercial/negotiations/{id:guid}/submit` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | GetPriceChange | GET | `/api/v1/commercial/price-changes/{id:guid}` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | ApplyPriceChange | POST | `/api/v1/commercial/price-changes/{id:guid}/apply` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | ApprovePriceChange | POST | `/api/v1/commercial/price-changes/{id:guid}/approve` | protected | authenticated-only + perm:pricing.approve | pricing.approve |
| Commercial | CancelPriceChange | POST | `/api/v1/commercial/price-changes/{id:guid}/cancel` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | RejectPriceChange | POST | `/api/v1/commercial/price-changes/{id:guid}/reject` | protected | authenticated-only + perm:pricing.approve | pricing.approve |
| Commercial | SubmitPriceChange | POST | `/api/v1/commercial/price-changes/{id:guid}/submit` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | UpdateCommercialRule | PUT | `/api/v1/commercial/rules/{id:guid}` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | SetCommercialRuleStatus | POST | `/api/v1/commercial/rules/{id:guid}/status` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Credentials | RemoveMemberCredential | DELETE | `/api/v1/credentials/{id:guid}` | protected | authenticated-only + perm:users.manage | users.manage |
| Customer | GetCustomerAccount | GET | `/api/v1/customer-accounts/{id:guid}` | protected | authenticated-only + perm:crm.read | crm.read |
| Customer | UpdateCustomerAccount | PUT | `/api/v1/customer-accounts/{id:guid}` | protected | authenticated-only + perm:crm.write | crm.write |
| Customer | TransitionCustomerAccount | POST | `/api/v1/customer-accounts/{id:guid}/lifecycle` | protected | authenticated-only |  |
| Customer | AssignCustomerAccountOwner | POST | `/api/v1/customer-accounts/{id:guid}/owner` | protected | authenticated-only + perm:crm.write | crm.write |
| Customer | SetCustomerAccountVerification | POST | `/api/v1/customer-accounts/{id:guid}/verification` | protected | authenticated-only + perm:crm.write | crm.write |
| Deliveries | ReceiveDeliveryWebhook | POST | `/api/v1/deliveries/webhooks/{provider}` | explicit-anonymous | (no authorization metadata) |  |
| Deliveries | GetDeliveryStatus | GET | `/api/v1/deliveries/{messageId:guid}` | implicit-anonymous | (no authorization metadata) |  |
| CrmCatalog | GetDentist | GET | `/api/v1/dentists/{id:guid}` | protected | authenticated-only + perm:crm.read | crm.read |
| CrmCatalog | UpdateDentist | PUT | `/api/v1/dentists/{id:guid}` | protected | authenticated-only + perm:crm.write | crm.write |
| DevTools | DevGetConfirmationToken | GET | `/api/v1/dev/confirmation/{userId:guid}` | explicit-anonymous | (no authorization metadata) |  |
| DevTools | DevGetInboxDirectory | GET | `/api/v1/dev/inbox` | explicit-anonymous | (no authorization metadata) |  |
| Documents | GetDocument | GET | `/api/v1/documents/{id:guid}` | protected | authenticated-only + perm:assets.read | assets.read |
| Documents | ClassifyDocument | POST | `/api/v1/documents/{id:guid}/classify` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Documents | CompareDocuments | GET | `/api/v1/documents/{id:guid}/compare` | protected | authenticated-only + perm:assets.download | assets.download |
| Documents | ReviewDocumentField | POST | `/api/v1/documents/{id:guid}/fields/{candidateId:guid}/review` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Documents | RetryDocumentProcessing | POST | `/api/v1/documents/{id:guid}/process` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Documents | ReviewDocumentRelationship | POST | `/api/v1/documents/{id:guid}/relationships/{relationshipId:guid}/review` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Documents | GetDocumentText | GET | `/api/v1/documents/{id:guid}/text` | protected | authenticated-only + perm:assets.download | assets.download |
| Documents | VerifyDocument | POST | `/api/v1/documents/{id:guid}/verify` | protected | authenticated-only + perm:knowledge.verify | knowledge.verify |
| Enterprise | SetAgreementActive | POST | `/api/v1/enterprise/agreements/{id:guid}/status` | protected | authenticated-only + perm:crm.write | crm.write |
| Enterprise | GetWorkcell | GET | `/api/v1/enterprise/workcells/{id:guid}` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Enterprise | DisableWorkcell | POST | `/api/v1/enterprise/workcells/{id:guid}/disable` | protected | authenticated-only + perm:equipment.retire | equipment.retire |
| Enterprise | EnableWorkcell | POST | `/api/v1/enterprise/workcells/{id:guid}/enable` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Enterprise | LinkWorkcellEquipment | POST | `/api/v1/enterprise/workcells/{id:guid}/equipment` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Enterprise | UnlinkWorkcellEquipment | DELETE | `/api/v1/enterprise/workcells/{id:guid}/equipment/{equipmentId:guid}` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment | GetEquipment | GET | `/api/v1/equipment/{id:guid}` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment | ListEquipmentAssets | GET | `/api/v1/equipment/{id:guid}/assets` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment | LinkEquipmentAsset | POST | `/api/v1/equipment/{id:guid}/assets` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment | UnlinkEquipmentAsset | DELETE | `/api/v1/equipment/{id:guid}/assets/{assetId:guid}` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment | RecordEquipmentCalibration | POST | `/api/v1/equipment/{id:guid}/calibration` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment | ListEquipmentMaintenance | GET | `/api/v1/equipment/{id:guid}/maintenance` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment | ScheduleMaintenance | POST | `/api/v1/equipment/{id:guid}/maintenance` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment | TakeEquipmentOutOfService | POST | `/api/v1/equipment/{id:guid}/out-of-service` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment | RetireEquipment | POST | `/api/v1/equipment/{id:guid}/retire` | protected | authenticated-only + perm:equipment.retire | equipment.retire |
| Equipment | ReturnEquipmentToService | POST | `/api/v1/equipment/{id:guid}/return-to-service` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Documents | RegisterDocumentAsset | POST | `/api/v1/files/{assetId:guid}/document-intelligence` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Assets | DeleteAsset | DELETE | `/api/v1/files/{id:guid}` | protected | authenticated-only + perm:assets.delete | assets.delete |
| Assets | GetAsset | GET | `/api/v1/files/{id:guid}` | protected | authenticated-only + perm:assets.read | assets.read |
| Assets | DownloadAsset | GET | `/api/v1/files/{id:guid}/content` | protected | authenticated-only + perm:assets.download | assets.download |
| Imports | GetImportJob | GET | `/api/v1/imports/{id:guid}` | protected | authenticated-only + perm:catalog.read | catalog.read |
| Imports | ExecuteImportJob | POST | `/api/v1/imports/{id:guid}/execute` | protected | authenticated-only + perm:catalog.manage | catalog.manage |
| Platform | GetServiceInfo | GET | `/api/v1/info` | implicit-anonymous | (no authorization metadata) |  |
| Integration | GetConnector | GET | `/api/v1/integration/connectors/{id:guid}` | protected | authenticated-only + perm:integrations.read | integrations.read |
| Integration | UpdateConnector | PUT | `/api/v1/integration/connectors/{id:guid}` | protected | authenticated-only + perm:integrations.manage | integrations.manage |
| Integration | ConnectorLiveStatus | GET | `/api/v1/integration/connectors/{id:guid}/status` | protected | authenticated-only + perm:integrations.read | integrations.read |
| Integration | SetConnectorStatus | POST | `/api/v1/integration/connectors/{id:guid}/status` | protected | authenticated-only + perm:integrations.revoke | integrations.revoke |
| Integration | TestConnector | POST | `/api/v1/integration/connectors/{id:guid}/test` | protected | authenticated-only + perm:integrations.manage | integrations.manage |
| Integration | GetIntegrationJob | GET | `/api/v1/integration/jobs/{id:guid}` | protected | authenticated-only + perm:integrations.read | integrations.read |
| Integration | RetryIntegrationJob | POST | `/api/v1/integration/jobs/{id:guid}/retry` | protected | authenticated-only + perm:integrations.manage | integrations.manage |
| Integration | GetExchangePackage | GET | `/api/v1/integration/packages/{id:guid}` | protected | authenticated-only + perm:integrations.read | integrations.read |
| Inventory | GetInventoryItem | GET | `/api/v1/inventory/items/{id:guid}` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | UpdateInventoryItem | PUT | `/api/v1/inventory/items/{id:guid}` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Inventory | DeactivateInventoryItem | POST | `/api/v1/inventory/items/{id:guid}/deactivate` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Inventory | ReactivateInventoryItem | POST | `/api/v1/inventory/items/{id:guid}/reactivate` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Enterprise | SetLocationBranch | POST | `/api/v1/inventory/locations/{id:guid}/branch` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Inventory | ConsumeDirect | POST | `/api/v1/inventory/reservations/consume-direct` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Inventory | WasteDirect | POST | `/api/v1/inventory/reservations/waste-direct` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Inventory | GetReservation | GET | `/api/v1/inventory/reservations/{id:guid}` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | ConsumeReservation | POST | `/api/v1/inventory/reservations/{id:guid}/consume` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Inventory | ReleaseReservation | POST | `/api/v1/inventory/reservations/{id:guid}/release` | protected | authenticated-only + perm:inventory.reserve | inventory.reserve |
| Inventory | WasteReservation | POST | `/api/v1/inventory/reservations/{id:guid}/waste` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Invitations | AcceptInvitation | POST | `/api/v1/invitations/accept` | implicit-anonymous | (no authorization metadata) |  |
| Invitations | RevokeInvitation | POST | `/api/v1/invitations/{id:guid}/revoke` | protected | perm:users.invite | users.invite |
| Finance | GetInvoice | GET | `/api/v1/invoices/{id:guid}` | protected | authenticated-only + perm:finance.read | finance.read |
| Finance | CancelInvoice | POST | `/api/v1/invoices/{id:guid}/cancel` | protected | authenticated-only + perm:finance.invoice.issue | finance.invoice.issue |
| Finance | IssueInvoice | POST | `/api/v1/invoices/{id:guid}/issue` | protected | authenticated-only + perm:finance.invoice.issue | finance.invoice.issue |
| Finance | RecordPayment | POST | `/api/v1/invoices/{id:guid}/payments` | protected | authenticated-only + perm:finance.payment.record | finance.payment.record |
| Finance | InvoicePdf | GET | `/api/v1/invoices/{id:guid}/pdf` | protected | authenticated-only + perm:finance.read | finance.read |
| Knowledge | GetTechDoc | GET | `/api/v1/knowledge/documents/{id:guid}` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | UpdateTechDoc | PUT | `/api/v1/knowledge/documents/{id:guid}` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | ApproveTechDoc | POST | `/api/v1/knowledge/documents/{id:guid}/approve` | protected | authenticated-only + perm:knowledge.approve | knowledge.approve |
| Knowledge | ArchiveTechDoc | POST | `/api/v1/knowledge/documents/{id:guid}/archive` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | AddTechDocLink | POST | `/api/v1/knowledge/documents/{id:guid}/links` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | RemoveTechDocLink | DELETE | `/api/v1/knowledge/documents/{id:guid}/links/{linkId:guid}` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | ReleaseTechDoc | POST | `/api/v1/knowledge/documents/{id:guid}/release` | protected | authenticated-only + perm:knowledge.approve | knowledge.approve |
| Knowledge | RequestTechDocChanges | POST | `/api/v1/knowledge/documents/{id:guid}/request-changes` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | AddTechDocRevision | POST | `/api/v1/knowledge/documents/{id:guid}/revisions` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | SubmitTechDoc | POST | `/api/v1/knowledge/documents/{id:guid}/submit` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | SupersedeTechDoc | POST | `/api/v1/knowledge/documents/{id:guid}/supersede` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | GetManufacturer | GET | `/api/v1/knowledge/manufacturers/{id:guid}` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | UpdateManufacturer | PUT | `/api/v1/knowledge/manufacturers/{id:guid}` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | GetKnowledgeProduct | GET | `/api/v1/knowledge/products/{id:guid}` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | UpdateKnowledgeProduct | PUT | `/api/v1/knowledge/products/{id:guid}` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | SetTechDocSteps | PUT | `/api/v1/knowledge/revisions/{revisionId:guid}/steps` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | VerifyTechDocRevision | POST | `/api/v1/knowledge/revisions/{revisionId:guid}/verify` | protected | authenticated-only + perm:knowledge.verify | knowledge.verify |
| Leave | ApproveLeaveRequest | POST | `/api/v1/leave-requests/{id:guid}/approve` | protected | authenticated-only + perm:users.manage | users.manage |
| Leave | CancelLeaveRequest | POST | `/api/v1/leave-requests/{id:guid}/cancel` | protected | authenticated-only |  |
| Leave | RejectLeaveRequest | POST | `/api/v1/leave-requests/{id:guid}/reject` | protected | authenticated-only + perm:users.manage | users.manage |
| Leave | SubmitLeaveRequest | POST | `/api/v1/leave-requests/{id:guid}/submit` | protected | authenticated-only |  |
| Equipment | CancelMaintenance | POST | `/api/v1/maintenance/{id:guid}/cancel` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Equipment | CompleteMaintenance | POST | `/api/v1/maintenance/{id:guid}/complete` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| IdentityCenter | IdentityActivity | GET | `/api/v1/me/activity` | protected | authenticated-only |  |
| IdentityCenter | IdentityEmailChangeRequest | POST | `/api/v1/me/email-change/request` | protected | authenticated-only |  |
| IdentityCenter | IdentityEmailChangeVerify | POST | `/api/v1/me/email-change/verify` | protected | authenticated-only |  |
| IdentityCenter | IdentityOverview | GET | `/api/v1/me/overview` | protected | authenticated-only |  |
| IdentityCenter | IdentitySessions | GET | `/api/v1/me/sessions` | protected | authenticated-only |  |
| IdentityCenter | IdentityRevokeOtherSessions | POST | `/api/v1/me/sessions/revoke-others` | protected | authenticated-only |  |
| IdentityCenter | IdentityRevokeSession | POST | `/api/v1/me/sessions/{id:guid}/revoke` | protected | authenticated-only |  |
| Academy | ListAssessments | GET | `/api/v1/members/{id:guid}/assessments` | protected | authenticated-only + perm:users.read | users.read |
| Academy | ListEnrollments | GET | `/api/v1/members/{id:guid}/enrollments` | protected | authenticated-only + perm:users.read | users.read |
| Academy | ListEquipmentAuthorizations | GET | `/api/v1/members/{id:guid}/equipment-authorizations` | protected | authenticated-only + perm:users.read | users.read |
| Academy | ListAcknowledgments | GET | `/api/v1/members/{id:guid}/procedure-acknowledgments` | protected | authenticated-only + perm:users.read | users.read |
| Academy | DeclareSkill | POST | `/api/v1/members/{id:guid}/skill-declarations` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | ListSkillEvidence | GET | `/api/v1/members/{id:guid}/skill-evidence` | protected | authenticated-only + perm:users.read | users.read |
| Memberships | SetMemberBranch | PATCH | `/api/v1/memberships/{id:guid}/branch` | protected | authenticated-only + perm:users.manage | users.manage |
| Memberships | GetMemberCapabilities | GET | `/api/v1/memberships/{id:guid}/capabilities` | protected | authenticated-only + perm:users.read | users.read |
| Memberships | AddMemberCredential | POST | `/api/v1/memberships/{id:guid}/credentials` | protected | authenticated-only + perm:users.manage | users.manage |
| Memberships | GetMemberEffectivePermissions | GET | `/api/v1/memberships/{id:guid}/effective-permissions` | protected | authenticated-only + perm:users.read | users.read |
| Memberships | GetHomeLayout | GET | `/api/v1/memberships/{id:guid}/home` | protected | authenticated-only |  |
| Memberships | UpdateHomeLayout | PUT | `/api/v1/memberships/{id:guid}/home` | protected | authenticated-only |  |
| Memberships | ReactivateMembership | PATCH | `/api/v1/memberships/{id:guid}/reactivate` | protected | authenticated-only + perm:users.manage | users.manage |
| Memberships | RemoveMembership | PATCH | `/api/v1/memberships/{id:guid}/remove` | protected | authenticated-only + perm:users.manage | users.manage |
| Memberships | SetMemberRoles | PUT | `/api/v1/memberships/{id:guid}/roles` | protected | authenticated-only + perm:roles.manage | roles.manage |
| Memberships | GrantMemberSkill | POST | `/api/v1/memberships/{id:guid}/skills` | protected | authenticated-only + perm:users.manage | users.manage |
| Memberships | RevokeMemberSkill | DELETE | `/api/v1/memberships/{id:guid}/skills/{skillId:guid}` | protected | authenticated-only + perm:users.manage | users.manage |
| Memberships | SuspendMembership | PATCH | `/api/v1/memberships/{id:guid}/suspend` | protected | authenticated-only + perm:users.manage | users.manage |
| Notifications | ListNotifications | GET | `/api/v1/notifications/` | protected | authenticated-only + perm:notifications.read | notifications.read |
| Notifications | MarkAllNotificationsRead | POST | `/api/v1/notifications/read-all` | protected | authenticated-only + perm:notifications.read | notifications.read |
| Notifications | CountUnreadNotifications | GET | `/api/v1/notifications/unread-count` | protected | authenticated-only + perm:notifications.read | notifications.read |
| Notifications | SetNotificationRead | PATCH | `/api/v1/notifications/{id:guid}/read` | protected | authenticated-only + perm:notifications.read | notifications.read |
| Organizations | CreateOrganization | POST | `/api/v1/orgs/` | protected | authenticated-only |  |
| Organizations | GetOrganization | GET | `/api/v1/orgs/{orgId:guid}` | protected | authenticated-only |  |
| AI | PostAiAutomationAdvice | POST | `/api/v1/orgs/{orgId:guid}/ai/automation-advice` | protected | authenticated-only + perm:ai.execute | ai.execute |
| AI | GetAiDiscussionSummary | GET | `/api/v1/orgs/{orgId:guid}/ai/cases/{caseId:guid}/discussion-summary` | protected | authenticated-only + perm:ai.read | ai.read |
| AI | GetAiCaseExplanation | GET | `/api/v1/orgs/{orgId:guid}/ai/cases/{caseId:guid}/explanation` | protected | authenticated-only + perm:ai.read | ai.read |
| AI | GetAiQcExplanation | GET | `/api/v1/orgs/{orgId:guid}/ai/cases/{caseId:guid}/qc-explanation` | protected | authenticated-only + perm:ai.read | ai.read |
| AI | GetAiFailureExplanation | GET | `/api/v1/orgs/{orgId:guid}/ai/failures` | protected | authenticated-only + perm:ai.read | ai.read |
| AI | GetAiWorkloadSummary | GET | `/api/v1/orgs/{orgId:guid}/ai/workload-summary` | protected | authenticated-only + perm:ai.read | ai.read |
| Analytics | BranchComparison | GET | `/api/v1/orgs/{orgId:guid}/analytics/branches` | protected | authenticated-only + perm:cases.read | cases.read |
| Analytics | ClinicCohorts | GET | `/api/v1/orgs/{orgId:guid}/analytics/clinics` | protected | authenticated-only + perm:crm.read | crm.read |
| CustomerSuccess | CustomerSuccessClinics | GET | `/api/v1/orgs/{orgId:guid}/analytics/customer-success/clinics` | protected | authenticated-only + perm:customer-success.read | customer-success.read |
| CustomerSuccess | CustomerSuccessClinicDetail | GET | `/api/v1/orgs/{orgId:guid}/analytics/customer-success/clinics/{clinicId:guid}` | protected | authenticated-only + perm:customer-success.read | customer-success.read |
| CustomerSuccess | CustomerSuccessDataQuality | GET | `/api/v1/orgs/{orgId:guid}/analytics/customer-success/data-quality` | protected | authenticated-only + perm:customer-success.read | customer-success.read |
| CustomerSuccess | CustomerSuccessOverview | GET | `/api/v1/orgs/{orgId:guid}/analytics/customer-success/overview` | protected | authenticated-only + perm:customer-success.read | customer-success.read |
| CustomerSuccess | CustomerSuccessSegments | GET | `/api/v1/orgs/{orgId:guid}/analytics/customer-success/segments` | protected | authenticated-only + perm:customer-success.read | customer-success.read |
| Analytics | DataQuality | GET | `/api/v1/orgs/{orgId:guid}/analytics/data-quality` | protected | authenticated-only + perm:users.read | users.read |
| Analytics | ExecutiveOverview | GET | `/api/v1/orgs/{orgId:guid}/analytics/executive` | protected | authenticated-only + authenticated-only |  |
| Analytics | FinanceSummary | GET | `/api/v1/orgs/{orgId:guid}/analytics/finance/summary` | protected | authenticated-only + perm:finance.read | finance.read |
| Analytics | MaterialConsumption | GET | `/api/v1/orgs/{orgId:guid}/analytics/material/consumption` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Analytics | MaterialTraceability | GET | `/api/v1/orgs/{orgId:guid}/analytics/material/traceability` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Analytics | MaterialWarehouses | GET | `/api/v1/orgs/{orgId:guid}/analytics/material/warehouses` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Analytics | MetricCatalog | GET | `/api/v1/orgs/{orgId:guid}/analytics/metrics` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | ProductionCycleTimes | GET | `/api/v1/orgs/{orgId:guid}/analytics/production/cycles` | protected | authenticated-only + perm:cases.read | cases.read |
| Analytics | ProductionTasksByState | GET | `/api/v1/orgs/{orgId:guid}/analytics/production/tasks` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Analytics | ProductionThroughput | GET | `/api/v1/orgs/{orgId:guid}/analytics/production/throughput` | protected | authenticated-only + perm:cases.read | cases.read |
| Analytics | QualityNcrBreakdown | GET | `/api/v1/orgs/{orgId:guid}/analytics/quality/ncrs` | protected | authenticated-only + perm:quality.read | quality.read |
| Analytics | ListReports | GET | `/api/v1/orgs/{orgId:guid}/analytics/reports` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | CreateReport | POST | `/api/v1/orgs/{orgId:guid}/analytics/reports` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | RemoveReportSchedule | DELETE | `/api/v1/orgs/{orgId:guid}/analytics/reports/schedules/{scheduleId:guid}` | protected | authenticated-only + perm:reports.schedule | reports.schedule |
| Analytics | EnableReportSchedule | PATCH | `/api/v1/orgs/{orgId:guid}/analytics/reports/schedules/{scheduleId:guid}` | protected | authenticated-only + perm:reports.schedule | reports.schedule |
| Analytics | DeleteReport | DELETE | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | ExecuteReport | POST | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/execute` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | ExportReport | GET | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/export` | protected | authenticated-only + perm:reports.export | reports.export |
| Analytics | ReportRuns | GET | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/runs` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | ReportRunArtifact | GET | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/runs/{runId:guid}` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | ReportSchedules | GET | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/schedules` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | ScheduleReport | POST | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/schedules` | protected | authenticated-only + perm:reports.schedule | reports.schedule |
| Analytics | ShareReport | POST | `/api/v1/orgs/{orgId:guid}/analytics/reports/{reportId:guid}/share` | protected | authenticated-only + perm:reports.view | reports.view |
| Analytics | SupplierVolumes | GET | `/api/v1/orgs/{orgId:guid}/analytics/suppliers` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Assets | SearchAssets | GET | `/api/v1/orgs/{orgId:guid}/assets` | protected | authenticated-only + perm:assets.read | assets.read |
| Organizations | QueryAudit | GET | `/api/v1/orgs/{orgId:guid}/audit` | protected | authenticated-only + perm:audit.read | audit.read |
| Organizations | ExportAudit | GET | `/api/v1/orgs/{orgId:guid}/audit/export` | protected | authenticated-only + perm:audit.export | audit.export |
| Automation | AutomationCatalog | GET | `/api/v1/orgs/{orgId:guid}/automation-catalog` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | GetAutomationExecution | GET | `/api/v1/orgs/{orgId:guid}/automation-executions/{executionId:guid}` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | CancelAutomationExecution | POST | `/api/v1/orgs/{orgId:guid}/automation-executions/{executionId:guid}/cancel` | protected | authenticated-only + perm:automation.disable | automation.disable |
| Automation | RetryAutomationExecution | POST | `/api/v1/orgs/{orgId:guid}/automation-executions/{executionId:guid}/retry` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | ListAutomations | GET | `/api/v1/orgs/{orgId:guid}/automations` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | CreateAutomation | POST | `/api/v1/orgs/{orgId:guid}/automations` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | GenerateAutomationDraft | POST | `/api/v1/orgs/{orgId:guid}/automations/ai/draft` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | DeleteAutomation | DELETE | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | GetAutomation | GET | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | Automation_disable | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/disable` | protected | authenticated-only + perm:automation.disable | automation.disable |
| Automation | UpdateAutomationDraft | PATCH | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/draft` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | Automation_enable | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/enable` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | ExecuteAutomation | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/execute` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | ListAutomationExecutions | GET | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/executions` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | Automation_pause | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/pause` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | Automation_resume | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/resume` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | Automation_retire | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/retire` | protected | authenticated-only + perm:automation.disable | automation.disable |
| Automation | SimulateAutomation | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/simulate` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | SubmitAutomation | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/submit` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Automation | ValidateAutomation | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/validate` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | CompareAutomationVersions | GET | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/versions/compare` | protected | authenticated-only + perm:automation.read | automation.read |
| Automation | DecideAutomation | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/versions/{versionId:guid}/decision` | protected | authenticated-only + perm:automation.approve-gate | automation.approve-gate |
| Automation | PublishAutomation | POST | `/api/v1/orgs/{orgId:guid}/automations/{automationId:guid}/versions/{versionId:guid}/publish` | protected | authenticated-only + perm:automation.manage | automation.manage |
| Organizations | ListBranches | GET | `/api/v1/orgs/{orgId:guid}/branches` | protected | authenticated-only |  |
| Organizations | CreateBranch | POST | `/api/v1/orgs/{orgId:guid}/branches` | protected | authenticated-only + perm:branches.manage | branches.manage |
| Organizations | UpdateBranch | PUT | `/api/v1/orgs/{orgId:guid}/branches/{branchId:guid}` | protected | authenticated-only + perm:branches.manage | branches.manage |
| Organizations | DeactivateBranch | PATCH | `/api/v1/orgs/{orgId:guid}/branches/{branchId:guid}/deactivate` | protected | authenticated-only + perm:branches.manage | branches.manage |
| Organizations | ReactivateBranch | PATCH | `/api/v1/orgs/{orgId:guid}/branches/{branchId:guid}/reactivate` | protected | authenticated-only + perm:branches.manage | branches.manage |
| Branding | GetBrandingDraft | GET | `/api/v1/orgs/{orgId:guid}/branding` | protected | authenticated-only + perm:branding.read | branding.read |
| Branding | ListBrandingDomains | GET | `/api/v1/orgs/{orgId:guid}/branding/domains` | protected | authenticated-only + perm:branding.read | branding.read |
| Branding | AddBrandingDomain | POST | `/api/v1/orgs/{orgId:guid}/branding/domains` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | RemoveBrandingDomain | DELETE | `/api/v1/orgs/{orgId:guid}/branding/domains/{domainId:guid}` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | ActivateBrandingDomain | POST | `/api/v1/orgs/{orgId:guid}/branding/domains/{domainId:guid}/activate` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | DisableBrandingDomain | POST | `/api/v1/orgs/{orgId:guid}/branding/domains/{domainId:guid}/disable` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | VerifyBrandingDomain | POST | `/api/v1/orgs/{orgId:guid}/branding/domains/{domainId:guid}/verify` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | UpdateBrandingDraft | PUT | `/api/v1/orgs/{orgId:guid}/branding/draft` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | PreviewBrandedEmail | GET | `/api/v1/orgs/{orgId:guid}/branding/email/preview` | protected | authenticated-only + perm:branding.read | branding.read |
| Branding | UploadBrandingLogo | POST | `/api/v1/orgs/{orgId:guid}/branding/logos` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | RemoveBrandingLogo | DELETE | `/api/v1/orgs/{orgId:guid}/branding/logos/{variant}` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | DownloadBrandingDraftLogo | GET | `/api/v1/orgs/{orgId:guid}/branding/logos/{variant}/content` | protected | authenticated-only + perm:branding.read | branding.read |
| Branding | ListBrandingPublications | GET | `/api/v1/orgs/{orgId:guid}/branding/publications` | protected | authenticated-only + perm:branding.read | branding.read |
| Branding | PublishBranding | POST | `/api/v1/orgs/{orgId:guid}/branding/publish` | protected | authenticated-only + perm:branding.manage | branding.manage |
| Branding | ValidateBrandingDraft | POST | `/api/v1/orgs/{orgId:guid}/branding/validate` | protected | authenticated-only + perm:branding.read | branding.read |
| Cases | SearchCases | GET | `/api/v1/orgs/{orgId:guid}/cases` | protected | authenticated-only + perm:cases.read | cases.read |
| Cases | CreateCase | POST | `/api/v1/orgs/{orgId:guid}/cases` | protected | authenticated-only + perm:cases.create | cases.create |
| CaseTracking | SetCaseAssetPortalVisibility | PUT | `/api/v1/orgs/{orgId:guid}/cases/{caseId:guid}/assets/{assetId:guid}/portal-visibility` | protected | authenticated-only + perm:assets.share | assets.share |
| Commercial | CaseCommercialPreview | GET | `/api/v1/orgs/{orgId:guid}/cases/{caseId:guid}/commercial-preview` | protected | authenticated-only + perm:finance.read + perm:pricing.read | finance.read, pricing.read |
| CasePresentation | CasePresentationInternal | GET | `/api/v1/orgs/{orgId:guid}/cases/{caseId:guid}/presentation` | protected | authenticated-only + perm:cases.read | cases.read |
| Shipments | ListCaseShipments | GET | `/api/v1/orgs/{orgId:guid}/cases/{caseId:guid}/shipments` | protected | authenticated-only + perm:shipping.read | shipping.read |
| CaseTracking | InternalCaseTracking | GET | `/api/v1/orgs/{orgId:guid}/cases/{caseId:guid}/tracking` | protected | authenticated-only + perm:cases.read | cases.read |
| Workflow | StartWorkflowInstance | POST | `/api/v1/orgs/{orgId:guid}/cases/{caseId:guid}/workflow-instances` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| CrmCatalog | SearchCatalogItems | GET | `/api/v1/orgs/{orgId:guid}/catalog/items` | protected | authenticated-only + perm:catalog.read | catalog.read |
| CrmCatalog | CreateCatalogItem | POST | `/api/v1/orgs/{orgId:guid}/catalog/items` | protected | authenticated-only + perm:catalog.manage | catalog.manage |
| CrmCatalog | SearchClinics | GET | `/api/v1/orgs/{orgId:guid}/clinics` | protected | authenticated-only + perm:crm.read | crm.read |
| CrmCatalog | CreateClinic | POST | `/api/v1/orgs/{orgId:guid}/clinics` | protected | authenticated-only + perm:crm.write | crm.write |
| Enterprise | ListClinicAgreements | GET | `/api/v1/orgs/{orgId:guid}/clinics/{clinicId:guid}/agreements` | protected | authenticated-only + perm:crm.read | crm.read |
| Enterprise | CreateClinicAgreement | POST | `/api/v1/orgs/{orgId:guid}/clinics/{clinicId:guid}/agreements` | protected | authenticated-only + perm:crm.write | crm.write |
| Finance | ClinicStatement | GET | `/api/v1/orgs/{orgId:guid}/clinics/{clinicId:guid}/statement` | protected | authenticated-only + perm:finance.read | finance.read |
| Commercial | ListApprovalPolicies | GET | `/api/v1/orgs/{orgId:guid}/commercial/approval-policies` | protected | authenticated-only + perm:pricing.read + perm:pricing.approve | pricing.read, pricing.approve |
| Commercial | CreateApprovalPolicy | POST | `/api/v1/orgs/{orgId:guid}/commercial/approval-policies` | protected | authenticated-only + perm:pricing.approve | pricing.approve |
| Commercial | ListCommercialApprovals | GET | `/api/v1/orgs/{orgId:guid}/commercial/approvals` | protected | authenticated-only + perm:pricing.read + perm:pricing.approve | pricing.read, pricing.approve |
| Commercial | ListAssignments | GET | `/api/v1/orgs/{orgId:guid}/commercial/assignments` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | CreateAssignment | POST | `/api/v1/orgs/{orgId:guid}/commercial/assignments` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | ListCommercialContracts | GET | `/api/v1/orgs/{orgId:guid}/commercial/contracts` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | CreateCommercialContract | POST | `/api/v1/orgs/{orgId:guid}/commercial/contracts` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | ListCommercialDiscounts | GET | `/api/v1/orgs/{orgId:guid}/commercial/discounts` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | CreateCommercialDiscount | POST | `/api/v1/orgs/{orgId:guid}/commercial/discounts` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | CommercialEvaluate | POST | `/api/v1/orgs/{orgId:guid}/commercial/evaluate` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | CommercialPriceHistory | GET | `/api/v1/orgs/{orgId:guid}/commercial/history` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | ListNegotiations | GET | `/api/v1/orgs/{orgId:guid}/commercial/negotiations` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | ProposeNegotiation | POST | `/api/v1/orgs/{orgId:guid}/commercial/negotiations` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | ListPriceChanges | GET | `/api/v1/orgs/{orgId:guid}/commercial/price-changes` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | CreatePriceChange | POST | `/api/v1/orgs/{orgId:guid}/commercial/price-changes` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | ListCommercialRules | GET | `/api/v1/orgs/{orgId:guid}/commercial/rules` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Commercial | CreateCommercialRule | POST | `/api/v1/orgs/{orgId:guid}/commercial/rules` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Commercial | CommercialSimulate | POST | `/api/v1/orgs/{orgId:guid}/commercial/simulate` | protected | authenticated-only + perm:pricing.read | pricing.read |
| Copilot | AskCopilot | POST | `/api/v1/orgs/{orgId:guid}/copilot/ask` | protected | authenticated-only + perm:ai.read | ai.read |
| Copilot | GetCopilotCapabilities | GET | `/api/v1/orgs/{orgId:guid}/copilot/capabilities` | protected | authenticated-only + perm:ai.read | ai.read |
| Copilot | PostCopilotFeedback | POST | `/api/v1/orgs/{orgId:guid}/copilot/feedback` | protected | authenticated-only + perm:ai.read | ai.read |
| Customer | ListCustomerAccounts | GET | `/api/v1/orgs/{orgId:guid}/customer-accounts` | protected | authenticated-only + perm:crm.read | crm.read |
| Customer | CustomerMetrics | GET | `/api/v1/orgs/{orgId:guid}/customer-metrics` | protected | authenticated-only + perm:crm.read | crm.read |
| Cases | DashboardCaseFlow | GET | `/api/v1/orgs/{orgId:guid}/dashboard/case-flow` | protected | authenticated-only + perm:cases.read | cases.read |
| Documents | ListDocuments | GET | `/api/v1/orgs/{orgId:guid}/documents` | protected | authenticated-only + perm:assets.read | assets.read |
| Documents | UploadDocument | POST | `/api/v1/orgs/{orgId:guid}/documents` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Documents | DocumentProcessingQueue | GET | `/api/v1/orgs/{orgId:guid}/documents/processing-queue` | protected | authenticated-only + perm:assets.read | assets.read |
| Documents | SearchDocuments | POST | `/api/v1/orgs/{orgId:guid}/documents/search` | protected | authenticated-only + perm:assets.read | assets.read |
| Documents | DocumentStats | GET | `/api/v1/orgs/{orgId:guid}/documents/stats` | protected | authenticated-only + perm:assets.read | assets.read |
| Documents | DocumentVerificationQueue | GET | `/api/v1/orgs/{orgId:guid}/documents/verification-queue` | protected | authenticated-only + perm:knowledge.verify | knowledge.verify |
| Enterprise | BranchCapacitySummary | GET | `/api/v1/orgs/{orgId:guid}/enterprise/branch-capacity` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Enterprise | BranchFinanceSummary | GET | `/api/v1/orgs/{orgId:guid}/enterprise/branch-finance` | protected | authenticated-only + perm:finance.read | finance.read |
| Enterprise | ListPendingBranchTransfers | GET | `/api/v1/orgs/{orgId:guid}/enterprise/branch-transfers/pending` | protected | authenticated-only + perm:cases.read | cases.read |
| Enterprise | EnterpriseOverview | GET | `/api/v1/orgs/{orgId:guid}/enterprise/overview` | protected | authenticated-only + authenticated-only |  |
| Enterprise | SearchWorkcells | GET | `/api/v1/orgs/{orgId:guid}/enterprise/workcells` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Enterprise | CreateWorkcell | POST | `/api/v1/orgs/{orgId:guid}/enterprise/workcells` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment | ListEquipment | GET | `/api/v1/orgs/{orgId:guid}/equipment` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment | RegisterEquipment | POST | `/api/v1/orgs/{orgId:guid}/equipment` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | GetEquipmentCenterOverview | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment Intelligence Center | ListEquipmentCenterCalibrations | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/calibrations` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment Intelligence Center | ReviewEquipmentCalibration | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/calibrations/{calibrationId:guid}/review` | protected | authenticated-only + perm:equipment.calibrate.approve | equipment.calibrate.approve |
| Equipment Intelligence Center | SetEquipmentCapabilityApproval | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/capabilities/{capabilityId:guid}/approval` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | ExpireEquipmentCapability | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/capabilities/{capabilityId:guid}/expire` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | RecordEquipmentChecklistResult | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/checklist/{checklistItemId:guid}/result` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Equipment Intelligence Center | EndEquipmentDowntime | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/downtime/{downtimeId:guid}/end` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | ExtendEquipmentDowntime | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/downtime/{downtimeId:guid}/extend` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | RegisterCenterEquipment | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | GetEquipmentCenterDetail | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment Intelligence Center | UpdateCenterEquipment | PUT | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | RecordEquipmentCenterCalibration | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/calibrations` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | AddEquipmentCapability | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/capabilities` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | CommissionEquipment | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/commission` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | StartEquipmentDowntime | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/downtime` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | EvaluateEquipmentEligibility | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/eligibility` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment Intelligence Center | ReportEquipmentIncident | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/incidents` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | RelocateEquipment | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/relocate` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | ApplyEquipmentRestriction | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/restrictions` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | RetireCenterEquipment | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/retire` | protected | authenticated-only + perm:equipment.retire | equipment.retire |
| Equipment Intelligence Center | DecideEquipmentReturnToService | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/return-to-service` | protected | authenticated-only + perm:equipment.return-to-service | equipment.return-to-service |
| Equipment Intelligence Center | CreateEquipmentWorkOrder | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/work-orders` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | AssignEquipmentWorkcell | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/equipment/{equipmentId:guid}/workcell` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | ListEquipmentCenterIncidents | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/incidents` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment Intelligence Center | AssignEquipmentIncident | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/incidents/{incidentId:guid}/assign` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | ConfirmEquipmentIncidentCause | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/incidents/{incidentId:guid}/cause` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | SetEquipmentIncidentDiagnosis | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/incidents/{incidentId:guid}/diagnosis` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | SetEquipmentIncidentStatus | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/incidents/{incidentId:guid}/status` | protected | authenticated-only + perm:downtime.record | downtime.record |
| Equipment Intelligence Center | SearchEquipmentCenterRegistry | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/registry` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment Intelligence Center | ReleaseEquipmentRestriction | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/restrictions/{restrictionId:guid}/release` | protected | authenticated-only + perm:equipment.manage | equipment.manage |
| Equipment Intelligence Center | GetEquipmentSchedulingResources | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/scheduling-resources` | protected | authenticated-only + perm:equipment.read + perm:scheduling.read | equipment.read, scheduling.read |
| Equipment Intelligence Center | ListEquipmentCenterWorkOrders | GET | `/api/v1/orgs/{orgId:guid}/equipment-center/work-orders` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment Intelligence Center | AssignEquipmentWorkOrder | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/work-orders/{orderId:guid}/assign` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Equipment Intelligence Center | BlockEquipmentWorkOrder | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/work-orders/{orderId:guid}/block` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Equipment Intelligence Center | AddEquipmentChecklistItem | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/work-orders/{orderId:guid}/checklist` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Equipment Intelligence Center | CompleteEquipmentWorkOrder | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/work-orders/{orderId:guid}/complete` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Equipment Intelligence Center | AddEquipmentMaintenancePart | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/work-orders/{orderId:guid}/parts` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Equipment Intelligence Center | StartEquipmentWorkOrder | POST | `/api/v1/orgs/{orgId:guid}/equipment-center/work-orders/{orderId:guid}/start` | protected | authenticated-only + perm:maintenance.execute | maintenance.execute |
| Exceptions | ListExceptions | GET | `/api/v1/orgs/{orgId:guid}/exceptions` | protected | authenticated-only + authenticated-only |  |
| Production Execution | GetProductionExecutionExceptions | GET | `/api/v1/orgs/{orgId:guid}/execution-center/exceptions` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production Execution | GetProductionExecutionOverview | GET | `/api/v1/orgs/{orgId:guid}/execution-center/overview` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production Execution | GetProductionExecutionQueue | GET | `/api/v1/orgs/{orgId:guid}/execution-center/queue` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production Execution | GetProductionTaskReadiness | GET | `/api/v1/orgs/{orgId:guid}/execution-center/readiness/tasks/{taskId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production Execution | RevalidateProductionTaskReadiness | POST | `/api/v1/orgs/{orgId:guid}/execution-center/readiness/tasks/{taskId:guid}/revalidate` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production Execution | GetProductionExecutionWorkspace | GET | `/api/v1/orgs/{orgId:guid}/execution-center/workspace/tasks/{taskId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Assets | UploadAsset | POST | `/api/v1/orgs/{orgId:guid}/files` | protected | authenticated-only + perm:assets.upload | assets.upload |
| Finance | FinanceForecast | GET | `/api/v1/orgs/{orgId:guid}/finance/forecast` | protected | authenticated-only + perm:finance.read | finance.read |
| ProductionForecasting | ForecastIndividualCandidates | GET | `/api/v1/orgs/{orgId:guid}/forecasting/candidates` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastCoverage | GET | `/api/v1/orgs/{orgId:guid}/forecasting/coverage` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastDelayRisk | GET | `/api/v1/orgs/{orgId:guid}/forecasting/delay-risk` | protected | authenticated-only + perm:tasks.read + perm:cases.read | tasks.read, cases.read |
| ProductionForecasting | RecordForecastFeedback | POST | `/api/v1/orgs/{orgId:guid}/forecasting/feedback` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastIndividualTask | POST | `/api/v1/orgs/{orgId:guid}/forecasting/individual/{taskId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastIndividualHistory | GET | `/api/v1/orgs/{orgId:guid}/forecasting/individual/{taskId:guid}/history` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastModels | GET | `/api/v1/orgs/{orgId:guid}/forecasting/models` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastMonitoring | GET | `/api/v1/orgs/{orgId:guid}/forecasting/monitoring` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastPermissions | GET | `/api/v1/orgs/{orgId:guid}/forecasting/permissions` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastReadiness | GET | `/api/v1/orgs/{orgId:guid}/forecasting/readiness` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ListForecastRuns | GET | `/api/v1/orgs/{orgId:guid}/forecasting/runs` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | GenerateForecastRun | POST | `/api/v1/orgs/{orgId:guid}/forecasting/runs` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | GetForecastRun | GET | `/api/v1/orgs/{orgId:guid}/forecasting/runs/{runId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ListForecastScenarios | GET | `/api/v1/orgs/{orgId:guid}/forecasting/scenarios` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | SaveForecastScenario | POST | `/api/v1/orgs/{orgId:guid}/forecasting/scenarios` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | RunForecastScenario | POST | `/api/v1/orgs/{orgId:guid}/forecasting/scenarios/run` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastSummary | GET | `/api/v1/orgs/{orgId:guid}/forecasting/summary` | protected | authenticated-only + perm:tasks.read | tasks.read |
| ProductionForecasting | ForecastWorkcells | GET | `/api/v1/orgs/{orgId:guid}/forecasting/workcells` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Governance | ListChanges | GET | `/api/v1/orgs/{orgId:guid}/governance/changes` | protected | authenticated-only + perm:users.read | users.read |
| Governance | CreateChange | POST | `/api/v1/orgs/{orgId:guid}/governance/changes` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | TransitionChange | POST | `/api/v1/orgs/{orgId:guid}/governance/changes/{changeId:guid}/transition` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | ListControls | GET | `/api/v1/orgs/{orgId:guid}/governance/controls` | protected | authenticated-only + perm:users.read | users.read |
| Governance | RecordControl | POST | `/api/v1/orgs/{orgId:guid}/governance/controls` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | ListDataRequests | GET | `/api/v1/orgs/{orgId:guid}/governance/data-requests` | protected | authenticated-only + perm:users.read | users.read |
| Governance | IntakeDataRequest | POST | `/api/v1/orgs/{orgId:guid}/governance/data-requests` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | GovernanceEvidence | GET | `/api/v1/orgs/{orgId:guid}/governance/evidence` | protected | authenticated-only + perm:users.read | users.read |
| Governance | ListIncidents | GET | `/api/v1/orgs/{orgId:guid}/governance/incidents` | protected | authenticated-only + perm:users.read | users.read |
| Governance | ReportIncident | POST | `/api/v1/orgs/{orgId:guid}/governance/incidents` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | SetIncidentStatus | POST | `/api/v1/orgs/{orgId:guid}/governance/incidents/{incidentId:guid}/status` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | ListPrivacyInventory | GET | `/api/v1/orgs/{orgId:guid}/governance/privacy` | protected | authenticated-only + perm:users.read | users.read |
| Governance | RecordPrivacyItem | POST | `/api/v1/orgs/{orgId:guid}/governance/privacy` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | ListRetentionPolicies | GET | `/api/v1/orgs/{orgId:guid}/governance/retention` | protected | authenticated-only + perm:users.read | users.read |
| Governance | SetRetentionPolicy | POST | `/api/v1/orgs/{orgId:guid}/governance/retention` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | ListReviews | GET | `/api/v1/orgs/{orgId:guid}/governance/reviews` | protected | authenticated-only + perm:users.read | users.read |
| Governance | OpenReview | POST | `/api/v1/orgs/{orgId:guid}/governance/reviews` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | ListRisks | GET | `/api/v1/orgs/{orgId:guid}/governance/risks` | protected | authenticated-only + perm:users.read | users.read |
| Governance | CreateRisk | POST | `/api/v1/orgs/{orgId:guid}/governance/risks` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | SetRiskStatus | POST | `/api/v1/orgs/{orgId:guid}/governance/risks/{riskId:guid}/status` | protected | authenticated-only + perm:users.manage | users.manage |
| Governance | GetGovernanceScope | GET | `/api/v1/orgs/{orgId:guid}/governance/scope` | protected | authenticated-only + perm:users.read | users.read |
| Governance | DeclareGovernanceScope | POST | `/api/v1/orgs/{orgId:guid}/governance/scope` | protected | authenticated-only + perm:organization.manage | organization.manage |
| Governance | ListRegulatorySources | GET | `/api/v1/orgs/{orgId:guid}/governance/sources` | protected | authenticated-only + perm:users.read | users.read |
| Governance | RecordRegulatorySource | POST | `/api/v1/orgs/{orgId:guid}/governance/sources` | protected | authenticated-only + perm:users.manage | users.manage |
| Imports | ListImportJobs | GET | `/api/v1/orgs/{orgId:guid}/imports` | protected | authenticated-only + perm:catalog.read | catalog.read |
| Imports | UploadCatalogImport | POST | `/api/v1/orgs/{orgId:guid}/imports/catalog` | protected | authenticated-only + perm:catalog.manage | catalog.manage |
| CaseIntake | ListIntakeQueue | GET | `/api/v1/orgs/{orgId:guid}/intake` | protected | authenticated-only + perm:cases.read | cases.read |
| CaseIntake | GetIntakeDetail | GET | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}` | protected | authenticated-only + perm:cases.read | cases.read |
| CaseIntake | AcceptIntake | POST | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/accept` | protected | authenticated-only + perm:orders.approve | orders.approve |
| CaseIntake | AnalyzeIntake | POST | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/analyze` | protected | authenticated-only + perm:cases.update | cases.update |
| CaseIntake | ApplyIntakeCorrections | POST | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/apply` | protected | authenticated-only + perm:cases.update | cases.update |
| CaseIntake | ReviewIntakeCandidate | POST | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/candidates/{candidateId:guid}/review` | protected | authenticated-only + perm:cases.update | cases.update |
| CaseIntake | ResolveIntakeClarification | POST | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/clarifications/{id:guid}/resolve` | protected | authenticated-only + perm:cases.update | cases.update |
| CaseIntake | CreateIntakeClarification | POST | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/clarify` | protected | authenticated-only + perm:cases.update | cases.update |
| CaseIntake | RejectIntake | POST | `/api/v1/orgs/{orgId:guid}/intake/{caseId:guid}/reject` | protected | authenticated-only + perm:orders.approve | orders.approve |
| Integration | SearchConnectors | GET | `/api/v1/orgs/{orgId:guid}/integration/connectors` | protected | authenticated-only + perm:integrations.read | integrations.read |
| Integration | RegisterConnector | POST | `/api/v1/orgs/{orgId:guid}/integration/connectors` | protected | authenticated-only + perm:integrations.manage | integrations.manage |
| Integration | ListIntegrationJobs | GET | `/api/v1/orgs/{orgId:guid}/integration/jobs` | protected | authenticated-only + perm:integrations.read | integrations.read |
| Integration | SubmitIntegrationJob | POST | `/api/v1/orgs/{orgId:guid}/integration/jobs` | protected | authenticated-only + perm:integrations.manage | integrations.manage |
| Integration | ListExchangePackages | GET | `/api/v1/orgs/{orgId:guid}/integration/packages` | protected | authenticated-only + perm:integrations.read | integrations.read |
| Integration | CreateExportPackage | POST | `/api/v1/orgs/{orgId:guid}/integration/packages/export` | protected | authenticated-only + perm:integrations.manage | integrations.manage |
| Integration | ValidateImportPackage | POST | `/api/v1/orgs/{orgId:guid}/integration/packages/validate-import` | protected | authenticated-only + perm:imports.execute | imports.execute |
| Smart Inventory | SearchInventoryConversions | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/conversions` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | ApproveInventoryConversion | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/conversions/{conversionId:guid}/approve` | protected | authenticated-only + perm:inventory.count.approve | inventory.count.approve |
| Smart Inventory | RejectInventoryConversion | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/conversions/{conversionId:guid}/reject` | protected | authenticated-only + perm:inventory.count.approve | inventory.count.approve |
| Smart Inventory | SearchInventoryCounts | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/counts` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | CreateInventoryCount | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/counts` | protected | authenticated-only + perm:inventory.count.perform | inventory.count.perform |
| Smart Inventory | GetInventoryCount | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/counts/{countId:guid}` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | ApproveInventoryCount | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/counts/{countId:guid}/approve` | protected | authenticated-only + perm:inventory.count.approve | inventory.count.approve |
| Smart Inventory | CancelInventoryCount | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/counts/{countId:guid}/cancel` | protected | authenticated-only + perm:inventory.count.perform | inventory.count.perform |
| Smart Inventory | RecordInventoryCountLine | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/counts/{countId:guid}/lines/{lineId:guid}/record` | protected | authenticated-only + perm:inventory.count.perform | inventory.count.perform |
| Smart Inventory | StartInventoryCount | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/counts/{countId:guid}/start` | protected | authenticated-only + perm:inventory.count.perform | inventory.count.perform |
| Smart Inventory | SubmitInventoryCount | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/counts/{countId:guid}/submit` | protected | authenticated-only + perm:inventory.count.perform | inventory.count.perform |
| Smart Inventory | SearchMaterialIssues | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/issues` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | IssueMaterial | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/issues` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Smart Inventory | GetMaterialIssue | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/issues/{issueId:guid}` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | RecordMaterialConsumption | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/issues/{issueId:guid}/consumption` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Smart Inventory | ReturnMaterial | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/issues/{issueId:guid}/return` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Smart Inventory | WasteIssuedMaterial | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/issues/{issueId:guid}/waste` | protected | authenticated-only + perm:inventory.consume | inventory.consume |
| Smart Inventory | ListInventoryConversions | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/items/{itemId:guid}/conversions` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | CreateInventoryConversion | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/items/{itemId:guid}/conversions` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Smart Inventory | CreateInventoryHierarchyLocation | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/locations` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Smart Inventory | GetInventoryLocationTree | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/locations/tree` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | SearchInventoryLots | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/lots` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | ReceiveInventoryLot | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/receive` | protected | authenticated-only + perm:inventory.receive | inventory.receive |
| Smart Inventory | GetInventoryLot | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | AcceptInventoryLot | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/accept` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Smart Inventory | ListInventoryLotDisposals | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/disposals` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | DisposeInventoryLot | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/dispose` | protected | authenticated-only + perm:inventory.adjust | inventory.adjust |
| Smart Inventory | InventoryLotImpact | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/impact` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | QuarantineInventoryLot | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/quarantine` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Smart Inventory | RejectInventoryLot | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/reject` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Smart Inventory | ReleaseInventoryLot | POST | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/release` | protected | authenticated-only + perm:quality.override | quality.override |
| Smart Inventory | TraceInventoryLotBackward | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/trace/backward` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | TraceInventoryLotForward | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/lots/{lotId:guid}/trace/forward` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | GetInventoryCenterOverview | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/overview` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Smart Inventory | GetInventoryShortages | GET | `/api/v1/orgs/{orgId:guid}/inventory-center/shortages` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | AdjustStock | POST | `/api/v1/orgs/{orgId:guid}/inventory/adjustments` | protected | authenticated-only + perm:inventory.adjust | inventory.adjust |
| Inventory | InventoryBalances | GET | `/api/v1/orgs/{orgId:guid}/inventory/balances` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | InventoryDemandOutlook | GET | `/api/v1/orgs/{orgId:guid}/inventory/demand` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | SearchInventoryItems | GET | `/api/v1/orgs/{orgId:guid}/inventory/items` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | CreateInventoryItem | POST | `/api/v1/orgs/{orgId:guid}/inventory/items` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Inventory | ListStockLocations | GET | `/api/v1/orgs/{orgId:guid}/inventory/locations` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | CreateStockLocation | POST | `/api/v1/orgs/{orgId:guid}/inventory/locations` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Enterprise | CreateStockLocationFull | POST | `/api/v1/orgs/{orgId:guid}/inventory/locations/full` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Inventory | UpdateStockLocation | PUT | `/api/v1/orgs/{orgId:guid}/inventory/locations/{id:guid}` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Inventory | DeactivateStockLocation | POST | `/api/v1/orgs/{orgId:guid}/inventory/locations/{id:guid}/deactivate` | protected | authenticated-only + perm:inventory.item.manage | inventory.item.manage |
| Inventory | TraceLotUsage | GET | `/api/v1/orgs/{orgId:guid}/inventory/lots/usage` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | ListStockMovements | GET | `/api/v1/orgs/{orgId:guid}/inventory/movements` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | OpenStockBalance | POST | `/api/v1/orgs/{orgId:guid}/inventory/opening` | protected | authenticated-only + perm:inventory.receive | inventory.receive |
| Inventory | ReceiveStock | POST | `/api/v1/orgs/{orgId:guid}/inventory/receipts` | protected | authenticated-only + perm:inventory.receive | inventory.receive |
| Inventory | SearchReservations | GET | `/api/v1/orgs/{orgId:guid}/inventory/reservations` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Inventory | ReserveStock | POST | `/api/v1/orgs/{orgId:guid}/inventory/reservations` | protected | authenticated-only + perm:inventory.reserve | inventory.reserve |
| Inventory | TransferStock | POST | `/api/v1/orgs/{orgId:guid}/inventory/transfers` | protected | authenticated-only + perm:inventory.adjust | inventory.adjust |
| Organizations | ListInvitations | GET | `/api/v1/orgs/{orgId:guid}/invitations` | protected | authenticated-only + perm:users.invite | users.invite |
| Organizations | InviteMember | POST | `/api/v1/orgs/{orgId:guid}/invitations` | protected | authenticated-only + perm:users.invite | users.invite |
| Finance | SearchInvoices | GET | `/api/v1/orgs/{orgId:guid}/invoices` | protected | authenticated-only + perm:finance.read | finance.read |
| Finance | CreateInvoice | POST | `/api/v1/orgs/{orgId:guid}/invoices` | protected | authenticated-only + perm:finance.invoice.issue | finance.invoice.issue |
| OrgStructure | ListJobPositions | GET | `/api/v1/orgs/{orgId:guid}/job-positions` | protected | authenticated-only + perm:org.structure.read | org.structure.read |
| OrgStructure | CreateJobPosition | POST | `/api/v1/orgs/{orgId:guid}/job-positions` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| OrgStructure | UpdateJobPosition | PATCH | `/api/v1/orgs/{orgId:guid}/job-positions/{positionId:guid}` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| Knowledge Assistant | AskKnowledgeAssistant | POST | `/api/v1/orgs/{orgId:guid}/knowledge-assistant/ask` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge Assistant | KnowledgeAssistantCapabilities | GET | `/api/v1/orgs/{orgId:guid}/knowledge-assistant/capabilities` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge Assistant | ResolveKnowledgeCitation | GET | `/api/v1/orgs/{orgId:guid}/knowledge-assistant/citations/{citationId}` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge Assistant | CompareKnowledgeRevisions | POST | `/api/v1/orgs/{orgId:guid}/knowledge-assistant/compare` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge Assistant | SubmitKnowledgeFeedback | POST | `/api/v1/orgs/{orgId:guid}/knowledge-assistant/feedback` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge Assistant | SearchKnowledgeAssistant | POST | `/api/v1/orgs/{orgId:guid}/knowledge-assistant/search` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | KnowledgeContext | GET | `/api/v1/orgs/{orgId:guid}/knowledge/context` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | SearchTechDocs | GET | `/api/v1/orgs/{orgId:guid}/knowledge/documents` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | CreateTechDoc | POST | `/api/v1/orgs/{orgId:guid}/knowledge/documents` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | SearchManufacturers | GET | `/api/v1/orgs/{orgId:guid}/knowledge/manufacturers` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | CreateManufacturer | POST | `/api/v1/orgs/{orgId:guid}/knowledge/manufacturers` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | ListProductsByManufacturer | GET | `/api/v1/orgs/{orgId:guid}/knowledge/manufacturers/{manufacturerId:guid}/products` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | SearchKnowledgeProducts | GET | `/api/v1/orgs/{orgId:guid}/knowledge/products` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | CreateKnowledgeProduct | POST | `/api/v1/orgs/{orgId:guid}/knowledge/products` | protected | authenticated-only + perm:knowledge.manage | knowledge.manage |
| Knowledge | KnowledgeSearch | GET | `/api/v1/orgs/{orgId:guid}/knowledge/search` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Knowledge | TechDocVerificationQueue | GET | `/api/v1/orgs/{orgId:guid}/knowledge/verification-queue` | protected | authenticated-only + perm:knowledge.read | knowledge.read |
| Organizations | ListLeaveRequests | GET | `/api/v1/orgs/{orgId:guid}/leave-requests` | protected | authenticated-only |  |
| Organizations | CreateLeaveRequest | POST | `/api/v1/orgs/{orgId:guid}/leave-requests` | protected | authenticated-only |  |
| Equipment | ListMaintenanceOrders | GET | `/api/v1/orgs/{orgId:guid}/maintenance` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Equipment | ListOverdueMaintenance | GET | `/api/v1/orgs/{orgId:guid}/maintenance/overdue` | protected | authenticated-only + perm:equipment.read | equipment.read |
| Supply | MaterialAvailability | GET | `/api/v1/orgs/{orgId:guid}/material-availability` | protected | authenticated-only + perm:inventory.read | inventory.read |
| Organizations | ListMembers | GET | `/api/v1/orgs/{orgId:guid}/members` | protected | authenticated-only + perm:users.read | users.read |
| OrgStructure | EndMembershipPosition | DELETE | `/api/v1/orgs/{orgId:guid}/members/positions/{membershipPositionId:guid}` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| OrgStructure | ListMembershipPositions | GET | `/api/v1/orgs/{orgId:guid}/members/{membershipId:guid}/positions` | protected | authenticated-only + perm:org.structure.read | org.structure.read |
| OrgStructure | AssignMembershipPosition | POST | `/api/v1/orgs/{orgId:guid}/members/{membershipId:guid}/positions` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| RoleContext | GetRoleContext | GET | `/api/v1/orgs/{orgId:guid}/members/{membershipId:guid}/role-context` | protected | authenticated-only |  |
| RoleContext | SetRoleContext | PUT | `/api/v1/orgs/{orgId:guid}/members/{membershipId:guid}/role-context` | protected | authenticated-only |  |
| RoleContext | ListMemberRoles | GET | `/api/v1/orgs/{orgId:guid}/members/{membershipId:guid}/roles` | protected | authenticated-only |  |
| CrmCatalog | OnboardingOverview | GET | `/api/v1/orgs/{orgId:guid}/onboarding` | protected | authenticated-only + perm:crm.read | crm.read |
| Onboarding | GetOnboardingChecklist | GET | `/api/v1/orgs/{orgId:guid}/onboarding-checklist` | protected | authenticated-only + perm:organization.manage | organization.manage |
| Cases | OperationsMetrics | GET | `/api/v1/orgs/{orgId:guid}/operations/metrics` | protected | authenticated-only + perm:cases.read | cases.read |
| Ops | GetOpsHealth | GET | `/api/v1/orgs/{orgId:guid}/ops/health` | protected | authenticated-only + perm:audit.read | audit.read |
| OrgStructure | ListOrgUnits | GET | `/api/v1/orgs/{orgId:guid}/org-units` | protected | authenticated-only + perm:org.structure.read | org.structure.read |
| OrgStructure | CreateOrgUnit | POST | `/api/v1/orgs/{orgId:guid}/org-units` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| OrgStructure | UpdateOrgUnit | PATCH | `/api/v1/orgs/{orgId:guid}/org-units/{unitId:guid}` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| OrgStructure | AddOrgUnitMember | POST | `/api/v1/orgs/{orgId:guid}/org-units/{unitId:guid}/members` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| OrgStructure | RemoveOrgUnitMember | DELETE | `/api/v1/orgs/{orgId:guid}/org-units/{unitId:guid}/members/{membershipId:guid}` | protected | authenticated-only + perm:org.structure.manage | org.structure.manage |
| Partners | ListPartners | GET | `/api/v1/orgs/{orgId:guid}/partners` | protected | authenticated-only + perm:partners.read | partners.read |
| Partners | RegisterPartner | POST | `/api/v1/orgs/{orgId:guid}/partners` | protected | authenticated-only + perm:partners.manage | partners.manage |
| Partners | ListIntegrationActivity | GET | `/api/v1/orgs/{orgId:guid}/partners/activity` | protected | authenticated-only + perm:partners.read | partners.read |
| Partners | RevokePartnerCredential | POST | `/api/v1/orgs/{orgId:guid}/partners/credentials/{credentialId:guid}/revoke` | protected | authenticated-only + perm:partners.manage | partners.manage |
| Partners | RotatePartnerCredential | POST | `/api/v1/orgs/{orgId:guid}/partners/credentials/{credentialId:guid}/rotate` | protected | authenticated-only + perm:partners.manage | partners.manage |
| Partners | ProcessDeliveries | POST | `/api/v1/orgs/{orgId:guid}/partners/deliveries/process` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| Partners | GetDelivery | GET | `/api/v1/orgs/{orgId:guid}/partners/deliveries/{deliveryId:guid}` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| Partners | ReplayDelivery | POST | `/api/v1/orgs/{orgId:guid}/partners/deliveries/{deliveryId:guid}/replay` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| Partners | ListDeliveries | GET | `/api/v1/orgs/{orgId:guid}/partners/subscriptions/{subscriptionId:guid}/deliveries` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| Partners | RotateSubscriptionSecret | POST | `/api/v1/orgs/{orgId:guid}/partners/subscriptions/{subscriptionId:guid}/secret/rotate` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| Partners | SetSubscriptionStatus | POST | `/api/v1/orgs/{orgId:guid}/partners/subscriptions/{subscriptionId:guid}/status` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| Partners | ListPartnerCredentials | GET | `/api/v1/orgs/{orgId:guid}/partners/{partnerId:guid}/credentials` | protected | authenticated-only + perm:partners.read | partners.read |
| Partners | IssuePartnerCredential | POST | `/api/v1/orgs/{orgId:guid}/partners/{partnerId:guid}/credentials` | protected | authenticated-only + perm:partners.manage | partners.manage |
| Partners | DecidePartner | POST | `/api/v1/orgs/{orgId:guid}/partners/{partnerId:guid}/decision` | protected | authenticated-only + perm:partners.manage | partners.manage |
| Partners | ListSubscriptions | GET | `/api/v1/orgs/{orgId:guid}/partners/{partnerId:guid}/subscriptions` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| Partners | CreateSubscription | POST | `/api/v1/orgs/{orgId:guid}/partners/{partnerId:guid}/subscriptions` | protected | authenticated-only + perm:webhooks.manage | webhooks.manage |
| CrmCatalog | ListPriceLists | GET | `/api/v1/orgs/{orgId:guid}/price-lists` | protected | authenticated-only + perm:pricing.read | pricing.read |
| CrmCatalog | CreatePriceList | POST | `/api/v1/orgs/{orgId:guid}/price-lists` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Production Control | ProductionControlCases | GET | `/api/v1/orgs/{orgId:guid}/production-control/cases` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production Control | ProductionControlExport | GET | `/api/v1/orgs/{orgId:guid}/production-control/export` | protected | authenticated-only + perm:production.export | production.export |
| Production Control | ProductionControlOverview | GET | `/api/v1/orgs/{orgId:guid}/production-control/overview` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production Control | ProductionControlWorkItems | GET | `/api/v1/orgs/{orgId:guid}/production-control/work-items` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | ProductionVisualization | GET | `/api/v1/orgs/{orgId:guid}/production/visualization` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | ProductionVisualizationJob | GET | `/api/v1/orgs/{orgId:guid}/production/visualization/jobs/{taskId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Procurement | SearchPurchaseOrders | GET | `/api/v1/orgs/{orgId:guid}/purchase-orders` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | CreatePurchaseOrder | POST | `/api/v1/orgs/{orgId:guid}/purchase-orders` | protected | authenticated-only + perm:procurement.order | procurement.order |
| Supply | ListDiscrepancies | GET | `/api/v1/orgs/{orgId:guid}/purchase-orders/{orderId:guid}/discrepancies` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | SearchPurchaseRequests | GET | `/api/v1/orgs/{orgId:guid}/purchase-requests` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | CreatePurchaseRequest | POST | `/api/v1/orgs/{orgId:guid}/purchase-requests` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | UpdatePurchaseRequest | PUT | `/api/v1/orgs/{orgId:guid}/purchase-requests/{id:guid}` | protected | authenticated-only + perm:procurement.request | procurement.request |
| QualityIntelligence | ReviewQualityInsight | POST | `/api/v1/orgs/{orgId:guid}/quality-intelligence/insights/review` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| QualityIntelligence | QualityIntelligenceMetrics | GET | `/api/v1/orgs/{orgId:guid}/quality-intelligence/metrics` | protected | authenticated-only |  |
| QualityIntelligence | QualityIntelligenceReport | GET | `/api/v1/orgs/{orgId:guid}/quality-intelligence/report` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | ListQualityHolds | GET | `/api/v1/orgs/{orgId:guid}/quality/holds` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | CreateQualityHold | POST | `/api/v1/orgs/{orgId:guid}/quality/holds` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | EquipmentImpact | GET | `/api/v1/orgs/{orgId:guid}/quality/impact/equipment` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | LotImpact | GET | `/api/v1/orgs/{orgId:guid}/quality/impact/lot` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | PendingInspectionReviews | GET | `/api/v1/orgs/{orgId:guid}/quality/inspections/pending-review` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | QualityMetrics | GET | `/api/v1/orgs/{orgId:guid}/quality/metrics` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | ListOpenNonconformances | GET | `/api/v1/orgs/{orgId:guid}/quality/ncrs/open` | protected | authenticated-only + perm:quality.read | quality.read |
| Cases | QualityPendingInspections | GET | `/api/v1/orgs/{orgId:guid}/quality/pending-inspections` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | QualityReleaseReadiness | GET | `/api/v1/orgs/{orgId:guid}/quality/releases/readiness` | protected | authenticated-only + perm:quality.read | quality.read |
| Cases | QualitySummary | GET | `/api/v1/orgs/{orgId:guid}/quality/summary` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | SearchQualityTemplates | GET | `/api/v1/orgs/{orgId:guid}/quality/templates` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | CreateQualityTemplate | POST | `/api/v1/orgs/{orgId:guid}/quality/templates` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Supply | ReceiveAndMatch | POST | `/api/v1/orgs/{orgId:guid}/receiving/receive-and-match` | protected | authenticated-only + perm:procurement.order | procurement.order |
| Organizations | ListRoles | GET | `/api/v1/orgs/{orgId:guid}/roles` | protected | authenticated-only + perm:roles.manage | roles.manage |
| Organizations | CreateRole | POST | `/api/v1/orgs/{orgId:guid}/roles` | protected | authenticated-only + perm:roles.manage | roles.manage |
| SaaS | GetSaasBilling | GET | `/api/v1/orgs/{orgId:guid}/saas/billing` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | StartSaasCheckout | POST | `/api/v1/orgs/{orgId:guid}/saas/billing/checkout` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | CompleteSandboxCheckout | POST | `/api/v1/orgs/{orgId:guid}/saas/billing/checkout/{checkoutId:guid}/sandbox-complete` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | CancelSaasSubscription | POST | `/api/v1/orgs/{orgId:guid}/saas/cancel` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | GetSaasCatalog | GET | `/api/v1/orgs/{orgId:guid}/saas/catalog` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | ListSaasEntitlements | GET | `/api/v1/orgs/{orgId:guid}/saas/entitlements` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | SetSaasEntitlementOverride | POST | `/api/v1/orgs/{orgId:guid}/saas/entitlements/overrides` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | ClearSaasEntitlementOverride | DELETE | `/api/v1/orgs/{orgId:guid}/saas/entitlements/overrides/{featureKey}` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | ListSaasExports | GET | `/api/v1/orgs/{orgId:guid}/saas/exports` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | RequestSaasExport | POST | `/api/v1/orgs/{orgId:guid}/saas/exports` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | CancelSaasExport | POST | `/api/v1/orgs/{orgId:guid}/saas/exports/{exportId:guid}/cancel` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | MarkSaasExportReady | POST | `/api/v1/orgs/{orgId:guid}/saas/exports/{exportId:guid}/ready` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | RequestSaasOffboarding | POST | `/api/v1/orgs/{orgId:guid}/saas/offboarding/request` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | ListPlanChanges | GET | `/api/v1/orgs/{orgId:guid}/saas/plan-change-requests` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | RequestPlanChange | POST | `/api/v1/orgs/{orgId:guid}/saas/plan-change-requests` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | CancelPlanChange | POST | `/api/v1/orgs/{orgId:guid}/saas/plan-change-requests/{requestId:guid}/cancel` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | ListSaasPlans | GET | `/api/v1/orgs/{orgId:guid}/saas/plans` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | GetSaasQuota | GET | `/api/v1/orgs/{orgId:guid}/saas/quota` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | ReactivateSaasTenant | POST | `/api/v1/orgs/{orgId:guid}/saas/reactivate` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | ResumeSaasSubscription | POST | `/api/v1/orgs/{orgId:guid}/saas/resume` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | GetSaasRevenue | GET | `/api/v1/orgs/{orgId:guid}/saas/revenue` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | GetSaasCurrentSubscription | GET | `/api/v1/orgs/{orgId:guid}/saas/subscription/current` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | ListSaasSubscriptions | GET | `/api/v1/orgs/{orgId:guid}/saas/subscriptions` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | ChangeSaasSubscription | POST | `/api/v1/orgs/{orgId:guid}/saas/subscriptions` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | SuspendSaasTenant | POST | `/api/v1/orgs/{orgId:guid}/saas/suspend` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | GetSaasTenant | GET | `/api/v1/orgs/{orgId:guid}/saas/tenant` | protected | authenticated-only + perm:saas.read | saas.read |
| SaaS | ProvisionSaasTenant | POST | `/api/v1/orgs/{orgId:guid}/saas/tenant/provision` | protected | authenticated-only + perm:saas.manage | saas.manage |
| SaaS | GetSaasUsage | GET | `/api/v1/orgs/{orgId:guid}/saas/usage` | protected | authenticated-only + perm:saas.read | saas.read |
| Production Scheduling | ListSchedules | GET | `/api/v1/orgs/{orgId:guid}/scheduling/plans` | protected | authenticated-only + perm:scheduling.read | scheduling.read |
| Production Scheduling | CreateSchedule | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans` | protected | authenticated-only + perm:scheduling.manage | scheduling.manage |
| Production Scheduling | GetSchedule | GET | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}` | protected | authenticated-only + perm:scheduling.read | scheduling.read |
| Production Scheduling | LockScheduleAllocation | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/allocations/{allocationId:guid}/lock` | protected | authenticated-only + perm:scheduling.manage | scheduling.manage |
| Production Scheduling | MoveScheduleAllocation | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/allocations/{allocationId:guid}/move` | protected | authenticated-only + perm:scheduling.manage | scheduling.manage |
| Production Scheduling | DecideSchedule | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/decision` | protected | authenticated-only + perm:scheduling.approve | scheduling.approve |
| Production Scheduling | OptimizeSchedule | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/optimize` | protected | authenticated-only + perm:scheduling.manage | scheduling.manage |
| Production Scheduling | PublishSchedule | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/publish` | protected | authenticated-only + perm:scheduling.publish | scheduling.publish |
| Production Scheduling | SimulateScheduleScenario | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/scenario` | protected | authenticated-only + perm:scheduling.read | scheduling.read |
| Production Scheduling | SubmitSchedule | POST | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/submit` | protected | authenticated-only + perm:scheduling.manage | scheduling.manage |
| Production Scheduling | ScheduleVariance | GET | `/api/v1/orgs/{orgId:guid}/scheduling/plans/{planId:guid}/variance` | protected | authenticated-only + perm:scheduling.read | scheduling.read |
| GlobalSearch | GlobalSearch | GET | `/api/v1/orgs/{orgId:guid}/search` | protected | authenticated-only + perm:cases.read | cases.read |
| Shipments | SearchShipments | GET | `/api/v1/orgs/{orgId:guid}/shipments` | protected | authenticated-only + perm:shipping.read | shipping.read |
| Shipments | CreateShipment | POST | `/api/v1/orgs/{orgId:guid}/shipments` | protected | authenticated-only + perm:shipping.dispatch | shipping.dispatch |
| Organizations | ListSkills | GET | `/api/v1/orgs/{orgId:guid}/skills` | protected | authenticated-only + perm:users.read | users.read |
| Organizations | CreateSkill | POST | `/api/v1/orgs/{orgId:guid}/skills` | protected | authenticated-only + perm:users.manage | users.manage |
| Procurement | SearchSuppliers | GET | `/api/v1/orgs/{orgId:guid}/suppliers` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | CreateSupplier | POST | `/api/v1/orgs/{orgId:guid}/suppliers` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Supply | SupplyRisk | GET | `/api/v1/orgs/{orgId:guid}/supply-risk` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Cases | ListTaskViews | GET | `/api/v1/orgs/{orgId:guid}/task-views` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | CreateTaskView | POST | `/api/v1/orgs/{orgId:guid}/task-views` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | DeleteTaskView | DELETE | `/api/v1/orgs/{orgId:guid}/task-views/{viewId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | UpdateTaskView | PUT | `/api/v1/orgs/{orgId:guid}/task-views/{viewId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | SearchTasks | GET | `/api/v1/orgs/{orgId:guid}/tasks` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Cases | SearchTickets | GET | `/api/v1/orgs/{orgId:guid}/tickets` | protected | authenticated-only + perm:support.manage | support.manage |
| Organizations | TransferOwnership | POST | `/api/v1/orgs/{orgId:guid}/transfer-ownership` | protected | authenticated-only + perm:ownership.transfer | ownership.transfer |
| Workflow | ListWorkflowDefinitions | GET | `/api/v1/orgs/{orgId:guid}/workflow-definitions` | protected | authenticated-only + perm:workflow.read | workflow.read |
| Workflow | CreateWorkflowDefinition | POST | `/api/v1/orgs/{orgId:guid}/workflow-definitions` | protected | authenticated-only + perm:workflow.manage | workflow.manage |
| Workflow | GetWorkflowDefinition | GET | `/api/v1/orgs/{orgId:guid}/workflow-definitions/{definitionId:guid}` | protected | authenticated-only + perm:workflow.read | workflow.read |
| Workflow | UpdateWorkflowDraft | PATCH | `/api/v1/orgs/{orgId:guid}/workflow-definitions/{definitionId:guid}/draft` | protected | authenticated-only + perm:workflow.manage | workflow.manage |
| Workflow | PublishWorkflowDefinition | POST | `/api/v1/orgs/{orgId:guid}/workflow-definitions/{definitionId:guid}/publish` | protected | authenticated-only + perm:workflow.publish | workflow.publish |
| Workflow | ValidateWorkflowDefinition | POST | `/api/v1/orgs/{orgId:guid}/workflow-definitions/{definitionId:guid}/validate` | protected | authenticated-only + perm:workflow.read | workflow.read |
| Workflow | ListWorkflowInstances | GET | `/api/v1/orgs/{orgId:guid}/workflow-instances` | protected | authenticated-only + perm:workflow.read | workflow.read |
| Workflow | GetWorkflowInstance | GET | `/api/v1/orgs/{orgId:guid}/workflow-instances/{instanceId:guid}` | protected | authenticated-only + perm:workflow.read | workflow.read |
| Workflow | CancelWorkflowInstance | POST | `/api/v1/orgs/{orgId:guid}/workflow-instances/{instanceId:guid}/cancel` | protected | authenticated-only + perm:workflow.manage | workflow.manage |
| Workflow | PauseWorkflowInstance | POST | `/api/v1/orgs/{orgId:guid}/workflow-instances/{instanceId:guid}/pause` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| Workflow | ResumeWorkflowInstance | POST | `/api/v1/orgs/{orgId:guid}/workflow-instances/{instanceId:guid}/resume` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| WorkflowIntelligence | ReviewWorkflowInsight | POST | `/api/v1/orgs/{orgId:guid}/workflow-intelligence/insights/review` | protected | authenticated-only |  |
| WorkflowIntelligence | WorkflowIntelligenceInstances | GET | `/api/v1/orgs/{orgId:guid}/workflow-intelligence/instances` | protected | authenticated-only |  |
| WorkflowIntelligence | WorkflowIntelligenceOverview | GET | `/api/v1/orgs/{orgId:guid}/workflow-intelligence/overview` | protected | authenticated-only |  |
| Workflow | ListWorkflowTasks | GET | `/api/v1/orgs/{orgId:guid}/workflow-tasks` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Workflow | ApproveWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/approve` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| Workflow | AssignWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/assign` | protected | authenticated-only + perm:workflow.assign | workflow.assign |
| Workflow | CompleteWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/complete` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| Workflow | PauseWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/pause` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| Workflow | RejectWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/reject` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| Workflow | ResumeWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/resume` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| Workflow | ReturnWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/return` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| Workflow | StartWorkflowTask | POST | `/api/v1/orgs/{orgId:guid}/workflow-tasks/{taskId:guid}/start` | protected | authenticated-only + perm:workflow.execute | workflow.execute |
| PartnerV1 |  | POST | `/api/v1/partner/v1/callbacks/shipment-tracking` | custom-authentication | (no authorization metadata) |  |
| PartnerV1 |  | GET | `/api/v1/partner/v1/cases` | custom-authentication | (no authorization metadata) |  |
| PartnerV1 |  | GET | `/api/v1/partner/v1/cases/{caseNumber}` | custom-authentication | (no authorization metadata) |  |
| PartnerV1 |  | GET | `/api/v1/partner/v1/catalog/items` | custom-authentication | (no authorization metadata) |  |
| PartnerV1 |  | GET | `/api/v1/partner/v1/clinics` | custom-authentication | (no authorization metadata) |  |
| PartnerV1 |  | GET | `/api/v1/partner/v1/handoffs` | custom-authentication | (no authorization metadata) |  |
| PartnerV1 |  | GET | `/api/v1/partner/v1/invoices` | custom-authentication | (no authorization metadata) |  |
| PartnerV1 |  | GET | `/api/v1/partner/v1/shipments/{shipmentNumber}` | custom-authentication | (no authorization metadata) |  |
| Delivery Platform | ListPlatformDeliveries | GET | `/api/v1/platform/deliveries/` | protected | perm:platform.admin | platform.admin |
| Delivery Platform | GetPlatformDeliverySummary | GET | `/api/v1/platform/deliveries/summary` | protected | perm:platform.admin | platform.admin |
| Delivery Platform | RemovePlatformDeliverySuppression | DELETE | `/api/v1/platform/deliveries/suppressions/{channel}/{recipientHash}` | protected | perm:platform.admin | platform.admin |
| Delivery Platform | CancelPlatformDelivery | POST | `/api/v1/platform/deliveries/{messageId:guid}/cancel` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | GetPlatformAccess | GET | `/api/v1/platform/saas/access` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | ListPlatformBillingEvents | GET | `/api/v1/platform/saas/billing-events` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | ListPlatformPlanChanges | GET | `/api/v1/platform/saas/plan-change-requests` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | DecidePlatformPlanChange | POST | `/api/v1/platform/saas/plan-change-requests/{requestId:guid}/decision` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | ListPlatformPrices | GET | `/api/v1/platform/saas/prices` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | PublishPlatformPrice | POST | `/api/v1/platform/saas/prices` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | GetPlatformRevenue | GET | `/api/v1/platform/saas/revenue` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | ListPlatformTenants | GET | `/api/v1/platform/saas/tenants` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | GetPlatformTenant | GET | `/api/v1/platform/saas/tenants/{orgId:guid}` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | SetPlatformTenantOverride | POST | `/api/v1/platform/saas/tenants/{orgId:guid}/overrides` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | ClearPlatformTenantOverride | DELETE | `/api/v1/platform/saas/tenants/{orgId:guid}/overrides/{featureKey}` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | ReactivatePlatformTenant | POST | `/api/v1/platform/saas/tenants/{orgId:guid}/reactivate` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | ChangePlatformTenantSubscription | POST | `/api/v1/platform/saas/tenants/{orgId:guid}/subscription` | protected | perm:platform.admin | platform.admin |
| SaaS Platform | SuspendPlatformTenant | POST | `/api/v1/platform/saas/tenants/{orgId:guid}/suspend` | protected | perm:platform.admin | platform.admin |
| Branding | PortalBranding | GET | `/api/v1/portal/branding` | protected | authenticated-only + perm:portal.read | portal.read |
| Branding | PortalBrandingLogo | GET | `/api/v1/portal/branding/logos/{variant}/content` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalListCases | GET | `/api/v1/portal/cases` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalGetCase | GET | `/api/v1/portal/cases/{caseId:guid}` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalListCollabApprovals | GET | `/api/v1/portal/cases/{caseId:guid}/collaboration/approvals` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalDecideCollabApproval | POST | `/api/v1/portal/cases/{caseId:guid}/collaboration/approvals` | protected | authenticated-only + perm:portal.approve | portal.approve |
| PortalCollaboration | PortalCollabFiles | GET | `/api/v1/portal/cases/{caseId:guid}/collaboration/files` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCollabHistory | GET | `/api/v1/portal/cases/{caseId:guid}/collaboration/history` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCollabParticipants | GET | `/api/v1/portal/cases/{caseId:guid}/collaboration/participants` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalListCollabSessions | GET | `/api/v1/portal/cases/{caseId:guid}/collaboration/sessions` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCreateCollabSession | POST | `/api/v1/portal/cases/{caseId:guid}/collaboration/sessions` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalListCollabTickets | GET | `/api/v1/portal/cases/{caseId:guid}/collaboration/tickets` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCreateCollabTicket | POST | `/api/v1/portal/cases/{caseId:guid}/collaboration/tickets` | protected | authenticated-only + perm:portal.orders.create | portal.orders.create |
| CustomerSuccess | PortalSubmitFeedback | POST | `/api/v1/portal/cases/{caseId:guid}/feedback` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalListFiles | GET | `/api/v1/portal/cases/{caseId:guid}/files` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalUploadFile | POST | `/api/v1/portal/cases/{caseId:guid}/files` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalDownloadFile | GET | `/api/v1/portal/cases/{caseId:guid}/files/{assetId:guid}/content` | protected | authenticated-only + perm:portal.read | portal.read |
| CaseIntake | GetPortalIntake | GET | `/api/v1/portal/cases/{caseId:guid}/intake` | protected | authenticated-only + perm:portal.read | portal.read |
| CaseIntake | RespondPortalIntakeClarification | POST | `/api/v1/portal/cases/{caseId:guid}/intake/clarifications/{id:guid}/respond` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalListNotes | GET | `/api/v1/portal/cases/{caseId:guid}/notes` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalPostNote | POST | `/api/v1/portal/cases/{caseId:guid}/notes` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalPrescriptionHistory | GET | `/api/v1/portal/cases/{caseId:guid}/prescription-history` | protected | authenticated-only + perm:portal.read | portal.read |
| CasePresentation | CasePresentationClinic | GET | `/api/v1/portal/cases/{caseId:guid}/presentation` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalListShipments | GET | `/api/v1/portal/cases/{caseId:guid}/shipments` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalTracking | PortalCaseTracking | GET | `/api/v1/portal/cases/{caseId:guid}/tracking` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalTracking | PortalCaseTrackingStream | GET | `/api/v1/portal/cases/{caseId:guid}/tracking/stream` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalListCatalog | GET | `/api/v1/portal/catalog/items` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalReopenCollabAnnotation | POST | `/api/v1/portal/collaboration/annotations/{annotationId:guid}/reopen` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalResolveCollabAnnotation | POST | `/api/v1/portal/collaboration/annotations/{annotationId:guid}/resolve` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalGetCollabSession | GET | `/api/v1/portal/collaboration/sessions/{sessionId:guid}` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalListCollabAnnotations | GET | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/annotations` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCreateCollabAnnotation | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/annotations` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCreateCollabItem | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/items` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalGetCollabItem | GET | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/items/{itemId:guid}` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalAssignCollabItem | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/items/{itemId:guid}/assign` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalPostCollabComment | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/items/{itemId:guid}/comments` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalChangeCollabItemStatus | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/items/{itemId:guid}/status` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalJoinCollabSession | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/join` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCollabPresenceHeartbeat | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/presence/heartbeat` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalCollabPresenceLeave | POST | `/api/v1/portal/collaboration/sessions/{sessionId:guid}/presence/leave` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalGetCollabTicket | GET | `/api/v1/portal/collaboration/tickets/{ticketId:guid}` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalCollaboration | PortalRespondCollabTicket | POST | `/api/v1/portal/collaboration/tickets/{ticketId:guid}/respond` | protected | authenticated-only + perm:portal.read | portal.read |
| Customer | PortalAgreements | GET | `/api/v1/portal/commercial/agreements` | protected | authenticated-only + perm:portal.read | portal.read |
| Portal | PortalCreateOrder | POST | `/api/v1/portal/orders` | protected | authenticated-only + perm:portal.orders.create | portal.orders.create |
| Portal | PortalUpdateOrder | PUT | `/api/v1/portal/orders/{caseId:guid}` | protected | authenticated-only + perm:portal.orders.create | portal.orders.create |
| Portal | PortalReviseOrder | POST | `/api/v1/portal/orders/{caseId:guid}/revision` | protected | authenticated-only + perm:portal.orders.create | portal.orders.create |
| Portal | PortalSubmitOrder | POST | `/api/v1/portal/orders/{caseId:guid}/submit` | protected | authenticated-only + perm:portal.orders.create | portal.orders.create |
| PortalTracking | PortalCaseTrackingUpdates | GET | `/api/v1/portal/updates` | protected | authenticated-only + perm:portal.read | portal.read |
| PortalTracking | PortalMarkTrackingUpdateRead | POST | `/api/v1/portal/updates/{notificationId:guid}/read` | protected | authenticated-only + perm:portal.read | portal.read |
| CrmCatalog | DeactivatePriceList | PATCH | `/api/v1/price-lists/{id:guid}/deactivate` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| CrmCatalog | ListPriceListItems | GET | `/api/v1/price-lists/{id:guid}/prices` | protected | authenticated-only + perm:pricing.read | pricing.read |
| CrmCatalog | SetPriceListItem | POST | `/api/v1/price-lists/{id:guid}/prices` | protected | authenticated-only + perm:pricing.manage | pricing.manage |
| Procurement | GetPurchaseOrder | GET | `/api/v1/purchase-orders/{id:guid}` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | CancelPurchaseOrder | POST | `/api/v1/purchase-orders/{id:guid}/cancel` | protected | authenticated-only + perm:procurement.order | procurement.order |
| Procurement | ClosePurchaseOrder | POST | `/api/v1/purchase-orders/{id:guid}/close` | protected | authenticated-only + perm:procurement.order | procurement.order |
| Procurement | AddPurchaseOrderLine | POST | `/api/v1/purchase-orders/{id:guid}/lines` | protected | authenticated-only + perm:procurement.order | procurement.order |
| Procurement | MatchPurchaseReceipt | POST | `/api/v1/purchase-orders/{id:guid}/match-receipt` | protected | authenticated-only + perm:procurement.order | procurement.order |
| Procurement | SendPurchaseOrder | POST | `/api/v1/purchase-orders/{id:guid}/send` | protected | authenticated-only + perm:procurement.order | procurement.order |
| Procurement | ApprovePurchaseRequest | POST | `/api/v1/purchase-requests/{id:guid}/approve` | protected | authenticated-only + perm:procurement.approve | procurement.approve |
| Procurement | CancelPurchaseRequest | POST | `/api/v1/purchase-requests/{id:guid}/cancel` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | RejectPurchaseRequest | POST | `/api/v1/purchase-requests/{id:guid}/reject` | protected | authenticated-only + perm:procurement.approve | procurement.approve |
| Procurement | SubmitPurchaseRequest | POST | `/api/v1/purchase-requests/{id:guid}/submit` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Quality | GetCorrectiveAction | GET | `/api/v1/quality/actions/{id:guid}` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | CloseCorrectiveAction | POST | `/api/v1/quality/actions/{id:guid}/close` | protected | authenticated-only + perm:capa.manage | capa.manage |
| Quality | CompleteCorrectiveAction | POST | `/api/v1/quality/actions/{id:guid}/complete` | protected | authenticated-only + perm:capa.manage | capa.manage |
| Quality | ListCapaEffectiveness | GET | `/api/v1/quality/actions/{id:guid}/effectiveness` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | SubmitCapaEffectiveness | POST | `/api/v1/quality/actions/{id:guid}/effectiveness` | protected | authenticated-only + perm:capa.manage | capa.manage |
| Quality | VerifyCorrectiveAction | POST | `/api/v1/quality/actions/{id:guid}/verify` | protected | authenticated-only + perm:capa.manage | capa.manage |
| Quality | ReleaseQualityHold | POST | `/api/v1/quality/holds/{id:guid}/release` | protected | authenticated-only + perm:quality.override | quality.override |
| Quality | ReviewInspection | POST | `/api/v1/quality/inspections/{id:guid}/review` | protected | authenticated-only + perm:quality.override | quality.override |
| Quality | UpdateInvestigation | PUT | `/api/v1/quality/investigations/{id:guid}` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | ListCorrectiveActions | GET | `/api/v1/quality/investigations/{id:guid}/actions` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | CreateCorrectiveAction | POST | `/api/v1/quality/investigations/{id:guid}/actions` | protected | authenticated-only + perm:capa.manage | capa.manage |
| Quality | CloseInvestigation | POST | `/api/v1/quality/investigations/{id:guid}/close` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | GetNonconformance | GET | `/api/v1/quality/ncrs/{id:guid}` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | GetNcrInvestigation | GET | `/api/v1/quality/ncrs/{id:guid}/investigation` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | StartNcrInvestigation | POST | `/api/v1/quality/ncrs/{id:guid}/investigation` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | LinkNcrRework | POST | `/api/v1/quality/ncrs/{id:guid}/rework-link` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | TransitionNonconformance | POST | `/api/v1/quality/ncrs/{id:guid}/transitions` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | DecideQualityRelease | POST | `/api/v1/quality/releases/{id:guid}/decision` | protected | authenticated-only + perm:quality.override | quality.override |
| Quality | RestrictQualityRelease | POST | `/api/v1/quality/releases/{id:guid}/restrict` | protected | authenticated-only + perm:quality.override | quality.override |
| Quality | GetQualityTemplate | GET | `/api/v1/quality/templates/{id:guid}` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | ApproveQualityTemplate | POST | `/api/v1/quality/templates/{id:guid}/approve` | protected | authenticated-only + perm:quality.override | quality.override |
| Quality | ArchiveQualityTemplate | POST | `/api/v1/quality/templates/{id:guid}/archive` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | ReleaseQualityTemplate | POST | `/api/v1/quality/templates/{id:guid}/release` | protected | authenticated-only + perm:quality.override | quality.override |
| Quality | RequestQualityTemplateChanges | POST | `/api/v1/quality/templates/{id:guid}/request-changes` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | ListQualityTemplateRevisions | GET | `/api/v1/quality/templates/{id:guid}/revisions` | protected | authenticated-only + perm:quality.read | quality.read |
| Quality | AddQualityTemplateRevision | POST | `/api/v1/quality/templates/{id:guid}/revisions` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | SubmitQualityTemplate | POST | `/api/v1/quality/templates/{id:guid}/submit` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Quality | SupersedeQualityTemplate | POST | `/api/v1/quality/templates/{id:guid}/supersede` | protected | authenticated-only + perm:quality.inspect | quality.inspect |
| Collaborative Review | GetReviewSession | GET | `/api/v1/review-sessions/{sessionId:guid}/` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | CloseReviewSession | POST | `/api/v1/review-sessions/{sessionId:guid}/close` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | CreateReviewItem | POST | `/api/v1/review-sessions/{sessionId:guid}/items` | protected | authenticated-only + perm:design.review | design.review |
| Collaborative Review | GetReviewItem | GET | `/api/v1/review-sessions/{sessionId:guid}/items/{itemId:guid}` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | AssignReviewItem | POST | `/api/v1/review-sessions/{sessionId:guid}/items/{itemId:guid}/assign` | protected | authenticated-only + perm:design.review | design.review |
| Collaborative Review | AddReviewComment | POST | `/api/v1/review-sessions/{sessionId:guid}/items/{itemId:guid}/comments` | protected | authenticated-only + perm:design.review | design.review |
| Collaborative Review | ChangeReviewItemStatus | POST | `/api/v1/review-sessions/{sessionId:guid}/items/{itemId:guid}/status` | protected | authenticated-only + perm:design.review | design.review |
| Collaborative Review | JoinReviewSession | POST | `/api/v1/review-sessions/{sessionId:guid}/join` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | InviteReviewParticipant | POST | `/api/v1/review-sessions/{sessionId:guid}/participants` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | RemoveReviewParticipant | DELETE | `/api/v1/review-sessions/{sessionId:guid}/participants/{membershipId:guid}` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | ReviewPresenceHeartbeat | POST | `/api/v1/review-sessions/{sessionId:guid}/presence/heartbeat` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | ReviewPresenceLeave | POST | `/api/v1/review-sessions/{sessionId:guid}/presence/leave` | protected | authenticated-only + perm:cases.read | cases.read |
| Collaborative Review | ReopenReviewSession | POST | `/api/v1/review-sessions/{sessionId:guid}/reopen` | protected | authenticated-only + perm:cases.read | cases.read |
| Roles | ListPermissions | GET | `/api/v1/roles/permissions` | protected | perm:roles.manage | roles.manage |
| Roles | DeleteRole | DELETE | `/api/v1/roles/{id:guid}` | protected | perm:roles.manage | roles.manage |
| Roles | RenameRole | PUT | `/api/v1/roles/{id:guid}` | protected | perm:roles.manage | roles.manage |
| Roles | SetRolePermissions | PUT | `/api/v1/roles/{id:guid}/permissions` | protected | perm:roles.manage | roles.manage |
| SaaS | SaasBillingWebhook | POST | `/api/v1/saas/billing/webhook` | custom-authentication | (no authorization metadata) |  |
| Shipments | GetShipment | GET | `/api/v1/shipments/{id:guid}` | protected | authenticated-only + perm:shipping.read | shipping.read |
| Shipments | DeliverShipment | POST | `/api/v1/shipments/{id:guid}/deliver` | protected | authenticated-only + perm:shipping.confirm | shipping.confirm |
| Shipments | FailShipment | POST | `/api/v1/shipments/{id:guid}/fail` | protected | authenticated-only + perm:shipping.confirm | shipping.confirm |
| Shipments | HandOverShipment | POST | `/api/v1/shipments/{id:guid}/handover` | protected | authenticated-only + perm:shipping.dispatch | shipping.dispatch |
| Shipments | MarkShipmentReady | POST | `/api/v1/shipments/{id:guid}/ready` | protected | authenticated-only + perm:shipping.dispatch | shipping.dispatch |
| Shipments | ReturnShipment | POST | `/api/v1/shipments/{id:guid}/return` | protected | authenticated-only + perm:shipping.confirm | shipping.confirm |
| Procurement | UpdateSupplier | PUT | `/api/v1/suppliers/{id:guid}` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Supply | DecideSupplierApproval | POST | `/api/v1/suppliers/{id:guid}/approval` | protected | authenticated-only + perm:procurement.approve | procurement.approve |
| Procurement | DeactivateSupplier | POST | `/api/v1/suppliers/{id:guid}/deactivate` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Supply | SetSupplierIdentity | POST | `/api/v1/suppliers/{id:guid}/identity` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Procurement | SupplierIntel | GET | `/api/v1/suppliers/{id:guid}/intel` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Supply | SupplierPerformance | GET | `/api/v1/suppliers/{id:guid}/performance` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Supply | ListSupplierProducts | GET | `/api/v1/suppliers/{id:guid}/products` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Supply | MapSupplierProduct | POST | `/api/v1/suppliers/{id:guid}/products` | protected | authenticated-only + perm:procurement.request | procurement.request |
| Supply | SupplyReconciliation | GET | `/api/v1/suppliers/{id:guid}/reconciliation` | protected | authenticated-only + perm:finance.read | finance.read |
| Production | BulkTasks | POST | `/api/v1/tasks/bulk` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | UpdateTask | PUT | `/api/v1/tasks/{taskId:guid}` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | ReassignTask | POST | `/api/v1/tasks/{taskId:guid}/assign` | protected | authenticated-only + perm:tasks.assign | tasks.assign |
| Production | BlockTask | POST | `/api/v1/tasks/{taskId:guid}/block` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | CancelTask | POST | `/api/v1/tasks/{taskId:guid}/cancel` | protected | authenticated-only + perm:tasks.cancel | tasks.cancel |
| Production | ListTaskChecklist | GET | `/api/v1/tasks/{taskId:guid}/checklist` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | AddTaskChecklistItem | POST | `/api/v1/tasks/{taskId:guid}/checklist` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | RemoveTaskChecklistItem | DELETE | `/api/v1/tasks/{taskId:guid}/checklist/{itemId:guid}` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | SetTaskChecklistItem | PATCH | `/api/v1/tasks/{taskId:guid}/checklist/{itemId:guid}` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | ListTaskComments | GET | `/api/v1/tasks/{taskId:guid}/comments` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | PostTaskComment | POST | `/api/v1/tasks/{taskId:guid}/comments` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | CompleteTask | POST | `/api/v1/tasks/{taskId:guid}/complete` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | ListTaskDependencies | GET | `/api/v1/tasks/{taskId:guid}/dependencies` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | AddTaskDependency | POST | `/api/v1/tasks/{taskId:guid}/dependencies` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | RemoveTaskDependency | DELETE | `/api/v1/tasks/{taskId:guid}/dependencies/{dependsOnTaskId:guid}` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | ListTaskMaterialRequirements | GET | `/api/v1/tasks/{taskId:guid}/materials` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | CreateTaskMaterialRequirement | POST | `/api/v1/tasks/{taskId:guid}/materials` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | CancelTaskMaterialRequirement | POST | `/api/v1/tasks/{taskId:guid}/materials/{requirementId:guid}/cancel` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | SetTaskRequiredSkill | POST | `/api/v1/tasks/{taskId:guid}/required-skill` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | StartTask | POST | `/api/v1/tasks/{taskId:guid}/start` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Production | ListSubtasks | GET | `/api/v1/tasks/{taskId:guid}/subtasks` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Production | CreateSubtask | POST | `/api/v1/tasks/{taskId:guid}/subtasks` | protected | authenticated-only + perm:tasks.create | tasks.create |
| Production | UnblockTask | POST | `/api/v1/tasks/{taskId:guid}/unblock` | protected | authenticated-only + perm:tasks.update | tasks.update |
| Support | GetTicket | GET | `/api/v1/tickets/{ticketId:guid}` | protected | authenticated-only + perm:support.manage | support.manage |
| Support | AssignTicket | POST | `/api/v1/tickets/{ticketId:guid}/assign` | protected | authenticated-only + perm:support.assign | support.assign |
| Support | CancelTicket | POST | `/api/v1/tickets/{ticketId:guid}/cancel` | protected | authenticated-only + perm:support.manage | support.manage |
| Support | CloseTicket | POST | `/api/v1/tickets/{ticketId:guid}/close` | protected | authenticated-only + perm:support.manage | support.manage |
| Support | ResolveTicket | POST | `/api/v1/tickets/{ticketId:guid}/resolve` | protected | authenticated-only + perm:support.manage | support.manage |
| Support | ResumeTicket | POST | `/api/v1/tickets/{ticketId:guid}/resume` | protected | authenticated-only + perm:support.manage | support.manage |
| Support | StartTicket | POST | `/api/v1/tickets/{ticketId:guid}/start` | protected | authenticated-only + perm:support.manage | support.manage |
| Support | WaitTicket | POST | `/api/v1/tickets/{ticketId:guid}/wait` | protected | authenticated-only + perm:support.manage | support.manage |
| Workbench | WorkbenchItems | GET | `/api/v1/workbench/items` | protected | authenticated-only |  |
| Workbench | WorkbenchOverview | GET | `/api/v1/workbench/overview` | protected | authenticated-only |  |
| Academy | CreateAssessment | POST | `/api/v1/workforce/assessments` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | DecideAssessment | POST | `/api/v1/workforce/assessments/{id:guid}/decision` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | SearchCourses | GET | `/api/v1/workforce/courses` | protected | authenticated-only + perm:users.read | users.read |
| Academy | CreateCourse | POST | `/api/v1/workforce/courses` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | EnrollMember | POST | `/api/v1/workforce/courses/{id:guid}/enrollments` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | AddCourseRevision | POST | `/api/v1/workforce/courses/{id:guid}/revisions` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | SetCourseStatus | POST | `/api/v1/workforce/courses/{id:guid}/status` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | SetEnrollmentStatus | POST | `/api/v1/workforce/enrollments/{id:guid}/status` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | AuthorizeEquipment | POST | `/api/v1/workforce/equipment-authorizations` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | SetAuthorizationStatus | POST | `/api/v1/workforce/equipment-authorizations/{id:guid}/status` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | AcknowledgeProcedure | POST | `/api/v1/workforce/procedure-acknowledgments` | protected | authenticated-only + perm:users.read | users.read |
| Academy | ListRequirements | GET | `/api/v1/workforce/requirements` | protected | authenticated-only + perm:users.read | users.read |
| Academy | CreateRequirement | POST | `/api/v1/workforce/requirements` | protected | authenticated-only + perm:users.manage | users.manage |
| Academy | TaskEligibility | GET | `/api/v1/workforce/tasks/{taskId:guid}/eligibility/{membershipId:guid}` | protected | authenticated-only + perm:tasks.read | tasks.read |
| Academy | TeamCapability | GET | `/api/v1/workforce/team` | protected | authenticated-only + perm:users.read | users.read |
| Health |  | * | `/health/live` | implicit-anonymous | (no authorization metadata) |  |
| Health |  | * | `/health/ready` | implicit-anonymous | (no authorization metadata) |  |
| OpenAPI |  | GET | `/openapi/{documentName}.json` | implicit-anonymous | (no authorization metadata) |  |
<!-- END GENERATED MATRIX -->

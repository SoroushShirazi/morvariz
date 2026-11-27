# Tenant Isolation Model — Morvariz

Status: living security model, verified by
`tests/DentalLab.IntegrationTests/TenantIsolationAssuranceTests.cs` (W1/Engineer 4).
Scope: the organization tenancy boundary for business data (cases, files,
invoices, inventory, production, quality, notifications, audit, analytics,
integrations, memberships, clinics). Platform-administration tenancy is a
separate privilege plane and is called out as residual risk (§9).

This document describes the mechanism that exists in the code today, not an
aspiration. Every claim below is anchored to a file and to a real HTTP/SQL
probe in the assurance suite.

## 1. Invariant

> A request authenticated with a membership in organization A must never read,
> mutate, enumerate, infer the existence of, or link to organization B's
> business records — regardless of path ids, headers, query parameters,
> pagination, sorting, search text, or background execution.

`INV-001` in the architecture notes is the same invariant. Tenant context is
**server-derived**, never client-supplied.

## 2. How tenant context is established

### 2.1 Login selects one membership from live database state

`AuthService.IssueForUserAsync` (`src/DentalLab.Application/Identity/AuthService.cs`)
loads the account's **active** memberships and:

- `organizationId` supplied → it must match one of *this account's* active
  memberships, otherwise `403 forbidden`; no token is minted.
- exactly one active membership → that membership is selected automatically.
- zero active memberships → a **memberless** token is issued (`memberless:true`,
  no org, no permissions).
- several active memberships and no selection → `requiresSelection:true` with
  the membership list and **no tokens**.

A cross-org user therefore gets a distinct token per selected organization;
there is no token that carries two tenant contexts.

### 2.2 Access-token claims

`JwtIssuer.IssueAccessToken` (`src/DentalLab.Infrastructure/Identity/Jwt.cs`)
writes: `sub`, `jti`, `membership_id`, `org`, optional `branch`,
`portal_clinic`, `perm[]`, `mv` (membership token version). The token is signed
but readable; no names, emails, clinical data, or secrets are embedded.

`org` is informational. The middleware never trusts it as the authorization
source; it re-resolves the membership by `membership_id` and uses the fresh
row's `OrgId`.

### 2.3 `MembershipScopeMiddleware`

`src/DentalLab.Api/Middleware/MembershipScopeMiddleware.cs` runs after
authentication and before authorization:

1. Anonymous request → pass through (endpoint policies decide).
2. `membership_id` / `mv` missing or malformed → memberless path. It is allowed
   only when the token has `memberless:true` **and** the endpoint is marked
   `[AllowMemberless]` (first-organization creation). Everything else is a
   generic `401 authentication.failed`.
3. Membership must exist, be `Active`, and its `TokenVersion` must equal `mv`.
   Any mismatch (removed, suspended, role/branch change, token replay after
   revoke) → generic `401` with no reason oracle.
4. Organization must exist and not be `Archived` → otherwise generic `401`.
5. Fresh permissions, owner flag, and dentist-portal scope are loaded from
   stores (never trusted from the token).
6. `MembershipContext` is stored in `HttpContext.Items` for endpoint handlers.
7. `ITenantScope.BeginScope(membership.OrgId)` is opened for exactly the
   request duration; disposing restores the previous ambient value.

The `org` claim is not read by the middleware. A forged `X-Org-Id`,
`X-Organization-Id`, `X-Tenant-Id`, or `orgId=/tenantId=/organizationId=` query
parameter is ignored: grep finds no production code reading those headers or
parameters, and the assurance suite verifies that sending all of them while
acting as A still returns A's rows only.

### 2.4 Memberless tokens

A memberless token is an authenticated identity with no membership. It can
reach only `[AllowMemberless]` endpoints (currently first-org creation). Every
tenant-scoped route is blocked by the middleware with `401`, before the
endpoint or service sees the request. The suite probes cases, files, invoices,
inventory, tasks, inspections, notifications, audit, analytics, integrations,
partners, memberships, clinics, and assets — all `401`.

## 3. How tenant context propagates

### 3.1 Ambient scope

`AsyncLocalTenantScope` (`src/DentalLab.Infrastructure/Tenancy/AsyncLocalTenantScope.cs`)
is a singleton whose value is `AsyncLocal<Guid?>`. It flows across `await` in
the request execution context, not across unrelated threads. Nested scopes
restore the previous value (the request scope is the only normal writer).

### 3.2 EF Core global query filters

`OperationsDbContext` applies a filter to every tenant-bound entity, for
example:

```csharp
modelBuilder.Entity<Case>().HasQueryFilter(c => c.OrgId == _tenantScope.CurrentTenantId);
modelBuilder.Entity<Invoice>().HasQueryFilter(i => i.OrgId == _tenantScope.CurrentTenantId);
modelBuilder.Entity<InventoryLot>().HasQueryFilter(l => l.OrgId == _tenantScope.CurrentTenantId);
modelBuilder.Entity<QualityInspection>().HasQueryFilter(i => i.OrgId == _tenantScope.CurrentTenantId);
modelBuilder.Entity<Notification>().HasQueryFilter(n => n.OrgId == _tenantScope.CurrentTenantId);
modelBuilder.Entity<AuditEvent>().HasQueryFilter(a => a.TenantId == _tenantScope.CurrentTenantId);
```

With **no ambient tenant** the comparison is against `NULL`, so every filtered
set returns zero rows. This is fail-closed: absence of context is not
"see everything".

### 3.3 Service and store convention

Services receive a `MembershipContext` explicitly (`ctx.OrgId`,
`ctx.MembershipId`, `ctx.IsOwner`, `ctx.Permissions`) and check ownership of
every loaded row (`row.OrgId != ctx.OrgId → not-found`). Stores use
`IgnoreQueryFilters()` plus an explicit `OrgId` predicate for defense in depth.
The filter is therefore a second layer, not the only layer.

## 4. Enforcement layers

| Layer | Mechanism | Failure mode |
|---|---|---|
| Token issuance | Server selects membership from live DB; foreign `organizationId` → 403 | No token for foreign org |
| Authentication | JWT issuer/audience/lifetime/signature; HS256 only | 401 |
| Membership freshness | `MembershipScopeMiddleware` re-loads membership + org + permissions + token version | Generic 401 |
| Ambient scope | `AsyncLocalTenantScope.BeginScope(orgId)` per request | Null/empty scope → filters fail closed |
| Route org check | Endpoints with `{orgId}` reject `ctx.OrgId != orgId` before services | 403 |
| Permission policy | `perm:{permission}` policy checks `MembershipContext.Has` (owner bypass) | 401/403 |
| Service ownership | Every row load checks `OrgId`, foreign ids → `not-found` | Blind 404 |
| EF query filter | Global filter on every tenant-bound entity | 0 rows with no scope; A rows only with A scope |
| Background workers | `IgnoreQueryFilters` + explicit `TenantId`; handlers must open scope or use explicit-tenant services | See §6 |

Every org-scoped route ends in one of 200/201 for the owning org, or 403/404
for a foreign probe. The suite asserts the **status** and that no tenant-B
marker string appears in the response body.

## 5. Legitimate cross-tenant / system paths

These are the only places where code may deliberately step outside one ambient
tenant. Each must be explicit, reviewable, and bound to a tenant predicate or a
documented platform authority.

| Path | File | Why it is legitimate | Guard |
|---|---|---|---|
| Outbox relay scan | `src/DentalLab.Infrastructure/Processing/OutboxRelay.cs` | A system worker must find due messages for all tenants | `IgnoreQueryFilters()` on the due scan; handler receives each event's `TenantId`; per-event dispatch is not tenant-filtered |
| Job runner claim | `src/DentalLab.Infrastructure/Processing/JobRunner.cs` | A system worker must claim jobs for all tenants | `IgnoreQueryFilters()` on due/claim queries; explicit `j.TenantId` on enqueue idempotency; handler receives `job.TenantId` |
| Audit reader | `src/DentalLab.Infrastructure/Audit/AuditReader.cs` | Org auditors read their own org; Identity Center reads the caller's own actor rows | `Where(a => a.TenantId == orgId)` for org reads; `Where(a => a.ActorId == actorId)` for `/me/activity` |
| Delivery lifecycle | `src/DentalLab.Infrastructure/Delivery/DeliveryLifecycleStore.cs` | Provider webhooks/retries are system-initiated | `IgnoreQueryFilters()` with explicit message/receipt keys; no user-facing org selector |
| Store reads | `src/DentalLab.Infrastructure/**/Stores/*.cs` | Load a row by global id, then let the service check `OrgId` | Every call site must compare `row.OrgId` to `ctx.OrgId`; foreign → not-found |
| Public branding lookup | `src/DentalLab.Infrastructure/Branding/OrganizationBrandingStore.cs` | A public hostname maps to one org's published branding | Lookup by domain/host; only published public fields are returned |
| Partner API authentication | `src/DentalLab.Application/Integration/PartnerAuth.cs` | An API key identifies one partner/org without a user session | Constant-time hash match, prefix narrowing, approved partner + scope, `PartnerContext.OrgId` used for every query |
| SaaS/platform administration | `src/DentalLab.Infrastructure/Saas/*` | Operators manage tenants, billing, entitlements | Separate platform operator gate (`SaasPlatformAccess`/`RequireOperator`), never `IsOwner`; out of scope for this suite |

The assurance suite drives the job and outbox workers and confirms that with
**no ambient tenant** a tenant-filtered read returns 0 rows, while the explicit
system path (`IgnoreQueryFilters().Where(x => x.OrgId == tenantId)`) returns
exactly that tenant's rows. Ignoring filters **without** a tenant predicate is
visibly cross-tenant (2 rows for two orgs) and is therefore not a safe default.

## 6. Background work contract — observed behavior (finding)

`IJobHandler`/`IIntegrationEventHandler` receive a `tenantId` argument but the
runner does **not** open an ambient scope around handler execution:

- `JobRunner.RunOneAsync` (`src/DentalLab.Infrastructure/Processing/JobRunner.cs`)
  claims with `IgnoreQueryFilters`, then calls
  `handlers[0].ExecuteAsync(job.PayloadJson, job.TenantId, ct)` with no
  `BeginScope`. The probe handler observes `ITenantScope.CurrentTenantId == null`.
- `OutboxRelay.DispatchOneAsync` (`src/DentalLab.Infrastructure/Processing/OutboxRelay.cs`)
  dispatches handlers with no `BeginScope`; the probe observes `null` as well.

Consequences:

- **No cross-tenant leak was observed.** With a null scope, tenant-filtered
  DbSets return zero rows (fail-closed).
- **Correctness risk:** any future handler that reads a tenant-filtered DbSet
  without opening its own scope will silently see nothing. Current production
  handlers either open a scope explicitly
  (`DocumentProcessingJobHandler` does `tenantScope.BeginScope(tenantId)`) or
  use services that take an explicit org id (`ReportRunJobHandler` →
  `ReportRunService`).
- **Auditability:** the bypass is a literal `IgnoreQueryFilters()` call in the
  worker, easy to review. There is no shared `ISystemTenantAccess` abstraction
  that would make a new bypass fail code review automatically.

Recorded as **W1-4-F1** in §9. Recommended fix (production code, not applied
by this workstream): have the runner/relay open
`using var scope = tenantScope.BeginScope(job.TenantId)` around the handler
call, and keep passing `TenantId` explicitly so handlers cannot accidentally
rely on ambient state.

## 7. Non-JWT tenant planes

- **Partner API (`X-Api-Key`)**: `PartnerAuth.ResolveWithIdentityAsync` resolves
  a credential to exactly one `PartnerContext.OrgId`; every partner query takes
  that org id explicitly. Existing `PartnerApiContractTests` cover unknown key,
  revoked/rotated key, scope denial, and cross-org isolation (blind 404/empty).
- **Dentist portal**: `portal_clinic` is informational; the middleware re-reads
  the `DentistPortalScope` store per request and the service re-checks the case
  clinic. Portal endpoints are not in this suite's main matrix; they remain a
  separate, narrower scope.
- **Platform administration / SaaS**: operator-gated, intentionally
  cross-tenant. Not part of organization-tenant isolation.

## 8. Assurance suite

File: `tests/DentalLab.IntegrationTests/TenantIsolationAssuranceTests.cs`.

It creates `Morvariz_W1_4_Tenant` (compatibility level 150), migrates it, and
runs real HTTP through `ApiFactory` (`WebApplicationFactory<Program>`) against
real SQL. Arrange uses the same DI graph as the API (`TestServices`) and real
persisted rows. Probes are real bearer-token requests; no service call is used
as a substitute for the HTTP boundary.

Command (PowerShell, from the repository root):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/ensure-database.ps1 -Database Morvariz_W1_4_Tenant

dotnet ef database update --project src/DentalLab.Infrastructure --startup-project src/DentalLab.Api `
  --connection "Server=localhost;Database=Morvariz_W1_4_Tenant;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"

$env:DentalLab_TestConnection = "Server=localhost;Database=Morvariz_W1_4_Tenant;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj -m:1 `
  --filter "FullyQualifiedName~TenantIsolationAssurance"
```

### 8.1 Area × attack matrix

| Area | Guessed id (IDOR) | List leak under crafted filters | Forged header/query | Memberless token | Cross-org member | Background |
|---|---|---|---|---|---|---|
| Cases | `GET /api/v1/cases/{B}` → 404 | `q=B patient marker`, closed cases, sort, page 97 → no B | headers + query → A rows only; path B → 403 | 401 | A token A list; B token B list; cross detail 404 | DB filter exact |
| Case assets/files | `GET /files/{B}`, `/content` → 404; attach B asset to A case → 404 | `q=B filename` → no B | path B → 403 | 401 | — | DB filter exact |
| Invoices | `GET /invoices/{B}`, `/pdf`, payment → 404 | list and foreign `caseId` filter → no B | path B → 403 | 401 | — | DB filter exact |
| Inventory items/lots | `GET /inventory/items/{B}` → 404; lot trace on B item → 404 | `q=B SKU`; balances foreign item → 404 | path B → 403 | 401 | A/B SKU lists separate | DB filter exact |
| Production tasks | `POST /tasks/{B}/start` → 404 | foreign `caseId` filter → 404 | path B → 403 | 401 | — | probe job explicit tenant |
| Quality inspections | workspace with B case/inspection → 404 | case inspection list / pending review → no B | path B → 403 | 401 | — | DB filter exact |
| Notifications | `PATCH /notifications/{B}/read` → 404 | inbox no B id | forged headers/query → no B | 401 | A/B inboxes separate | — |
| Audit events | no single-event route; foreign org path and foreign `resourceId`/`actor` / export probes | no B rows | path B → 403 (with required page params) | 401 | — | relay materializes rows; DB filter exact |
| Reports/analytics | runs/execute/delete B report → 404 | report list, clinic analytics, executive → no B | path B → 403 | 401 | — | report handler explicit tenant |
| Integrations/webhooks | connector GET/status B → 404; partner credentials B → 404 | connector/partner lists → no B | path B → 403 | 401 | — | outbox probe explicit tenant |
| Memberships/users | effective-permissions/suspend B membership → 404 | member search by B email → no B | path B → 403 | 401 | both memberships present, per-org contexts | DB filter exact |
| Clinics | `GET /clinics/{B}`, statement → 404 | `q=B clinic` → no B | path B → 403 | 401 | — | DB filter exact |

Additional assertions:

- Every denied probe checks the body for tenant-B marker data (patient ref,
  clinic name, SKU, lot, task title, asset filename, report/connector/partner
  names, B email). Echoing the *requested* id in a 404 detail is not treated as
  a data leak.
- Cross-org user: two real logins (`organizationId=A`/`B`), separate tokens,
  separate lists, separate notifications, separate inventory; path swap 403;
  login without selection returns `requiresSelection:true` and no tokens.
- Memberless: 16 tenant URLs + one write, all 401 with
  `authentication.failed`.
- Forged context: path B on 12 org routes → 403; `X-Org-Id`,
  `X-Organization-Id`, `X-Tenant-Id`, `X-Org`, `orgId`, `tenantId`,
  `organizationId` on A routes → A data only; login asking for B while not a
  member → 403.
- No-ambient-tenant DB: 14 tenant-bound DbSets return 0 rows; scoped reads
  return exactly one org; disposal restores 0; `IgnoreQueryFilters` without a
  predicate shows 2 (proving the bypass is real).
- Background: real `JobRunner` and `OutboxRelay` execute probe handlers with
  null ambient tenant, 0 filtered rows, exactly 1 explicit-tenant row, 2
  unfiltered rows; durable rows keep their `TenantId` and reach terminal state.

### 8.2 Observed run

Last verified run (local SQL Server 2019, `Morvariz_W1_4_Tenant`):

```text
Test Run Successful.
Total tests: 8
     Passed: 8
 Total time: 2.2100 Minutes
```

## 9. Findings and residual risk register

Severity is relative to the tenant boundary. "Leak" means another tenant's
business data was returned; none was observed.

| Id | Finding | Evidence | Impact | Recommendation |
|---|---|---|---|---|
| W1-4-F1 | `JobRunner`/`OutboxRelay` execute handlers with no ambient tenant scope. | `Background_Workers_With_No_Ambient_Tenant_Do_Not_Read_Cross_Tenant_Silently` asserts `AmbientTenant == null`, filtered rows `0`, explicit tenant rows `1`. Code: `JobRunner.RunOneAsync`, `OutboxRelay.DispatchOneAsync`. | No leak observed (fail-closed). Future handler reading a filtered DbSet silently sees nothing. | Open `BeginScope(tenantId)` in the workers around handler dispatch; keep explicit tenant argument. |
| W1-4-F2 | Foreign-org audit path without `page`/`pageSize` returns `422` before the path-org check. | Initial probe `GET /api/v1/orgs/{foreign}/audit` → 422 "Required parameter int page"; with `?page=1&pageSize=10` → 403. | Status/route-shape oracle; no data. | Give `page`/`pageSize` defaults (`= 1` / `= 50`) or enforce the path-org check in an endpoint filter. |
| W1-4-F3 | Case numbers are org-local and collide (`C-2026-0001` in both test orgs). | First list run false-positive: A's list contained its own `C-2026-0001`, identical to B's number. | Display numbers are not globally unique; using them as tenant/authorization keys would be unsafe. GUIDs are used on the API. | Document "case number is not an identity"; keep all authz on `CaseId`+`OrgId`; partner lookup stays org-scoped. |
| W1-4-F4 | Identity Center `/api/v1/me/activity` returns the caller's audit rows from **all** tenants, including after the other membership is removed. | `Identity_Activity_Is_Actor_Scoped_But_Cross_Tenant_By_Design` asserts a B-tenant row under an A-scoped token, then removes the B membership and re-asserts the row is still returned; all rows have `actorId == token subject`. | Deliberate user-owned security history, but it violates strict per-session org scoping and survives membership revocation. A stolen A token can read the user's own B actions. | Either filter by the current membership org, or require a live membership in each row's tenant before returning it; otherwise label it as an explicit exception in the UI. |
| W1-4-F5 | No database row-level security; isolation is application + EF filters. `IgnoreQueryFilters()` appears in many store reads and relies on every service to add `OrgId`. | `grep` counts ~40 store files using `IgnoreQueryFilters`; suite verifies the current areas only. | One missing `OrgId` check or raw SQL path is a cross-tenant read. | Architecture test/analyzer: `IgnoreQueryFilters` allowed only in an explicit allowlist (workers, audit, delivery, branding lookup, partner auth); require an adjacent tenant predicate. Consider SQL Server RLS/security predicates as defense in depth. |
| W1-4-F6 | Platform/SaaS operator paths are intentionally cross-tenant and not covered by this suite. | `SaasPlatformService`, `DeliveryAdminService`, tenant registry/entitlements. | Separate privilege plane; a compromised operator account sees many tenants. | Keep platform-admin authz separate; add a dedicated platform-plane assurance suite. |
| W1-4-F7 | Public branding resolves an org by hostname/domain without an ambient tenant. | `OrganizationBrandingStore` uses `IgnoreQueryFilters` by domain/org. | Returns only published public branding; no business data. | Keep publication allowlist; never add unpublished or private fields to this lookup. |
| W1-4-F8 | `AsyncLocal` tenant scope can flow into child tasks started inside a request. | `AsyncLocalTenantScope` semantics; no test creates a detached task. | Usually correct; a fire-and-forget task may outlive the request and its scope disposal. | Prefer explicit tenant capture for detached work; do not rely on request-lifetime ambient state in background tasks. |

Controls that held (not findings):

- No production code reads `X-Org-Id`, `X-Organization-Id`, `X-Tenant-Id`, or
  `orgId`/`tenantId` query parameters to select a tenant.
- A foreign `organizationId` on login is rejected with `403`; it cannot mint a
  token.
- Memberless tokens are challenged on every probed tenant surface.
- Every probed list endpoint returned only the caller's org rows (or a blind
  404 for a foreign filter).
- Foreign ids are blind `404`s; the response may echo the *requested* id but no
  tenant-B data.

## 10. Reviewer checklist for new code

1. New entity has `OrgId`/`TenantId` and a global query filter.
2. New endpoint with `{orgId}` rejects `ctx.OrgId != orgId` before any service.
3. New store read uses either the ambient filter or
   `IgnoreQueryFilters().Where(x => x.OrgId == orgId)` — never unfiltered.
4. New service row load checks `row.OrgId == ctx.OrgId` and returns `not-found`.
5. New background handler opens `BeginScope(tenantId)` or calls an
   explicit-tenant service; no ambient-only reads.
6. New cross-tenant/system query is added to §5 and has an explicit tenant
   predicate or platform authority.
7. New test adds a real HTTP probe for IDOR, list leak, forged context, and
   memberless access — not only a service call.

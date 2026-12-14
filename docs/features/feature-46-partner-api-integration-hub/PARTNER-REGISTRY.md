# Partner Registry

Model: `PartnerApplication` (`Domain/Integration/PartnerEcosystem.cs:35`).

## Fields

`PartnerId`, `OrgId`, `Name` (2–200), `ApplicationName` (2–200),
`Contact` (≤200, optional), `Documentation` (≤2000, optional),
`ApprovedScopes` (comma CSV, empty until approval), `Status`, `IsTest`
(default true), `DecidedByMembershipId`, `DecidedAtUtc`, `DecisionNote`
(≤1000), `CreatedByMembershipId`, `CreatedAtUtc`, `UpdatedAtUtc`,
`RowVersion` (optimistic concurrency).

## Lifecycle

`Draft → PendingReview → Approved | Suspended | Revoked`
(`PartnerStatus`, `PartnerEcosystem.cs:7`). `RegisterAsync` always creates
`PendingReview` with empty `ApprovedScopes` — requested scopes are recorded
only in the `partner.registered` audit detail; nothing is usable before
approval. `DecideAsync` accepts `Approved | Suspended | Revoked |
PendingReview`; `Approved` requires ≥1 supported scope.

Suspension blocks auth immediately: `PartnerAuth.ResolveAsync` returns 403
"Partner is not approved." for any non-`Approved` status, and the v1
`Partner()` helper logs it as redacted `AuthFailure` telemetry. History is
retained — rows and `partner.decided` audit entries are never deleted.

## Admin operations

- `POST /api/v1/orgs/{orgId}/partners` → register (`perm:partners.manage`).
- `POST .../partners/{partnerId}/decision` → decide (`perm:partners.manage`).
- `GET .../partners`, `GET .../partners/{id}/credentials` → read
  (`perm:partners.read`). Writes are blocked for suspended orgs.

## Isolation

Service lookups are org-pinned: cross-org ids return `404 partner`, never
data (`PartnerService.GetAsync`, `ListAsync` filtered by `ctx.OrgId`).
HTTP layer additionally requires `ctx.OrgId == orgId` (else 403), and
credential/subscription lookups blind-404 across orgs. Covered by
`PartnerV1_CrossOrg_Isolation_Blind_404`.

# Feature 44 — Security and Isolation

## 1. Authentication and context

Every endpoint is inside `MapGroup("/api/v1/orgs").RequireAuthorization()`. The existing
`MembershipScopeMiddleware` revalidates, per request:

- membership exists and is `Active`,
- token version matches the stored version,
- organization exists and is not archived,
- permissions and owner flag are read from the store (never from the token alone),
- the tenant scope is pushed into `ITenantScope` for EF query filters.

`orgId` in the route must equal `ctx.OrgId`. A mismatched organization returns
`403` without confirming whether the target exists.

## 2. Permission matrix

| Capability | Permission | Additional rule |
|---|---|---|
| Read metric catalog definitions | `reports.view` | — |
| List saved reports | `reports.view` | own + shared only |
| Create a saved report | `reports.view` | active organization |
| Execute a report | `reports.view` | owner, shared-to-org, or `users.manage` |
| Read run history / artifacts | `reports.view` | same visibility as execution |
| Export CSV | `reports.export` | same filters/scope as execution |
| Share / unshare | `reports.view` | owner or `users.manage` |
| Schedule / enable / remove | `reports.schedule` | owner or `users.manage` |
| Delete a report | `reports.view` | owner or `users.manage` |
| Data-quality findings | `users.read` | unchanged |
| Scheduled background run | live `reports.view` **and** active membership | re-resolved at run time |

The owner flag short-circuits `Has()` for organization owners, consistent with the rest
of the platform.

`reports.export` and `reports.schedule` already existed in `PermissionCatalog`; they
were unused before Feature 44. No new permission was invented.

## 3. Tenant and organization isolation

- `ReportRuns` and `ReportSchedules` carry `OrgId` and have fail-closed EF query filters
  on `_tenantScope.CurrentTenantId`; stores additionally filter by `OrgId` explicitly
  and use `IgnoreQueryFilters` only for system reads (monitor, jobs) where the tenant is
  known from the queue row.
- Cross-organization execution/history/delete are blind `not-found`; listing returns
  only the caller's organization.
- The scheduled handler validates that the membership, definition and tenant agree
  before executing; the tenant comes from the queue row, not the JSON payload.

## 4. Branch isolation (Feature 43 integration)

- A branch-scoped member (`ctx.BranchId != null`) always executes with their own branch.
  The saved `branchId` is **replaced**, not merged, so a crafted saved filter cannot
  widen access.
- The same override is applied to scheduled runs, because the context is rebuilt from
  live membership state (including `BranchId`).
- Branch identity/administration remains Feature 43 — no branch management is duplicated.

## 5. Private vs shared reports

A report is readable when the caller is the owner, the report is shared to the
organization, or the caller holds `users.manage` (manager override, same rule used for
delete). Holding `reports.view` alone does **not** reveal another member's private
report — neither by list nor by direct id. Ids of foreign reports return `forbidden`
(same organization) or `not-found` (foreign organization), so existence is not
confirmed across tenants.

## 6. Export protection

- Permission is checked **before** execution; no bytes are produced on failure.
- The export calls the same execution path as the on-screen run, so filters, branch
  forcing and unavailable-section handling are identical.
- Long-form flattening only serializes the executed snapshot; no additional query can
  add columns or rows.
- Formula-injection guard: text cells starting with `= + - @ TAB CR` are prefixed with
  `'`; numbers keep raw invariant text (a negative number is not a formula).
- RFC-4180 quoting and UTF-8 BOM; filenames are derived from the report name (letters,
  digits, space, dash, underscore only).
- Every export is audited as `analytics.report.exported`.

## 7. Audit events

| Event | Trigger |
|---|---|
| `analytics.report.saved` | create |
| `analytics.report.deleted` | delete (also removes artifacts/schedules) |
| `analytics.report.shared` / `.unshared` | visibility change |
| `analytics.report.executed` | manual execution (success or failure) |
| `analytics.report.exported` | successful server export |
| `analytics.report.scheduled` | schedule create/update |
| `analytics.schedule.enabled` / `.disabled` / `.removed` | schedule lifecycle |
| `analytics.report.scheduled-run` / `.scheduled-failed` | background execution outcome |

Actor is always the server-side `ctx.MembershipId`; no client-supplied actor is trusted.

## 8. Negative tests actually executed

All in `tests/DentalLab.IntegrationTests/AnalyticsExecutionTests.cs` (Test DB only):

1. **Private report of another member** → execution `forbidden`; list empty.
2. **Sharing by a non-owner without `users.manage`** → `forbidden`.
3. **Shared report visible/executable** by an org member with `reports.view`.
4. **Cross-organization** list/execute → empty / `not-found` (even when shared in its own org).
5. **Export without `reports.export`** → `forbidden` (owner succeeds).
6. **Schedule without `reports.schedule`** → `forbidden`; unsupported frequency → `validation`.
7. **Branch-scoped context** overrides a conflicting saved `branchId`.
8. **Inverted date range** in a saved definition → `validation`, failed artifact retained.
9. **Revoked/invalid scheduling member** → `conflict`, no artifact.
10. **Deletion** removes schedules and artifacts; history becomes `not-found`.

HTTP-level status mapping is the shared `ProblemFactory` (used by every endpoint);
browser evidence is read-only for an owner account, so the 403 screens are not
screenshot-able without a second seeded role. This is stated in KNOWN-LIMITATIONS.

## 9. Remaining risks

- `users.manage` grants read access to any report in the organization. This mirrors the
  existing delete rule for saved reports; it is intentional manager oversight, audited.
- Notification payload contains the report id only; the UI resolves nothing beyond the
  recipient's own permissions, so a notification cannot become an access grant.
- Run artifacts are snapshots; if a metric's semantics change, old `ResultJson` remains
  as executed. The pinned/current version note makes this explicit rather than silently
  recomputing.

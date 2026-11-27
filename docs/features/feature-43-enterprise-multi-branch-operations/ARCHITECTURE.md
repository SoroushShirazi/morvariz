# Feature 43 — Architecture

## Boundaries (reused, not duplicated)

| Concern | Owner | Feature 43 involvement |
|---|---|---|
| Tenant = Organization (`OrgId`) | `Domain/Organization` + M04 tenant filters | Unchanged; branch never becomes a tenant |
| Branch entity + lifecycle | `OrganizationService` / `BranchEndpoints` (M04/M81) | Reused; no new branch CRUD |
| Membership + roles/permissions | `MembershipService`, `RoleService`, `PermissionCatalog` | Reused; `Membership.BranchId` = data scope |
| Case branch routing | `CaseBranchService`, `Case.BranchId`, `CaseBranchTransfer` | Extended: acceptance lifecycle + scope enforcement |
| Workcells | `WorkcellService` + `Workcell.BranchId` | Extended: branch scope |
| Enterprise overview / finance slices | `EnterpriseService` (Batch88) | Extended: scoped branches + consolidated statements + capacity |
| Scheduling capacity source | `ISchedulingStore` (plans/versions/allocations) | Read-only aggregation for cross-branch capacity |
| Invoicing | `FinanceService` A1 snapshots | Read-only aggregation (`Invoice → Case → BranchId`); no new ledger |
| Audit | `IAuditWriter` outbox pipeline | Every new mutation audited (`case.branch-transfer-*`) |

## Branch data-scope model (the audit's top gap, now enforced)

- `BranchScope` (`Application/Enterprise/BranchScope.cs`) is the single policy:
  - `IsScoped(ctx)` ⇔ `Membership.BranchId != null`.
  - `CanAccess(ctx, recordBranchId)` ⇔ org-wide OR record branch equals the
    member's branch (unassigned = org-level; invisible to scoped members).
- Permission evaluation stays org-wide (no second role system — Batch48/88
  invariants preserved).
- Enforcement points (server-side, defense in depth):
  - `CaseService`: `GetAsync` (blind 404), `SearchAsync` (store-level
    `branchId` filter), `CreateAsync` (scoped members can only create in their
    branch), `AssignAsync` (own-branch cases only).
  - `CaseBranchService`: list/transfer request/accept/decline restricted to the
    member's branch; org-wide members see the whole org.
  - `WorkcellService`: search forced to the member's branch; foreign workcell
    reads are blind 404s; scoped creation limited to the own branch.
  - `EnterpriseService`: overview branch rows filtered to the member's branch;
    consolidated statements and capacity rows filtered likewise.

## Transfer acceptance lifecycle

`CaseBranchTransfer.Status` ∈ {Pending, Accepted, Declined} (+ decider fields,
M120). `RequestTransferAsync` records a **Pending** transfer and the case does
NOT move; `AcceptTransferAsync` (receiving branch or org-wide member) moves the
case in one unit of work with an event and audit; `DeclineTransferAsync`
requires a reason and leaves the case in place. The pre-existing direct
`assign-branch` (org admin) remains the immediate path and stamps Accepted.

## Consolidated statements (no new ledger)

`EnterpriseService.GetBranchFinanceAsync` derives per-branch invoiced/paid/
outstanding from the existing billing rows (`Invoice → Case.BranchId`) and
groups payments per invoice. Currency-separated; bounded read (500 invoices,
`Truncated` flag); branch-scoped members receive their branch only. No targets,
no rankings, no FX.

## Cross-branch capacity (real rows only)

`GetBranchCapacityAsync(window)` per active branch: active case count (store
`branchId` filter), active workcell count, and scheduled allocations counted
from published/active plans' current versions inside the window. Honest
`NoCapacity` flag when both workcells and allocations are zero. Window bounded
to 366 days.

## Frontend

`EnterpriseCenter` gains: branch-scope context pill (scoped vs org-wide),
`Branch transfers` tab (pending inbox with accept + reason-required decline),
`Cross-branch capacity` tab (date window + per-branch rows), and a consolidated
statements block inside `Finance`. Localized in fa/en/ar/de via
`branchStrings.ts`; all numbers come from the authorized API.

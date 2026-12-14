# Feature 43 — Domain, Ownership & Permissions

## Hierarchy (verified, unchanged)

SaaS platform → **Organization (tenant)** → **Branch (sub-scope / operating
site)** → Workcell (work-center) / Stock location. There is no Department or
Team entity in the product; none was invented (Batch48/88 decision).

## Entity ownership matrix (branch-aware surfaces)

| Entity | Org-owned | Branch field | Branch-scoped reads | Notes |
|---|---|---|---|---|
| `Organization` | tenant root | — | — | Branch never a tenant |
| `Branch` | yes | itself | list via `branches.manage`/read | Lifecycle: create/update/deactivate/reactivate; no delete |
| `Membership` | yes | `BranchId?` | branch listing | Scoped = data scope; roles stay org-wide |
| `Case` | yes | `BranchId?` | enforced (Get/Search/Create/Assign) | Moves only via transfer history |
| `CaseBranchTransfer` | yes | From/To | enforced | Pending → Accepted/Declined (M120) |
| `Workcell` | yes | `BranchId?` | enforced (Search/Get/Create) | Corrected in Feature 43 |
| `Equipment` | yes | `BranchId?` | equipment module (existing) | Not re-scoped in this feature |
| `StockLocation` | yes | `BranchId?` | inventory module (existing) | Not re-scoped in this feature |
| `PurchaseRequest` | yes | `BranchId?` | procurement module (existing) | Not re-scoped in this feature |
| `SchedulePlan` | yes | `BranchId?` | capacity read | Used by cross-branch capacity |
| `Invoice` | yes | via Case | consolidated statements | No new ledger; derived read |

Scope note: Feature 43 enforces the branch boundary on cases, transfers and
workcells (the surfaces the authoritative audit names), plus the new branch
rollups. Equipment/stock/procurement rows already carry branch fields and stay
under their modules' org-level rules; extending the same policy there is listed
as follow-up work in KNOWN-LIMITATIONS.md.

## Membership model

- One membership per (user, org). `Membership.BranchId` optionally pins the
  member to a branch; `null` = org-wide.
- Roles/permissions remain org-wide (`PermissionCatalog`, owner bypass,
  suspended-org write block). Branch scope is a **data boundary**, not a role.
- Changing the branch bumps `TokenVersion` (fresh claims) and is audited
  (`membership.branch-changed`).
- Branch deactivation is blocked while active members are scoped to it
  (existing guard).

## Permission matrix (Feature 43 operations)

| Operation | Permission | Scope rule |
|---|---|---|
| Read branches / enterprise overview | existing read perms | scoped members: own branch rows only |
| Request/accept/decline transfer | `cases.assign` | scoped: own branch only; org-wide: any |
| Direct branch assignment | `cases.assign` | same as above |
| Read pending inbox | `cases.read` | scoped: own branch; org-wide: org |
| Workcell create / read | `equipment.manage` / `equipment.read` | scoped: own branch |
| Consolidated statements | `finance.read` | scoped: own branch rows |
| Cross-branch capacity | `tasks.read` | scoped: own branch rows |
| Branch CRUD (existing) | `branches.manage` | org-level |

## Lifecycle rules (transfer)

- Transfer target must be an active branch; source must be the case's current
  branch (or unassigned).
- Pending transfers cannot be accepted twice (409) or accepted by a member
  scoped to another branch (blind 404).
- Accepting when the target branch was deactivated in the meantime → 409.
- Declines require a reason (3–1000 chars) and never move the case.

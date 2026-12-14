# Feature 43 — Known Limitations

1. **Branch scope is enforced on the audit-named surfaces** (cases, transfers,
   workcells) plus the new branch rollups. Equipment, stock locations and
   procurement rows already carry `BranchId` but remain under their modules'
   org-level authorization; extending `BranchScope` there is follow-up work, not
   silently claimed as done.
2. **Roles remain org-wide.** Branch scoping is a data boundary via
   `Membership.BranchId`; there is no per-branch role assignment (the product has
   no department layer — Batch48/88 forbids inventing one).
3. **No branch P&L targets or rankings.** Consolidated statements are derived
   amounts (invoiced/paid/outstanding) with no targets, margins or FX; the
   capacity view counts real work, no utilization targets.
4. **Bounded reads.** Consolidated statements read up to 500 invoices and
   expose a `Truncated` flag; capacity is computed per active branch with the
   existing scheduling stores (bounded by the product's plan/version model).
5. **No branch switcher for org-wide users.** Branch context is a data scope,
   not a UI switching session; org-wide users see all branches. Scoped members
   see their branch and an explicit scope pill. A multi-branch "active branch"
   session selector was not added because the authoritative audit defines
   branch as a scope/filter, not a tenant-like context to switch.
6. **Direct assignment vs transfer.** `assign-branch` (org admin) stays an
   immediate, audited move; inter-branch transfers now require acceptance. Both
   are recorded; old rows default to `Pending` in the new status column.
7. **No load/soak benchmarks.** Capacity and statements are bounded queries;
   no measured large-scale numbers are claimed.

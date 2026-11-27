# Feature 43 — DISCOVERY.md (Enterprise Multi-Branch Operations)

## Source-of-truth findings (mandatory discovery)

**Authoritative source searched.** The repository contains NO document that lists
Feature 43 as a numbered "component list" (unlike Feature 42's twelve components).
Exhaustive search locations and results:

| Search location | Result |
|---|---|
| `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md` | **The only document naming "Feature 43 — Enterprise Multi-Branch Operations"** (§Feature 43, line 1547 + matrix row 1848). Defines actual implementation, problems and remaining work. |
| `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-07 "Enterprise identity and branch boundaries" (Feature IDs: 43, 48) | Authoritative backlog: "branch row filters/roles if branch must isolate"; acceptance "branch isolation tests". Identity items (MFA/SSO/platform-admin) belong to Feature 48 and were not absorbed. |
| `docs/enterprise/batch-48/{multi-location-operations,enterprise-operating-models,enterprise-identity-and-delegation}.md` | Domain definition of Branch ("lab-internal operating site / staffing scope; `Membership.BranchId?`; `branches.manage`; not an isolation boundary") — consistent with the audit. |
| `docs/product/batch-88/{branch-and-facility-lifecycle,membership-and-location-permissions,MASTER-BATCH-88-REPORT,governance-and-administration}.md` | Implemented lifecycle evidence ("BranchId is routing/attribution, never a security boundary") — consistent. |
| `docs/product/roadmap.md`, `docs/roadmap/*`, `docs/execution/ERP_EXPANSION_ROADMAP.md` | No Feature-43 component enumeration; batch-88 docs cross-checked instead. |

**Conclusion (recorded, not silently chosen):** the canonical Feature 43 scope is
derived from the audit's **H. Remaining work** + backlog **P1-07** — cross-checked
against batch-48/88 domain docs, the domain glossary, and UAT-11 closure. All
copies agree; no conflicts were found.

## Authoritative source (exact, with locations)

The repository contains **no numbered per-component list** for Feature 43. The
canonical scope is the union of the authoritative remaining-work statements
(all consistent, no conflicts):

| Source | Location | What it defines |
|---|---|---|
| **50-feature audit** | `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md` §Feature 43 (line 1547) + matrix row 1848 + risk A-09 | Names "Feature 43 — Enterprise Multi-Branch Operations"; current state, problems, remaining work |
| **Official backlog** | `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-07 "Enterprise identity and branch boundaries" (Feature IDs: 43, 48) | "branch row filters/roles if branch must isolate"; acceptance "branch isolation tests" (identity items belong to Feature 48) |
| Domain definitions | `docs/enterprise/batch-48/*`, `docs/domain/glossary.md` (Branch) | Branch = operating site / sub-scope / staffing scope, never a tenant |
| Implemented evidence | `docs/product/batch-88/*`, `docs/product/batch-99/uat-11-multi-branch-access.md` | Branch lifecycle, finance attribution rules, UAT-11 closure |

## Canonical Feature 43 scope (6 items)

1. **Branch security boundary** — decide and enforce; `Membership.BranchId`/JWT
   claim exist but no read/write filter by caller branch (a Branch-A member can
   read Branch-B records with org permissions). ← the audit's top gap.
2. **Branch-scoped roles / row filters** — branch-scoped data access.
3. **Transfer acceptance / receive** — `CaseBranchTransfer` records moves but has
   no accept/receive step (no status machine).
4. **Consolidated multi-branch statements** — per-branch financial rollup + org total.
5. **Cross-branch capacity** — capacity view across branches (no cross-branch
   capacity/scheduling exists).
6. **Branch switcher UX** — audit D: "no branch switcher"; branch is a
   filter/context, not visible context for branch-scoped staff.

## Existing implementation (reused — no duplicates)

| Capability | Files |
|---|---|
| `Branch` entity + lifecycle (create/update/deactivate/reactivate; no delete; deactivate blocked by scoped members) | `Domain/Organization/Organization.cs`, `OrganizationService`, `BranchEndpoints` (Governance) |
| `Membership.BranchId?` + JWT `branch` claim | `Domain/Identity/Membership.cs`, `MembershipContext.BranchId` |
| Case branch routing + recorded transfers (no status) | `Domain/Cases/CaseBranchTransfer.cs`, `Application/Enterprise/CaseBranchService.cs` (`AssignBranchAsync`, `ListTransfersAsync`) |
| Branch-scoped data rows | `Case.BranchId`, `Workcell.BranchId`, `Equipment.BranchId`(+intelligence), `StockLocation.BranchId`, `PurchaseRequest.BranchId`, `InventoryCount.BranchId`, `QualityRelease.BranchId`, `SchedulePlan.BranchId`, `Automation.BranchId` |
| Enterprise overview + workcells + agreements | `Application/Enterprise/{EnterpriseService,WorkcellService,ClinicAgreementService}.cs`, `EnterpriseEndpoints.cs` |
| Branch analytics | `Application/Analytics/BranchAnalyticsService.cs` |
| Frontend | `pages/EnterpriseCenter.tsx` (overview/branches/workcells), `pages/Governance.tsx` (branch CRUD), `Inventory.tsx`/`Procurement.tsx` branch fields |
| Tests | `EnterprisePlatformTests` (8), `EnterpriseTenantIsolationTests`, `enterprise.spec.ts` |

## Boundary decisions (documented)

- Branch remains a **sub-scope, never a tenant** (M04/M81/Batch88 invariant).
- Branch-scoped membership (`BranchId != null`) = data scope for branch-aware
  modules; org-wide membership (`BranchId == null`) = unchanged full visibility.
  Permission evaluation stays org-wide (no second role system — the repo has no
  department layer and the docs forbid inventing one).
- Transfer acceptance: transfers gain `Pending → Accepted/Declined`; the existing
  direct `assign-branch` (org admin) stays as the immediate path.
- Consolidated statements aggregate the existing `billing` invoices via
  `Invoice → Case → BranchId` (derived view, no new ledger).
- Cross-branch capacity is computed from real rows (workcells, active cases,
  schedule allocations) — never invented numbers.

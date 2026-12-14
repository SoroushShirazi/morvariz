# Feature 43 — FINAL REPORT (Enterprise Multi-Branch Operations)

## A. Feature identity

- Group 6 — Commercial / Enterprise
- Feature 43 — Enterprise Multi-Branch Operations
- Branch `master`, HEAD `f856007`, working tree uncommitted (no commits made).

## B. Authoritative roadmap

- **Source document:** `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md`
  (the only document naming Feature 43), cross-checked against
  `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-07 (Feature IDs: 43, 48),
  `docs/enterprise/batch-48/*`, `docs/product/batch-88/*`,
  `docs/domain/glossary.md` (Branch), and
  `docs/product/batch-99/uat-11-multi-branch-access.md`.
  Full source-by-source comparison and requirement-by-requirement mapping:
  `DISCOVERY.md` + `TRACEABILITY.md` (no conflicts; identity items belong to
  Feature 48 and were not absorbed).
- **Exact canonical scope** = the audit's H. Remaining work + backlog P1-07
  (all copies agree; no conflicts):
  1. Decide and enforce the branch security boundary.
  2. Branch-scoped roles / row filters.
  3. Transfer acceptance / receive.
  4. Consolidated multi-branch statements / P&L.
  5. Cross-branch capacity.
  6. Branch switcher UX (audit section D gap).
- **Component count:** 6 canonical work items (the repo defines no numbered
  component list for Feature 43; this is recorded in DISCOVERY.md).

## C. Implementation matrix

| # | Canonical item | Previous state | Backend implemented | Frontend | Database | Security | Tests | Status |
|---|---|---|---|---|---|---|---|---|
| 1 | Branch security boundary | Not a boundary (A-09) | `BranchScope` policy + enforcement in CaseService (get/search/create/assign), CaseBranchService, WorkcellService, EnterpriseService rollups | Scope pill (scoped vs org-wide) | none (data already had BranchId) | Server-side blind 404s/403s; client BranchId never trusted | BranchAccessTests 1 + full 789 regression | **Complete** (enforced surfaces documented) |
| 2 | Branch-scoped roles / row filters | Roles org-wide; no row filters | Branch-scoped membership drives data scope; row filters in case search (store-level) and service guards | Scope context visible | none | Permission stays org-wide; data scope enforced | BranchScope unit 2/2; BranchAccessTests | **Complete** (row filters; per-branch role grants not in the domain model) |
| 3 | Transfer acceptance / receive | Recorded moves only, no status | Status machine Pending→Accepted/Declined; request/accept/decline; case moves only on accept; concurrency guard; audit/events | Transfers tab: pending inbox, accept, reason-required decline | M120: Status + decider + decision reason | Scoped members may only accept into their branch | BranchAccessTests 2 | **Complete** |
| 4 | Consolidated statements / P&L | Not present | `GetBranchFinanceAsync`: per-branch invoiced/paid/outstanding + org totals, currency-separated, derived from existing billing | Consolidated block in Finance tab | none | `finance.read`; scoped filter | BranchAccessTests 3; E2E finance shot | **Complete** (statements; no P&L targets by design) |
| 5 | Cross-branch capacity | Not present | `GetBranchCapacityAsync`: active cases + active workcells + published scheduled allocations per branch/window | Capacity tab with date window | none | `tasks.read`; scoped filter | BranchAccessTests 3; E2E capacity shot | **Complete** (view/aggregation; scheduling stays in its module) |
| 6 | Branch switcher UX | No branch context UI | Scope resolution server-side (no client switcher needed for security) | Scope pill + branch-labeled rows + per-branch tabs | none | n/a (server authoritative) | E2E overview/transfers shots | **Partially Complete** — explicit scope context delivered; a session-based "active branch" switcher was deliberately not added (branch is a data scope, not a tenant-like context; documented in KNOWN-LIMITATIONS.md) |

## D. Architecture

- Domain: `CaseBranchTransfer` gained `Status`/decider fields + `BranchTransferStatuses`.
- Application: new `BranchScope` policy; `CaseBranchService` lifecycle methods;
  scope guards in `CaseService`/`WorkcellService`; `EnterpriseService`
  consolidated statements + capacity; `ISchedulingStore` read-only reuse.
- Infrastructure: `CaseBranchTransferStore.Get/Update/ListPendingForBranch`;
  migration M120.
- API: 4 transfer routes + branch-finance + branch-capacity (+ existing routes
  now scoped). DTO/validator for decisions.
- Frontend: `EnterpriseCenter` tabs/scope pill/consolidated block; i18n
  `branchStrings.ts` (fa/en/ar/de).

## E. Data and migration

- M120 additive: 4 columns on `cases.CaseBranchTransfers`; applied to
  `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`; model snapshot clean
  (`has-pending-model-changes` → no changes). No destructive ops; no production
  or dev database touched. No backfill needed (additive defaults; old rows
  remain meaningful).

## F. Security

- Permission matrix + negative tests in SECURITY-AND-ISOLATION.md. Verified:
  blind 404 for foreign/other-branch case and workcell, 403 for scoped
  cross-branch create, 409 on double accept, decline reason required, scoped
  finance filtering, cross-org probes empty. Remaining risk: equipment/stock/
  procurement branch enforcement is follow-up (documented).

## G. UX/UI

- Routes: `/org/{orgId}/enterprise` (existing) with new tabs. Screens: overview
  scope pill, transfers inbox, capacity, consolidated statements.
- Responsive verified at 1280 (desktop), 768 (tablet), 390 (mobile); Persian RTL
  verified on the transfers tab. No color-only scope communication.

## H. Tests (exact outcomes)

| Suite | Command | Result |
|---|---|---|
| Unit | `dotnet test tests/DentalLab.UnitTests --no-restore` | **550/550 passed** (includes BranchScope 2/2) |
| Architecture | `dotnet test tests/DentalLab.ArchitectureTests --no-restore` | **10/10 passed** |
| Integration | `DentalLab_TestConnection=Mp26 dotnet test tests/DentalLab.IntegrationTests --no-build` | **789/789 passed** (6 m 04 s; fresh run on the final tree) |
| Frontend | `npm run typecheck` / `check:i18n` / `build` | **0 / 0 / ok** |
| E2E | `npx playwright test e2e/mp43-evidence.spec.ts --project=desktop-1280` (stack 5299/5290, E2E DB) | **1/1 passed** (13.3 s; mobile-390 skipped by shared gate, mobile captured in-run) |

## I. Evidence

- Docs: this directory (DISCOVERY, TRACEABILITY, ARCHITECTURE,
  DOMAIN-AND-OWNERSHIP, API-CONTRACTS, SECURITY-AND-ISOLATION,
  DATABASE-AND-MIGRATIONS, TESTING-AND-VERIFICATION, UI-UX-VERIFICATION,
  KNOWN-LIMITATIONS, README, FINAL-REPORT).
- Screenshots (genuine, 7): `evidence/enterprise-{overview,transfers,capacity,
  finance}-en.png`, `enterprise-transfers-fa.png`, `enterprise-tablet-en.png`,
  `enterprise-mobile-en.png`.
- Migrations: `20261111141222_M120_BranchTransferAcceptance`.

## J. Changed files

Added: `Application/Enterprise/BranchScope.cs`;
`tests/DentalLab.UnitTests/BranchScopeTests.cs`;
`tests/DentalLab.IntegrationTests/BranchAccessTests.cs`;
`frontend/src/i18n/branchStrings.ts`;
`frontend/e2e/mp43-evidence.spec.ts`;
M120 migration pair; this documentation directory + 7 PNGs.
Modified: `Domain/Cases/CaseBranchTransfer.cs`; `Application/Enterprise/
CaseBranchService.cs`, `EnterpriseService.cs`, `WorkcellService.cs`;
`Application/Enterprise/Ports/EnterpriseStores.cs`;
`Infrastructure/Enterprise/Stores/EnterpriseStores.cs`;
`Application/Cases/CaseService.cs` (scope guards);
`Api/Endpoints/EnterpriseEndpoints.cs`; `Api/Enterprise/{Dtos,Validators}.cs`;
`Infrastructure/Persistence/Migrations/OperationsDbContextModelSnapshot.cs`
(snapshot regenerated by M120); `frontend/src/pages/EnterpriseCenter.tsx`;
`frontend/src/i18n/strings.ts`.
No files deleted.

## K. Remaining work

- P2 — extend `BranchScope` to equipment, stock locations and procurement rows
  (their modules keep org-level rules today; documented, not claimed).
- P2 — per-branch role grants if the domain ever adds a department layer
  (forbidden to invent now).
- P2 — P&L targets/rankings (deliberately out of scope; statements only).
- P3 — load/soak evidence for very large branch counts.

## L. Git and environment state

- Branch `master`, HEAD `f856007`; all Feature 43 work uncommitted (no commits).
- Databases: `DentalLabOs_Test_Mp26` (integration) and
  `DentalLabOs_Test_E2E` (browser) migrated to M120; `DentalLabOs_Dev` and
  production untouched.
- E2E stack stopped after verification; no leftover servers.

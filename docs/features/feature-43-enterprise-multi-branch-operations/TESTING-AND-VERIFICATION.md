# Feature 43 — Testing & Verification

Exact commands and outcomes (branch `master`, HEAD `f856007`, working tree
uncommitted).

## Unit tests

```
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-restore
```
- `BranchScope` subset: **2/2 passed** (org-wide vs scoped semantics).
- Full unit suite: green (see FINAL-REPORT for the exact total).

## Integration tests

```
$env:DentalLab_TestConnection = "Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build
```
- `BranchAccessTests`: **4/4 passed**:
  1. `Scoped_Member_Cannot_Read_Or_Write_Other_Branches` — blind 404 on the
     foreign case, filtered search, 403 on foreign-branch case creation,
     blind 404 on the foreign workcell.
  2. `Transfer_Request_Accept_Decline_Lifecycle` — Pending does not move the
     case; accept moves it; decline keeps it; pending inbox shows the request.
  3. `Consolidated_Finance_And_Capacity_Are_Real_And_Scoped` — real invoiced/
     paid rows per branch, org totals, scoped member sees exactly one branch.
  4. `Cross_Org_Branch_Probes_Are_Blind_404s`.
- Full integration suite after the change: **789/789 passed** (6 m 04 s, log
  `$env:TEMP\f43-final-integration.log`; fresh run on the final tree) — the 785
  baseline plus the 4 new tests, zero regressions.

## Frontend

```
npm run typecheck   → 0 errors
npm run check:i18n  → 0 problems (4349 base keys × 4 locales)
npm run build       → vite build ok
```

## Browser E2E

Stack: `scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290`
(DB `DentalLabOs_Test_E2E`, migrated to M120).

```
$env:E2E_API_URL='http://127.0.0.1:5299/api/v1'; $env:E2E_WEB_URL='http://127.0.0.1:5290'; $env:E2E_DB_NAME='DentalLabOs_Test_E2E'
npx playwright test e2e/mp43-evidence.spec.ts --project=desktop-1280
```
Result: **1/1 passed** (13.3 s). Mobile-390 project: skipped by the shared
viewport gate (mobile captured inside the run).

The spec seeds two branches, a clinic, an item, a Branch-A case, an issued
invoice, a workcell and a Pending A→B transfer via the real API; it then drives
the UI: overview scope pill, transfer acceptance (pending → empty), capacity
rows, consolidated statements, Persian RTL, tablet (768) and mobile (390)
captures.

## Migration verification

`has-pending-model-changes` → clean; M120 applied to both test DBs (see
DATABASE-AND-MIGRATIONS.md).

## Not executed / skipped

- Mobile-390 Playwright project (shared viewport gate; mobile captured in-run).
- No load/soak benchmark (see KNOWN-LIMITATIONS.md).

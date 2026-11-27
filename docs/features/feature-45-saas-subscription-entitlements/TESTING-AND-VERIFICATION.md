# Feature 45 — Testing and Verification

Environment: Windows, .NET 10, SQL Server local, Node/Vite. All database work used the
isolated test databases; no production data or real payment network was touched.

## 1. Exact commands and results

### Unit

```powershell
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-build -v q
```

| Passed | Failed | Skipped |
|---|---|---|
| **564** | 0 | 0 |

New `SaasBillingRulesTests` (6): proration upgrade/credit/zero/rounding, month-end and
leap-year periods, usable-status set.

### Architecture

```powershell
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj -c Release --no-build -v q
```

| Passed | Failed | Skipped |
|---|---|---|
| **9** | **1** | 0 |

The failing test is **unrelated to Feature 45**:
`TokenStorageContractTests.Frontend_never_persists_session_keys_to_localStorage`.
It flags `frontend/src/api/client.ts` and `frontend/src/auth/session.tsx`, which were
modified concurrently at 21:11–21:12 by other work in this working tree (git shows them
modified; Feature 45 never touched session/localStorage code). Per the instruction not to
overwrite unrelated user changes, they were left untouched and the failure is reported
rather than hidden. On the previous Feature 44 run the same gate was 10/10.

### Integration (SQL Server, isolated Test DB)

```powershell
$env:DentalLab_TestConnection="Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj -c Release --no-build -v q
```

> Build note: a stale `DentalLab.Api.exe` (PID 3600, Nov 12 E2E stack, cannot be stopped
> from this session) locks the Debug output DLLs, so every build/test/migration step in
> this pass used **Release** configuration. Functionally identical; Debug was verified
> earlier in the session where possible.

Result: **811 passed / 0 failed / 0 skipped** (5m45s; includes the 7 pre-existing
SaaS tests and 14 new Feature 45 tests).

New `SaasBillingTests` (14):

1. Checkout activates only through a verified webhook; invalid signature changes nothing;
   replay does not duplicate revision/payment.
2. Trial → PastDue (grace) → retry → Suspended at the configured dunning cap; entitlement
   codes follow (`trial`, `grace`, `subscription-inactive`).
3. Quotas block branches/seats; six concurrent branch creations against a limit of one
   yield exactly one success.
4. Plan changes require platform approval; immediate approval applies proration; a
   non-operator cannot change plans, approve, or use the platform plane.
5. Revenue is per currency, with the explicit “not recognized revenue” statement.
6. Cancellation at period end keeps access until the period ends; resume works; final
   cancellation denies entitlements without deleting data.
7. Cross-org commercial data (billing, payments, revenue) is not visible.
8. Platform operator acts on a foreign tenant without membership (detail, suspend,
   reactivate, override set/clear, direct subscription change); suspension blocks writes.
9. Non-operator cannot use overrides, tenant suspend/reactivate, platform detail, or price
   publishing.
10. Reactivation blocked at seat limit; expired invitations free seats.
11. Failed checkout completes on retry; duplicate pending checkouts activate only once
    (single payment, single Active revision).
12. Direct platform plan change snapshots the new price terms (amount + limits).
13. Period-end plan change does not apply to a suspended tenant.
14. Branch creation requires the `enterprise.branches` entitlement when no numeric limit
    is configured; an explicit limit governs instead.

### Frontend gates

```powershell
cd frontend
npm run typecheck     # 0 errors
npm run check:i18n    # 0 problems (4351 base keys × 4 locales)
npm run build         # success
```

### Browser E2E (real stack, Test DB)

The stack could not use the default ports/Debug build (stale PID 3600 holds 5299 and
locks Debug outputs), so it ran as `dotnet run --project src/DentalLab.Api --no-build
-c Release` on ports 5399/5390. **Important:** launching the compiled DLL directly sets
the content root to the working directory, which drops `appsettings.*` and makes every
authenticated request fail audience validation; `dotnet run` keeps the project
directory as content root. The E2E helper reads the dev-inbox from
`E2E_INBOX_DIR` (defaults to the Debug inbox; set to the Release inbox for this mode).

```powershell
$env:E2E_API_URL='http://127.0.0.1:5399/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5390'
$env:E2E_DB_NAME='DentalLabOs_Test_E2E'
$env:E2E_INBOX_DIR='<repo>\src\DentalLab.Api\bin\Release\net10.0\dev-inbox'
cd frontend
npx playwright test e2e/mp45-evidence.spec.ts --project=desktop-1280 --reporter=line
```

Result: **1 passed / 0 failed** (14.1 s). Real workflows: prices seeded via the platform
API; tenant provisioned in the UI; checkout intent created and completed through the
sandbox event; billing shows the payment; growth plan requested in the UI, approved in
the operator tab (tenant identified by org id); subscription shows growth/$240; usage
shows limits; API asserts quota snapshot limits (members 20, branches 5); Persian RTL and
390/768/1280/1440 captures.

### Performance measurements

`mp45-performance.spec.ts` (real API, 1 org / 1 subscription / 1 price row / 1 payment):

| Operation | Observed |
|---|---|
| Entitlements (12 features, warm-up 26 ms) | 20 ms / 1.8 KB |
| Current subscription | 25 ms / 612 B |
| Catalog (plans + prices) | 27 ms / 2.6 KB |
| Quota snapshot | 19 ms / 373 B |
| Billing overview | 23 ms / 718 B |
| Platform overview (46 tenants) | 28 ms / 15.9 KB |
| Checkout start | 20 ms / 281 B |
| Sandbox webhook completion | 24 ms / 18 B |
| Billing after activation | 18 ms / 1.4 KB |

No SLA is claimed; the dataset is small and local.

### Migration

```powershell
$env:DENTALLAB_DESIGN_CONNECTION="Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False"
dotnet ef migrations has-pending-model-changes --project src/DentalLab.Infrastructure --startup-project src/DentalLab.Api --no-build
```

Result: “No changes have been made to the model since the last migration.”
M122 + M123 + M124 + M125 applied to both test databases (M124 carries concurrent
Workflow/OrgStructure tables; M125 is SaaS-only — see DATABASE-AND-MIGRATIONS.md).

## 2. Regression coverage

The full integration suite (**811 passed / 0 failed / 0 skipped**, 5m45s) includes
Features 36–45 plus shared auth, tenant, notification, audit, job, partner API and
analytics suites. No Feature 45 change broke existing tests. Browser regression: the
Feature 44 evidence spec was not re-run in this pass, but its code was not modified
except shared notification copy; the full integration suite covers its services.

## 3. Environment limitations

- Sandbox billing only; real provider verification is external and not claimed.
- The operator plane in E2E uses the documented test-only `lab.test` domain; production
  must configure explicit ids/e-mails.
- The E2E database accumulates organizations across runs (expected; screenshots show real
  data from prior runs). No test data is used in production.

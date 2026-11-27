# Phase 36 — Test report

## Environment

- Repository: consolidated `C:\Users\sydev01\source\repos\Dental Lab Management`,
  branch `master`, HEAD `1526ebc5e9d3104ee265ae0c0d60667a64c79f74`.
- Isolated databases: `DentalLabOs_Test_Mp26` and
  `DentalLabOs_Test_Mp33_E2E`, both at `20261109182409_M114_CustomerAccounts`.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- API: `http://127.0.0.1:5299` from a clean build copy
  (`%TEMP%\qms-p36-verify`) because the repository API output is locked by stale
  PID 14672.
- Web: `http://127.0.0.1:5173`, cleared Vite cache before the final run.
- No production access.

## Build

```
dotnet build DentalLab.slnx
Build succeeded. 0 errors.
```

Run in the clean copy of the current source.

## Unit

```
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-build
Passed: 456, Failed: 0, Skipped: 0
```

New `CustomerAccountPolicyTests`: 8 passed (onboarding path, activation
verification, active transitions, restricted/dormant, closed reopen, reason
requirements, no self-transition, bounded matrix).

## Integration

```
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build
Passed: 728, Failed: 0, Skipped: 0
```

New `CustomerAccountTests`: 2 passed.

1. Clinic creation creates an account; list/search/status filter; code/type
   update; duplicate warnings for email/phone; duplicate code conflict; illegal
   lifecycle shortcut; verification gate; activation; restriction/dormant/close
   and reopen; append-only history.
2. Tenant isolation for reads/transitions/owner assignment; `crm.read` mutation
   denial; active-member/reason owner validation; `crm.write` cannot restrict
   without `crm.deactivate`.

Targeted CRM regression (`M05CrmCatalogTests`, `CustomerPlatformTests`,
`CustomerAccountTests`) passed 16/16.

## Architecture

```
Passed: 10, Failed: 0, Skipped: 0
```

## Frontend

```
npm run check:i18n   # 4347 keys x 4 locales, 0 problems
npx vite build       # passed
npx tsc --noEmit     # Phase 36 files clean; full tree has unrelated Landing.tsx TS18046
```

`npm run build` is currently blocked only by the unrelated uncommitted
`frontend/src/pages/Landing.tsx` external landing follow-up (six TS18046
errors). The Phase 36 page, i18n and navigation have no TypeScript errors, and
the Vite production bundle passes.

## Browser E2E

```
npx playwright test e2e/mp33-evidence.spec.ts e2e/mp33-count-evidence.spec.ts e2e/mp34-evidence.spec.ts e2e/mp35-evidence.spec.ts e2e/mp36-evidence.spec.ts --project=desktop-1280
11 passed
```

Phase 36:
- Create a clinic via API (the account is created with it).
- Search/open the account in the internal CRM UI.
- Set customer code and account type.
- Mark verification with a note.
- Submit for verification and activate.
- Verify account history and duplicate panel.
- Cross-tenant detail is 404; unauthenticated reads/list are 401.

Regression: Phase 33, 34 and 35 suites all pass with the new navigation and
customer-account code. The CAPA test initially exposed a real i18n namespace
collision (`ca_*` keys); the Phase 36 keys were renamed to `cust_*` and the full
suite then passed.

## Not tested / not implemented

- Account merge/split and hierarchy permissions.
- Portal account-status gating.
- Account-level service requests/conversations.
- Provider-backed email/SMS delivery.
- SLA calculations.
- Account analytics beyond existing metrics.
- Load/concurrency automation beyond row-version conflicts and the integration
  table.
- Full frontend typecheck/build is blocked by unrelated external landing work.

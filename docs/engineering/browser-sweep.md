# Browser sweep — whole-app route pass (fa + en)

Owner: Engineer #20 (Wave 3, browser sweep). Product code is NOT touched;
every finding below is a documented bug/triage item for Wave 4/5 with route +
locale + console text + failed API call + screenshot + suspected owner file:line.
All assertions stayed strict (zero console errors, zero raw i18n keys, fa is RTL).
Honest FAILs are expected and wanted — they are the deliverable.

## Stack & exact reproduction

- **DB**: `DentalLabOs_Test_E2E_sweep` — matches the guard convention
  `^DentalLabOs_Test_E2E(_|$)` and the SAFE charset. Created/verified by
  `scripts/setup-e2e-sweep.ps1`; EF-migrated with the explicit `--connection`.
  Never `DentalLabOs_Dev` / `Morvariz_Platform_Dev`.
- **API**: `http://127.0.0.1:5438` (Development, dev-inbox on).
- **WEB**: `http://127.0.0.1:5538` (vite, proxies to :5438).
- **Guard**: `E2E_DB_NAME=DentalLabOs_Test_E2E_sweep`,
  `E2E_API_URL=http://127.0.0.1:5438/api/v1`,
  `E2E_WEB_URL=http://127.0.0.1:5538`.
- **Runner**: Playwright with system Chrome (`channel: 'chrome'`), projects
  `desktop-1280` + `mobile-390`.

```powershell
# from the repo root (creates DB only if missing, migrates, starts API + web)
powershell -ExecutionPolicy Bypass -File scripts/setup-e2e-sweep.ps1 -ApiPort 5438 -WebPort 5538 -ReadyTimeoutSec 600

# in the Playwright shell (same names the guard checks)
$env:E2E_DB_NAME  = 'DentalLabOs_Test_E2E_sweep'
$env:E2E_API_URL  = 'http://127.0.0.1:5438/api/v1'
$env:E2E_WEB_URL  = 'http://127.0.0.1:5538'
cd frontend
node scripts/e2e-db-guard.mjs

npx playwright test e2e/sweep-auth.spec.ts  --project=desktop-1280
npx playwright test e2e/sweep-auth.spec.ts  --project=mobile-390
npx playwright test e2e/sweep-cases.spec.ts --project=desktop-1280
npx playwright test e2e/sweep-ops.spec.ts   --project=desktop-1280
npx playwright test e2e/sweep-admin.spec.ts --project=desktop-1280
```

Stop only the two spawned PIDs: `Stop-Process -Id <apiPid>,<webPid>`.

## Login / storage-state bootstrap (harness decision — no fakes)

The real session credential is a **single-use, rotating refresh token** in an
HttpOnly cookie `dl.refresh`, scoped to `/api/v1/auth` (see
`src/DentalLab.Api/Identity/AuthCookies.cs` and `src/auth/session.tsx`).
`dl.session` (localStorage) is ONLY non-credential UI metadata (membership
ids) — never a token. The access token is memory-only.

A `context.storageState()` snapshot does capture both the cookie and
localStorage, but it **cannot be replayed across many contexts**: each context's
boot silent-refresh rotates the cookie, and the second replay of the same value
trips reuse detection and revokes the whole family (`Refresh` =
"reuse revokes the family", `AuthEndpoints.cs:68`). That is why the salvaged
"seed once, save one storageState, reuse across every test" harness stalled at
login state setup.

**Harness fix (not an app change):** each test signs in through the real UI
(`loginUI` → real `/auth/login` → real HttpOnly cookie + real `dl.session`
metadata) immediately before visiting its route. Shared logic lives in
`frontend/e2e/sweep-shared.ts`. Session-requiring routes in `sweep-auth` log in;
public routes stay anonymous. Route visits still assert exactly the same three
strict conditions as before; no assertion was weakened to make a route pass.

## Seed identity (exact, reproducible)

`seedOrg()` self-seeds a fresh isolated org per spec through the real API
(register → dev-inbox email confirm → login → create org). Deterministic shape:

- email: `e2e-sweep-<area>-<epoch-ms>@lab.test`  (user name = local part)
- password: `E2eStr0ngPass1!`
- org legal name: `E2E Lab sweep-<area>-<epoch-ms>`

Exact seeds created by this run (query `identity.Users` / `org.Organizations`
in `DentalLabOs_Test_E2E_sweep` to inspect):

| Area | Seed email | Org id |
|---|---|---|
| auth (desktop) | `e2e-sweep-auth-1795507720425@lab.test` | `96d84563-9d46-4347-7330-08df4a022ad7` |
| auth (mobile) | `e2e-sweep-auth-1795509530098@lab.test` | `6c8a9588-d254-46dc-7377-08df4a022ad7` |
| cases | `e2e-sweep-cases-1795508364858@lab.test` | `1d970c66-6114-4176-7340-08df4a022ad7` |
| ops | `e2e-sweep-ops-1795508746211@lab.test` | `58d10f3b-bd68-4d7c-7356-08df4a022ad7` |
| admin | `e2e-sweep-admin-1795509005729@lab.test` | `26ebd0a7-42cc-4056-735d-08df4a022ad7` |

Re-running the commands above seeds new identities with the same pattern; no
fixed credentials are required to reproduce.

## REAL Playwright summary counts

| Spec | Project | Tests | Passed | Failed |
|---|---|---:|---:|---:|
| sweep-auth | desktop-1280 | 28 | 20 | 8 |
| sweep-auth | mobile-390 | 28 | 20 | 8 |
| sweep-cases | desktop-1280 | 44 | 22 | 22 |
| sweep-ops | desktop-1280 | 50 | 44 | 6 |
| sweep-admin | desktop-1280 | 70 | 45 | 25 |
| **TOTAL** |  | **220** | **151** | **69** |

Evidence: per-visit `[sweep:<area>] <route> [<lang>] url=… dir=… textLen=…
overflowX=… blank=… failedApi=[…] smallSubmit=[…]` lines were captured to
stdout, with screenshots under `frontend/screenshots/sweep/<area>/<lang>/`
(gitignored). No route was blank or horizontally overflowing; every fa page was
`dir=rtl`. One evidence anomaly: `/cases [fa|en]` renders a 32px submit button
(→ `smallSubmit=[" h=32"]`), below the 44px touch-target rule.

## Per-route results

Strict gate = zero console errors + zero raw i18n keys (+ RTL for fa). "Failed
API call" is evidence, logged separately from the console assertion.

### sweep-auth — desktop-1280

| Route | Locale | Result | Console error text | Failed API call | Suspected owner file:line |
|---|---|---|---|---|---|
| `/` | fa | PASS | — | — | — |
| `/` | en | PASS | — | — | — |
| `/welcome` | fa | PASS | — | — | — |
| `/welcome` | en | PASS | — | — | — |
| `/login` | fa | PASS | — | — | — |
| `/login` | en | PASS | — | — | — |
| `/register` | fa | PASS | — | — | — |
| `/register` | en | PASS | — | — | — |
| `/forgot-password` | fa | PASS | — | — | — |
| `/forgot-password` | en | PASS | — | — | — |
| `/reset-password` | fa | PASS | — | — | — |
| `/reset-password` | en | PASS | — | — | — |
| `/confirm-email` | fa | PASS | — | — | — |
| `/confirm-email` | en | PASS | — | — | — |
| `/gate` | fa | PASS | — | — | — |
| `/gate` | en | PASS | — | — | — |
| `/invitations/accept` | fa | PASS | — | — | — |
| `/invitations/accept` | en | PASS | — | — | — |
| `/orgs/new` | fa | PASS | — | — | — |
| `/orgs/new` | en | PASS | — | — | — |
| `/portal` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=200 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal` | en | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=25 \| 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/order` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/catalog/items | `src/pages/PortalOrder.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/order` | en | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=1 \| 403 http://127.0.0.1:5538/api/v1/portal/catalog/items | `src/pages/PortalOrder.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/cases/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) \| Failed to load resource: the server responded with a status of 404 (Not Found) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases/00000000-0000-0000-0000-000000000001 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/cases/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) \| Failed to load resource: the server responded with a status of 403 (Forbidden) | 404 http://127.0.0.1:5538/api/v1/portal/account \| 403 http://127.0.0.1:5538/api/v1/portal/cases/00000000-0000-0000-0000-000000000001 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/cases/00000000-0000-0000-0000-000000000001/presentation` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=1 | `src/pages/CasePresentation.tsx` (`audience="clinic"`) |
| `/portal/cases/00000000-0000-0000-0000-000000000001/presentation` | en | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=1 | `src/pages/CasePresentation.tsx` (`audience="clinic"`) |

### sweep-auth — mobile-390

| Route | Locale | Result | Console error text | Failed API call | Suspected owner file:line |
|---|---|---|---|---|---|
| `/` | fa | PASS | — | — | — |
| `/` | en | PASS | — | — | — |
| `/welcome` | fa | PASS | — | — | — |
| `/welcome` | en | PASS | — | — | — |
| `/login` | fa | PASS | — | — | — |
| `/login` | en | PASS | — | — | — |
| `/register` | fa | PASS | — | — | — |
| `/register` | en | PASS | — | — | — |
| `/forgot-password` | fa | PASS | — | — | — |
| `/forgot-password` | en | PASS | — | — | — |
| `/reset-password` | fa | PASS | — | — | — |
| `/reset-password` | en | PASS | — | — | — |
| `/confirm-email` | fa | PASS | — | — | — |
| `/confirm-email` | en | PASS | — | — | — |
| `/gate` | fa | PASS | — | — | — |
| `/gate` | en | PASS | — | — | — |
| `/invitations/accept` | fa | PASS | — | — | — |
| `/invitations/accept` | en | PASS | — | — | — |
| `/orgs/new` | fa | PASS | — | — | — |
| `/orgs/new` | en | PASS | — | — | — |
| `/portal` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=25 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal` | en | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=200 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/order` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/catalog/items | `src/pages/PortalOrder.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/order` | en | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=1 \| 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 | `src/pages/PortalOrder.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/cases/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) \| Failed to load resource: the server responded with a status of 404 (Not Found) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases/00000000-0000-0000-0000-000000000001 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/cases/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) \| Failed to load resource: the server responded with a status of 404 (Not Found) | 403 http://127.0.0.1:5538/api/v1/portal/cases/00000000-0000-0000-0000-000000000001/shipments \| 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 | `src/pages/Portal.tsx` + `src/auth/gate.tsx:56-67` |
| `/portal/cases/00000000-0000-0000-0000-000000000001/presentation` | fa | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=1 | `src/pages/CasePresentation.tsx` (`audience="clinic"`) |
| `/portal/cases/00000000-0000-0000-0000-000000000001/presentation` | en | **FAIL** | Failed to load resource: the server responded with a status of 403 (Forbidden) | 403 http://127.0.0.1:5538/api/v1/portal/updates?take=20 \| 403 http://127.0.0.1:5538/api/v1/portal/cases?page=1&pageSize=1 | `src/pages/CasePresentation.tsx` (`audience="clinic"`) |

### sweep-cases — desktop-1280

| Route | Locale | Result | Console error text | Failed API call | Suspected owner file:line |
|---|---|---|---|---|---|
| `/org/:id/cases` | fa | PASS | — | — | — |
| `/org/:id/cases` | en | PASS | — | — | — |
| `/org/:id/intake` | fa | PASS | — | — | — |
| `/org/:id/intake` | en | PASS | — | — | — |
| `/org/:id/intake/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/1d970c66-6114-4176-7340-08df4a022ad7/intake/00000000-0000-0000-0000-000000000001 | `src/pages/Intake.tsx` (404 empty state — honest) |
| `/org/:id/intake/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/2952fb08-7638-49b9-7341-08df4a022ad7/intake/00000000-0000-0000-0000-000000000001 | `src/pages/Intake.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/lines | `src/pages/CaseDetail.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/lines | `src/pages/CaseDetail.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/presentation` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/9520deec-5a10-4503-7344-08df4a022ad7/cases/00000000-0000-0000-0000-000000000001/presentation | `src/pages/CasePresentation.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/presentation` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/37cffc45-f1f7-443b-7345-08df4a022ad7/cases/00000000-0000-0000-0000-000000000001/presentation | `src/pages/CasePresentation.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/chart` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/chart | `src/pages/CaseChart.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/chart` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/chart | `src/pages/CaseChart.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/job-pack` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/attachments | `src/pages/JobPack.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/job-pack` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/tasks?page=1&pageSize=100 | `src/pages/JobPack.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/measure/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/precision-measurements?assetId=00000000-0000-0000-0000-000000000001 | `src/pages/PrecisionMeasurement.tsx` (404 empty state — honest) |
| `/org/:id/cases/00000000-0000-0000-0000-000000000001/measure/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/precision-measurements?assetId=00000000-0000-0000-0000-000000000001 | `src/pages/PrecisionMeasurement.tsx` (404 empty state — honest) |
| `/org/:id/assets/00000000-0000-0000-0000-000000000001/compare` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/assets/00000000-0000-0000-0000-000000000001/mesh-comparisons | `src/pages/ModelComparison.tsx` (404 empty state — honest) |
| `/org/:id/assets/00000000-0000-0000-0000-000000000001/compare` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/assets/00000000-0000-0000-0000-000000000001/mesh-comparisons | `src/pages/ModelComparison.tsx` (404 empty state — honest) |
| `/org/:id/assets/00000000-0000-0000-0000-000000000001/intelligence` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/assets/00000000-0000-0000-0000-000000000001/mesh-analysis | `src/pages/MeshIntelligence.tsx` (404 empty state — honest) |
| `/org/:id/assets/00000000-0000-0000-0000-000000000001/intelligence` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/assets/00000000-0000-0000-0000-000000000001/mesh-analysis | `src/pages/MeshIntelligence.tsx` (404 empty state — honest) |
| `/org/:id/design/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/chart \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/tasks | `src/pages/Design.tsx` (404 empty state — honest) |
| `/org/:id/design/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/chart \| 404 http://127.0.0.1:5538/api/v1/cases/00000000-0000-0000-0000-000000000001/design-workspace | `src/pages/Design.tsx` (404 empty state — honest) |
| `/org/:id/documents` | fa | PASS | — | — | — |
| `/org/:id/documents` | en | PASS | — | — | — |
| `/org/:id/documents/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/documents/00000000-0000-0000-0000-000000000001 | `src/pages/DocumentIntelligence.tsx` (404 empty state — honest) |
| `/org/:id/documents/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/documents/00000000-0000-0000-0000-000000000001 | `src/pages/DocumentIntelligence.tsx` (404 empty state — honest) |
| `/org/:id/imports` | fa | PASS | — | — | — |
| `/org/:id/imports` | en | PASS | — | — | — |
| `/org/:id/queue` | fa | PASS | — | — | — |
| `/org/:id/queue` | en | PASS | — | — | — |
| `/org/:id/workflow` | fa | PASS | — | — | — |
| `/org/:id/workflow` | en | PASS | — | — | — |
| `/org/:id/search` | fa | PASS | — | — | — |
| `/org/:id/search` | en | PASS | — | — | — |
| `/org/:id/notifications` | fa | PASS | — | — | — |
| `/org/:id/notifications` | en | PASS | — | — | — |
| `/org/:id/desk` | fa | PASS | — | — | — |
| `/org/:id/desk` | en | PASS | — | — | — |
| `/org/:id/work` | fa | PASS | — | — | — |
| `/org/:id/work` | en | PASS | — | — | — |
| `/org/:id/reviews/new` | fa | PASS | — | — | — |
| `/org/:id/reviews/new` | en | PASS | — | — | — |
| `/org/:id/reviews/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/review-sessions/00000000-0000-0000-0000-000000000001 | `src/pages/ReviewRoom.tsx` (404 empty state — honest) |
| `/org/:id/reviews/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/review-sessions/00000000-0000-0000-0000-000000000001 | `src/pages/ReviewRoom.tsx` (404 empty state — honest) |

### sweep-ops — desktop-1280

| Route | Locale | Result | Console error text | Failed API call | Suspected owner file:line |
|---|---|---|---|---|---|
| `/org/:id/production` | fa | PASS | — | — | — |
| `/org/:id/production` | en | PASS | — | — | — |
| `/org/:id/control-tower` | fa | PASS | — | — | — |
| `/org/:id/control-tower` | en | PASS | — | — | — |
| `/org/:id/scheduling` | fa | PASS | — | — | — |
| `/org/:id/scheduling` | en | PASS | — | — | — |
| `/org/:id/scheduling/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/58d10f3b-bd68-4d7c-7356-08df4a022ad7/scheduling/plans/00000000-0000-0000-0000-000000000001/variance \| 404 http://127.0.0.1:5538/api/v1/orgs/58d10f3b-bd68-4d7c-7356-08df4a022ad7/sched | `src/pages/Scheduling.tsx` (404 empty state — honest) |
| `/org/:id/scheduling/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/f5917400-b8c1-49d4-7357-08df4a022ad7/scheduling/plans/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/orgs/f5917400-b8c1-49d4-7357-08df4a022ad7/scheduling/pla | `src/pages/Scheduling.tsx` (404 empty state — honest) |
| `/org/:id/cadcam` | fa | PASS | — | — | — |
| `/org/:id/cadcam` | en | PASS | — | — | — |
| `/org/:id/copilot` | fa | PASS | — | — | — |
| `/org/:id/copilot` | en | PASS | — | — | — |
| `/org/:id/shipments` | fa | PASS | — | — | — |
| `/org/:id/shipments` | en | PASS | — | — | — |
| `/org/:id/procurement` | fa | PASS | — | — | — |
| `/org/:id/procurement` | en | PASS | — | — | — |
| `/org/:id/finance` | fa | PASS | — | — | — |
| `/org/:id/finance` | en | PASS | — | — | — |
| `/org/:id/reports` | fa | PASS | — | — | — |
| `/org/:id/reports` | en | PASS | — | — | — |
| `/org/:id/exceptions` | fa | PASS | — | — | — |
| `/org/:id/exceptions` | en | PASS | — | — | — |
| `/org/:id/forecasting` | fa | PASS | — | — | — |
| `/org/:id/forecasting` | en | PASS | — | — | — |
| `/org/:id/commercial` | fa | PASS | — | — | — |
| `/org/:id/commercial` | en | PASS | — | — | — |
| `/org/:id/price-lists` | fa | PASS | — | — | — |
| `/org/:id/price-lists` | en | PASS | — | — | — |
| `/org/:id/catalog` | fa | PASS | — | — | — |
| `/org/:id/catalog` | en | PASS | — | — | — |
| `/org/:id/catalog/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/catalog/items/00000000-0000-0000-0000-000000000001 | `src/pages/Catalog.tsx` (404 empty state — honest) |
| `/org/:id/catalog/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/catalog/items/00000000-0000-0000-0000-000000000001 | `src/pages/Catalog.tsx` (404 empty state — honest) |
| `/org/:id/inventory` | fa | PASS | — | — | — |
| `/org/:id/inventory` | en | PASS | — | — | — |
| `/org/:id/inventory-center` | fa | PASS | — | — | — |
| `/org/:id/inventory-center` | en | PASS | — | — | — |
| `/org/:id/execution-center` | fa | PASS | — | — | — |
| `/org/:id/execution-center` | en | PASS | — | — | — |
| `/org/:id/equipment` | fa | PASS | — | — | — |
| `/org/:id/equipment` | en | PASS | — | — | — |
| `/org/:id/equipment-center` | fa | PASS | — | — | — |
| `/org/:id/equipment-center` | en | PASS | — | — | — |
| `/org/:id/equipment-center/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/ed8630c5-27f6-4bc1-735a-08df4a022ad7/equipment-center/equipment/00000000-0000-0000-0000-000000000001 | `src/pages/EquipmentCenter.tsx` (404 empty state — honest) |
| `/org/:id/equipment-center/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/910b9201-5a94-41ff-735b-08df4a022ad7/equipment-center/equipment/00000000-0000-0000-0000-000000000001 | `src/pages/EquipmentCenter.tsx` (404 empty state — honest) |
| `/org/:id/quality` | fa | PASS | — | — | — |
| `/org/:id/quality` | en | PASS | — | — | — |
| `/org/:id/quality-center` | fa | PASS | — | — | — |
| `/org/:id/quality-center` | en | PASS | — | — | — |
| `/org/:id/quality-intelligence` | fa | PASS | — | — | — |
| `/org/:id/quality-intelligence` | en | PASS | — | — | — |

### sweep-admin — desktop-1280

| Route | Locale | Result | Console error text | Failed API call | Suspected owner file:line |
|---|---|---|---|---|---|
| `/org/:id/` | fa | **FAIL** | — | — | `src/pages/Home.tsx:912-930` (`actionLabel` default → raw code) |
| `/org/:id/` | en | **FAIL** | — | — | `src/pages/Home.tsx:912-930` (`actionLabel` default → raw code) |
| `/org/:id/members` | fa | PASS | — | — | — |
| `/org/:id/members` | en | PASS | — | — | — |
| `/org/:id/account` | fa | **FAIL** | — | — | `src/pages/Account.tsx` activity feed + `src/pages/Home.tsx:912-930` |
| `/org/:id/account` | en | **FAIL** | — | — | `src/pages/Account.tsx` activity feed + `src/pages/Home.tsx:912-930` |
| `/org/:id/clinics` | fa | PASS | — | — | — |
| `/org/:id/clinics` | en | PASS | — | — | — |
| `/org/:id/clinics/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/clinics/00000000-0000-0000-0000-000000000001/dentists?includeInactive=true \| 404 http://127.0.0.1:5538/api/v1/clinics/00000000-0000-0000-0000-000000000001 | `src/pages/Clinics.tsx (ClinicDetail)` (404 empty state — honest) |
| `/org/:id/clinics/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/clinics/00000000-0000-0000-0000-000000000001 \| 404 http://127.0.0.1:5538/api/v1/clinics/00000000-0000-0000-0000-000000000001/dentists?includeInactive=true | `src/pages/Clinics.tsx (ClinicDetail)` (404 empty state — honest) |
| `/org/:id/customer-accounts` | fa | PASS | — | — | — |
| `/org/:id/customer-accounts` | en | PASS | — | — | — |
| `/org/:id/customer-accounts/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/customer-accounts/00000000-0000-0000-0000-000000000001 | `src/pages/CustomerAccounts.tsx` (404 empty state — honest) |
| `/org/:id/customer-accounts/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/customer-accounts/00000000-0000-0000-0000-000000000001 | `src/pages/CustomerAccounts.tsx` (404 empty state — honest) |
| `/org/:id/automations` | fa | **FAIL** | — | — | `src/i18n/automationStrings.ts:14,69,124,179` (scope names in prose) |
| `/org/:id/automations` | en | **FAIL** | — | — | `src/i18n/automationStrings.ts:14,69,124,179` (scope names in prose) |
| `/org/:id/automations/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/d9a64d5b-910e-44af-7367-08df4a022ad7/automations/00000000-0000-0000-0000-000000000001 | `src/pages/AutomationBuilder.tsx` (404 empty state — honest) |
| `/org/:id/automations/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/42b00b0c-5f11-49cd-7368-08df4a022ad7/automations/00000000-0000-0000-0000-000000000001 | `src/pages/AutomationBuilder.tsx` (404 empty state — honest) |
| `/org/:id/integrations` | fa | PASS | — | — | — |
| `/org/:id/integrations` | en | PASS | — | — | — |
| `/org/:id/enterprise` | fa | PASS | — | — | — |
| `/org/:id/enterprise` | en | PASS | — | — | — |
| `/org/:id/academy` | fa | PASS | — | — | — |
| `/org/:id/academy` | en | PASS | — | — | — |
| `/org/:id/analytics` | fa | PASS | — | — | — |
| `/org/:id/analytics` | en | PASS | — | — | — |
| `/org/:id/partners` | fa | **FAIL** | — | — | `src/pages/Partners.tsx:47-53` (`SCOPE_KEYS`, mono chips — intentional) |
| `/org/:id/partners` | en | **FAIL** | — | — | `src/pages/Partners.tsx:47-53` (`SCOPE_KEYS`, mono chips — intentional) |
| `/org/:id/subscription` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/044c68aa-61d4-420c-736b-08df4a022ad7/saas/tenant \| 404 http://127.0.0.1:5538/api/v1/orgs/044c68aa-61d4-420c-736b-08df4a022ad7/saas/subscription/current | — |
| `/org/:id/subscription` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/395cf48d-a2f5-4e97-736c-08df4a022ad7/saas/subscription/current \| 404 http://127.0.0.1:5538/api/v1/orgs/395cf48d-a2f5-4e97-736c-08df4a022ad7/saas/tenant | — |
| `/org/:id/roles` | fa | **FAIL** | — | — | `src/pages/Governance.tsx:53-72` + `src/lib/permissionLabels.ts:191-199` (intentional mono hint) |
| `/org/:id/roles` | en | **FAIL** | — | — | `src/pages/Governance.tsx:53-72` + `src/lib/permissionLabels.ts:191-199` (intentional mono hint) |
| `/org/:id/invitations` | fa | PASS | — | — | — |
| `/org/:id/invitations` | en | PASS | — | — | — |
| `/org/:id/branches` | fa | PASS | — | — | — |
| `/org/:id/branches` | en | PASS | — | — | — |
| `/org/:id/audit` | fa | **FAIL** | — | — | `src/pages/Governance.tsx:1335,1366` (raw `{a.action}`) |
| `/org/:id/audit` | en | PASS | — | — | — |
| `/org/:id/records` | fa | PASS | — | — | — |
| `/org/:id/records` | en | PASS | — | — | — |
| `/org/:id/knowledge` | fa | PASS | — | — | — |
| `/org/:id/knowledge` | en | PASS | — | — | — |
| `/org/:id/knowledge-assistant` | fa | PASS | — | — | — |
| `/org/:id/knowledge-assistant` | en | PASS | — | — | — |
| `/org/:id/studio` | fa | PASS | — | — | — |
| `/org/:id/studio` | en | PASS | — | — | — |
| `/org/:id/org-structure` | fa | PASS | — | — | — |
| `/org/:id/org-structure` | en | PASS | — | — | — |
| `/org/:id/org-structure/00000000-0000-0000-0000-000000000001` | fa | PASS | — | — | — |
| `/org/:id/org-structure/00000000-0000-0000-0000-000000000001` | en | PASS | — | — | — |
| `/org/:id/workflows` | fa | PASS | — | — | — |
| `/org/:id/workflows` | en | PASS | — | — | — |
| `/org/:id/workflows/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/7d4b1914-bbeb-4698-7370-08df4a022ad7/workflow-definitions/00000000-0000-0000-0000-000000000001 | `src/pages/WorkflowBuilder.tsx` (404 empty state — honest) |
| `/org/:id/workflows/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/4a40f4e3-bf6d-4f32-7371-08df4a022ad7/workflow-definitions/00000000-0000-0000-0000-000000000001 | `src/pages/WorkflowBuilder.tsx` (404 empty state — honest) |
| `/org/:id/workflow-instances/00000000-0000-0000-0000-000000000001` | fa | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/2bc86e11-b022-48fe-7372-08df4a022ad7/workflow-instances/00000000-0000-0000-0000-000000000001 | `src/pages/WorkflowInstance.tsx` (404 empty state — honest) |
| `/org/:id/workflow-instances/00000000-0000-0000-0000-000000000001` | en | **FAIL** | Failed to load resource: the server responded with a status of 404 (Not Found) | 404 http://127.0.0.1:5538/api/v1/orgs/9c84d107-bd79-49b7-7373-08df4a022ad7/workflow-instances/00000000-0000-0000-0000-000000000001 | `src/pages/WorkflowInstance.tsx` (404 empty state — honest) |
| `/org/:id/tasks` | fa | PASS | — | — | — |
| `/org/:id/tasks` | en | PASS | — | — | — |
| `/org/:id/onboarding` | fa | PASS | — | — | — |
| `/org/:id/onboarding` | en | PASS | — | — | — |
| `/org/:id/overview` | fa | **FAIL** | — | — | `src/pages/Overview.tsx:295` (raw `{a.action}`) |
| `/org/:id/overview` | en | **FAIL** | — | — | `src/pages/Overview.tsx:295` (raw `{a.action}`) |
| `/org/:id/overview/executive` | fa | PASS | — | — | — |
| `/org/:id/overview/executive` | en | PASS | — | — | — |
| `/org/:id/ops` | fa | PASS | — | — | — |
| `/org/:id/ops` | en | PASS | — | — | — |
| `/org/:id/branding` | fa | PASS | — | — | — |
| `/org/:id/branding` | en | PASS | — | — | — |
| `/org/:id/customer-success` | fa | PASS | — | — | — |
| `/org/:id/customer-success` | en | PASS | — | — | — |

## Classification notes (read before triaging)

1. **404 detail routes** with the inert GUID `00000000-0000-0000-0000-000000000001`
   are honest not-found/empty states (as designed in the salvage). Chrome echoes
   every non-2xx response as `Failed to load resource: 404` at console-error
   level, so the strict zero-console-error gate flags them. Treat these as
   **evidence, not product bugs** unless Wave 4 wants a silent 404 path.
2. **Portal 403 cluster** is a real finding: a lab owner with no clinic
   `portalClinicId` visits `/portal/*` and the shell fires multiple 403s
   (`/api/v1/portal/updates`, `/portal/cases`, `/portal/catalog/items`,
   `/portal/account`) instead of a single graceful "no portal access" state.
3. **Raw permission/partner scopes on `/roles` and `/partners`** are
   intentional by design — `ScopeName` shows a translated label plus a muted
   mono raw scope so admins can cite the exact grant (`Governance.tsx:26-35,53-72`),
   and `Partners.tsx:47-53` keeps unlabeled partner scopes as mono chips. The
   sweep's dotted-key heuristic flags them, but they are not untranslated UI.
4. **Raw audit event codes** (`auth.login`, `organization.created`,
   `auth.email`, `user.registered`) ARE a real i18n gap: existing label helpers
   (`CaseDetail.tsx:717`, `ReviewRoom.tsx:459`, `PortalPrescription.tsx:35`) are
   not applied on Home/Overview/Governance/IdentityCenter, so non-`case.*`
   codes render verbatim.

## Top-10 UX bugs for Wave 4/5 (ranked)

| # | Severity | Bug | Route(s) / locale | Suspected owner file:line |
|---|---|---|---|---|
| 1 | P1 | Audit/activity feed renders server action codes raw (`auth.login`, `organization.created`, `auth.email`, `user.registered`) instead of localized labels; existing localized helpers exist but are not used here. | `/`, `/account`, `/audit`, `/overview` (fa+en) | `src/pages/Governance.tsx:1335,1366`; `src/pages/Overview.tsx:295`; `src/pages/Home.tsx:912-930` (default `return action`); `src/pages/IdentityCenter.tsx:210` |
| 2 | P1 | `/portal/*` fires 4–6 raw 403 API calls for a lab member without a clinic portal scope — no single graceful access-denied state; console filled with "403 (Forbidden)". | `/portal`, `/portal/order`, `/portal/cases/:id`, `/portal/cases/:id/presentation` (fa+en, desktop+mobile) | `src/pages/Portal.tsx`; `src/auth/gate.tsx:56-67` (RequireSession checks session only, not portal eligibility) |
| 3 | P2 | `/roles` permission catalog shows 20 machine scopes raw; localized labels exist in `PERMISSION_LABELS` but mono raw hint dominates the cell. | `/roles` (fa+en) | `src/pages/Governance.tsx:53-72`; `src/lib/permissionLabels.ts:191-199` |
| 4 | P2 | `/partners` scope chips show 7 raw `partner.*` identifiers; only 3 have dictionary labels. | `/partners` (fa+en) | `src/pages/Partners.tsx:37-53` (`SCOPE_KEYS`) |
| 5 | P2 | `/cases` submit control is 32px tall — below the 44px touch target minimum. | `/cases` (fa+en) | `src/pages/Cases.tsx` (submit button class) |
| 6 | P3 | Detail routes emit console-level 404 echoes for the inert GUID; no user-facing "not found" route state distinction in console hygiene. | 11 case/asset/document/review detail routes (fa+en) | `src/pages/CaseDetail.tsx`, `Intake.tsx`, `JobPack.tsx`, `PrecisionMeasurement.tsx`, `ModelComparison.tsx`, `MeshIntelligence.tsx`, `Design.tsx`, `DocumentIntelligence.tsx`, `ReviewRoom.tsx` |
| 7 | P3 | `/automations` help copy embeds raw permission scope names (`automation.approve-gate`, `ai.approve-actions`) in prose. | `/automations` (fa+en) | `src/i18n/automationStrings.ts:14,69,124,179` |
| 8 | P3 | `/scheduling/:id`, `/catalog/:id`, `/equipment-center/:id`, `/clinics/:id`, `/workflows/:id`, `/workflow-instances/:id`, `/subscription`, `/customer-accounts/:id`, `/automations/:id` each emit 404 echo for inert GUID. | ops + admin detail routes (fa+en) | matching page component in `src/pages/*` (see per-route table) |
| 9 | P3 | `/audit` mobile/desktop list and the org-home activity chart share no single localized event-code map; fix should centralize the ad-hoc `actionLabel`/`eventLabel` helpers. | `/`, `/audit`, `/overview` (fa+en) | `src/pages/CaseDetail.tsx:717`, `Home.tsx:912`, `ReviewRoom.tsx:459`, `PortalPrescription.tsx:35` (dedupe into shared map) |
| 10 | P3 | `check:i18n` / `check-permissions` gates did not catch raw event codes rendered at runtime (backend-supplied event types); no static dictionary key to validate. | all raw-key routes (fa+en) | `frontend/scripts/check-i18n.mjs`; `frontend/scripts/check-permissions.mjs` |

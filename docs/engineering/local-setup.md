# Local setup: clone to running app

This is the developer path for a Windows workstation. It gets the API, the web
app, a migrated development database, and the first-run account journey working
without copying secrets by hand.

For the desktop installer / one-click local run, see
`docs/operations/local-setup.md`. For configuration keys and production
guidance, see `docs/engineering/environment-variables.md`. For failures, see
`docs/engineering/troubleshooting.md`.

## Verified baseline

The commands below were run on 2026-11-23 in this repository with:

| Item | Verified value |
|---|---|
| OS | Windows, PowerShell 5.1.26100.9818 |
| .NET SDK | 10.0.404 (resolves `global.json` 10.0.402 with `rollForward: latestFeature`) |
| Node / npm | Node 24.19.0, npm 11.17.0 |
| SQL Server | SQL Server 2019, `localhost`, Windows authentication, `DentalLabOs_Dev` |
| Database state | 100 applied migrations, 0 pending |
| API | `http://127.0.0.1:5199`, `/health/live` and `/health/ready` both 200 |
| Web | `http://127.0.0.1:5173`, Vite served the app shell |

`global.json` requests SDK **10.0.402** with `rollForward: latestFeature`. Any
installed **10.0.4xx** SDK satisfies it (10.0.404 here). A machine with only an
11.x SDK does not; install the 10.0.4xx band instead of editing the pin.

## Prerequisites

| Tool | Needed version | Check |
|---|---|---|
| .NET SDK | 10.0.4xx band, as pinned by `global.json` | `dotnet --version` (run at the repo root) |
| Node.js | `^20.19.0` or `>=22.12.0` (Vite 7) | `node --version` |
| npm | Ships with Node | `npm.cmd --version` |
| SQL Server | 2019 or newer, reachable at `localhost` | `sqlcmd -S localhost -E -Q "SELECT @@VERSION"` |
| sqlcmd | On `PATH` | `sqlcmd -?` |
| PowerShell | 5.1 or newer | `$PSVersionTable.PSVersion` |
| dotnet-ef | 9.0.10 (only needed to apply migrations) | `dotnet ef --version` |

No Docker is required. Windows authentication is used for local SQL Server; the
development config contains no SQL password.

> **PowerShell execution policy:** on a default Windows client, invoking `npm`
> resolves `npm.ps1` and fails with "running scripts is disabled". Use
> `npm.cmd` exactly as shown below, or allow local scripts with
> `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`. The scripts in this
> repo already invoke `npm.cmd` themselves.

## 10-minute path

Run everything from the repository root.

```powershell
# 1. Clone and enter the repository
git clone <repository-url> Morvariz
cd Morvariz

# 2. Diagnose the machine (read-only; non-zero exit means a real blocker)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1

# 3. Create the dev database only if missing, copy the local config only if
#    missing, and print the run commands. Existing databases are not migrated.
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1

# 4. Start the API (terminal 1)
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj

# 5. Start the web app (terminal 2)
cd frontend
npm.cmd install
npm.cmd run dev

# 6. Open the app
#    http://127.0.0.1:5173
```

A fresh clone normally creates the database and applies all migrations in step 3.
If the database already exists but is behind, `dev-setup.ps1` deliberately
leaves it alone. Apply pending migrations explicitly:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1 -ApplyMigrations
```

`-ApplyMigrations` is additive; it does not drop, reset, or reseed the database.
Never point it at a Test, E2E, or production database; the script refuses any
database name that does not start with `DentalLabOs_Dev` or
`Morvariz_Platform_Dev`.

### What `dev-setup.ps1` changes

| Target | Behavior | Re-runnable? |
|---|---|---|
| `src/DentalLab.Api/appsettings.Development.json` | Copied from `appsettings.Development.example.json` **only if missing** | Yes; an existing file is never overwritten |
| `DentalLabOs_Dev` | Created **only if missing**, via `scripts/ensure-database.ps1` | Yes; an existing database is never created again |
| Migrations | Applied automatically for a database this run created; for an existing database only with `-ApplyMigrations` | Yes; EF migrations are idempotent |
| Secrets | No secret is generated, printed, or written to a tracked file | Yes |

The copied file contains public `__DEV_ONLY_REPLACE_ME__` sentinels. They are
intentionally not production credentials. Never commit
`appsettings.Development.json`; it is already in `.gitignore`.

Preview changes without touching anything:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1 -WhatIf
```

Useful switches:

| Switch | Effect |
|---|---|
| `-ApplyMigrations` | Migrate an existing development database |
| `-SkipMigrations` | Never migrate, even a freshly created database |
| `-SkipConfig` | Do not create the local config file |
| `-Database <name>` | Target another development database (allowed prefix required) |
| `-Server <name>` | Target another SQL Server instance |
| `-WhatIf` | Print the plan; no writes |

## Start and verify

Terminal 1:

```powershell
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj
```

The launch profile sets `ASPNETCORE_ENVIRONMENT=Development` and binds
`http://127.0.0.1:5199`. Verify:

```powershell
Invoke-RestMethod http://127.0.0.1:5199/api/v1/info
Invoke-WebRequest http://127.0.0.1:5199/health/live -UseBasicParsing
Invoke-WebRequest http://127.0.0.1:5199/health/ready -UseBasicParsing
```

A healthy boot reports `service: DentalLab.Api`, `environment: Development`,
and `200 Healthy` from both probes. OpenAPI is available in Development at
`http://127.0.0.1:5199/openapi/v1.json`.

Terminal 2:

```powershell
cd frontend
npm.cmd install
npm.cmd run dev
```

Vite binds `127.0.0.1:5173` with `strictPort` and proxies `/api` and `/health`
to `http://127.0.0.1:5199`. If the API is stopped, the proxy returns a `503`
problem response with "API upstream is unreachable"; start the API rather than
debugging the web app.

## First-run journey

### In the browser

1. Open `http://127.0.0.1:5173/register`.
2. Register with a username, an email such as `dev@example.test`, and a password
   of at least 10 characters containing a digit, a lowercase letter, and an
   uppercase letter (for example `Morvariz!Dev1`).
3. On the pending screen, click **Confirm using the local dev inbox**
   (localized in Persian, Arabic, and German). Development does not send real
   email; the confirmation job writes a token to `dev-inbox/`.
4. If the token is not there yet, wait two seconds and click the button again.
   The job worker polls every two seconds in the development config.
5. The confirmation screen opens with `userId` and `token`, then sign in at
   `/login`.
6. A new account has no membership, so sign-in lands on `/orgs/new`. Create the
   first organization (the default time zone is `UTC`). The success screen
   returns to sign-in; sign in again to enter the organization workspace.

### In PowerShell (same journey, no browser)

This creates a disposable account and organization in the development database.
Do not run it against production.

```powershell
$api = 'http://127.0.0.1:5199/api/v1'
$suffix = Get-Date -Format 'yyyyMMddHHmmss'
$userName = "onboarding$suffix"
$email = "$userName@example.test"
$password = 'Morvariz!Dev1'

# Register
$registered = Invoke-RestMethod -Method Post -Uri "$api/auth/register" `
  -ContentType 'application/json' -Body (@{
    userName = $userName
    email = $email
    password = $password
  } | ConvertTo-Json)
$registered.userId

# Read the development confirmation token. Retry until the job worker writes it.
$confirmation = $null
for ($i = 0; $i -lt 30 -and -not $confirmation; $i++) {
  try {
    $candidate = Invoke-RestMethod "$api/dev/confirmation/$($registered.userId)"
    if ($candidate.token) { $confirmation = $candidate }
  } catch { }
  if (-not $confirmation) { Start-Sleep -Seconds 1 }
}
$confirmation.token

# Confirm the email
Invoke-RestMethod -Method Post -Uri "$api/auth/email/confirm" `
  -ContentType 'application/json' -Body (@{
    userId = $registered.userId
    token = $confirmation.token
  } | ConvertTo-Json)

# Sign in. A fresh account has no memberships; this issues a memberless token
# that may only create the first organization.
$login = Invoke-RestMethod -Method Post -Uri "$api/auth/login" `
  -ContentType 'application/json' -Body (@{
    userOrEmail = $email
    password = $password
  } | ConvertTo-Json)
$login.requiresSelection   # True
$login.memberships.Count   # 0

# Create the first organization
$org = Invoke-RestMethod -Method Post -Uri "$api/orgs" `
  -ContentType 'application/json' `
  -Headers @{ Authorization = "Bearer $($login.tokens.accessToken)" } `
  -Body (@{
    legalName = 'Morvariz Development Lab'
    timeZone = 'UTC'
  } | ConvertTo-Json)
$org.orgId

# Sign in again with the organization for a full workspace token
$session = Invoke-RestMethod -Method Post -Uri "$api/auth/login" `
  -ContentType 'application/json' -Body (@{
    userOrEmail = $email
    password = $password
    organizationId = $org.orgId
  } | ConvertTo-Json)
$session.requiresSelection  # False
$session.memberships.Count  # 1
```

Verified result on the baseline machine: register returned a user id, the
development confirmation token arrived, confirmation returned 200, login
returned a memberless token, organization creation returned an org id, and
re-login with that org returned a full token and one membership.

### Where the confirmation token lives

The Development file sender writes tokens to a git-ignored `dev-inbox/`
directory. The location is resolved per host:

1. `E2E_INBOX_DIR` when set (used by the isolated E2E stack);
2. otherwise `<AppContext.BaseDirectory>/dev-inbox`.

For `dotnet run` that is
`src/DentalLab.Api/bin/Debug/net10.0/dev-inbox`. The host creates the directory
and clears only stale token files (`confirm-*`, `invite-*`, `reset-*`, `otp-*`)
on startup.

Ask the running API where it writes:

```powershell
Invoke-RestMethod http://127.0.0.1:5199/api/v1/dev/inbox
```

The confirmation file is `confirm-<userId without dashes>.txt`; the token is on
the `Confirm-Token:` line. The dev endpoint reads the same file:

```text
GET http://127.0.0.1:5199/api/v1/dev/confirmation/{userId}
```

Both dev routes exist only in the Development environment and only when
`DevTools:Enabled` is true (the default in Development). Production returns 404
for them by construction.

## Day-2 commands

```powershell
# Build and backend tests
dotnet build DentalLab.slnx
dotnet test DentalLab.slnx --no-build

# Frontend gates
cd frontend
npm.cmd run verify
npm.cmd run build
```

The integration tests need SQL Server and a Test database. See
`docs/operations/local-setup.md` for the test-database scripts. Do not point
them at `DentalLabOs_Dev` if you want to keep your local account data.

## E2E (optional)

Playwright is fail-closed: it refuses to run without `E2E_DB_NAME` matching
`^DentalLabOs_Test_E2E(_|$)` and refuses if the API is actually connected to a
different database. The short version:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/setup-e2e-db.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290
$env:E2E_DB_NAME = 'DentalLabOs_Test_E2E'
$env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'
$env:E2E_WEB_URL = 'http://127.0.0.1:5290'
cd frontend
npx playwright test --project=desktop-1280
```

Never point the E2E guard at `DentalLabOs_Dev` or the shared `DentalLabOs_Test`.
See `docs/engineering/troubleshooting.md` for guard failures and Chrome
requirements. The config uses the system Chrome channel, not the bundled
Chromium download.

## If something fails

Run the doctor first:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1
```

It checks SDK resolution, Node/npm, SQL reachability, database existence,
migration drift, ports, `node_modules`, required config keys, and E2E
prerequisites, and prints one fix per failure. Then open
`docs/engineering/troubleshooting.md`.

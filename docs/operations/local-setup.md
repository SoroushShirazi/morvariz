# Local Setup — Morvariz Backend (M03)

## 0. One-click local run (Windows, no admin)

For a single-machine local run (no Windows service, no administrator rights):

```powershell
powershell -ExecutionPolicy Bypass -File deploy/local/Start-DentalLab.ps1
```

The launcher:

- uses the running local SQL Server with Windows Auth and the `DentalLabOs_Dev` database,
- creates `src/DentalLab.Api/appsettings.Development.json` from the example on first run
  (dev-only JWT key + OTP pepper; git-ignored),
- checks the database and applies EF migrations (idempotent, never drops data),
- builds `frontend/dist` only when missing or older than `frontend/src`,
- serves the API and the frontend together at `http://127.0.0.1:5199`,
- opens the browser.

Closing the window (or Ctrl+C) stops the app. Lab data stays in SQL Server and
the filestore directory. Shortcuts named **Morvariz (Local)** are created on
the desktop and in the Start Menu.

Useful switches: `-Port 5200`, `-SkipDbSetup`, `-Rebuild`, `-NoBrowser`.

### Per-user install (no admin, no .NET SDK needed at run time)

To install the self-contained build for the current user:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/local/Install-Local.ps1 -Start
```

This publishes (unless `deploy/windows/stage` already exists), installs to
`%LOCALAPPDATA%\Programs\DentalLabOS`, keeps data in
`%LOCALAPPDATA%\DentalLabOS\data`, applies migrations, and points the
**Morvariz (Local)** Desktop/Start Menu shortcuts at the installed app.
Uninstalling is just removing the install folder plus the shortcuts; the SQL
database and data folder are never deleted by the install script.

### Updating the installed app after a code change

After changing backend or frontend source, update the installed desktop app with:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/local/Update-Local.ps1
```

The update script:

1. publishes a fresh self-contained API + production frontend,
2. stops the running installed app and swaps in the new files,
3. preserves `appsettings.Development.json` (JWT key, OTP pepper, local paths),
4. applies pending EF migrations (additive only; never drops data),
5. refreshes the shortcut icon and starts the app again.

The SQL database (`DentalLabOs_Dev`) and `%LOCALAPPDATA%\DentalLabOS\data` are
preserved. Use `-NoStart` to update without launching the app, or `-Port 5200`
for a different port.

Prerequisites: .NET SDK 10.0.402 (pinned by `global.json`), SQL Server 2019 reachable at
`localhost` with Windows Auth, `sqlcmd` on PATH, PowerShell. No Docker needed. No secrets needed
for local runs (Windows Auth + dev-trusted TLS).

## 1. Databases (idempotent scripts — they only CREATE the two project DBs if missing)

```powershell
powershell -ExecutionPolicy Bypass -File scripts/setup-devdb.ps1    # DentalLabOs_Dev + M03_Operations
powershell -ExecutionPolicy Bypass -File scripts/setup-testdb.ps1   # DentalLabOs_Test + M03_Operations
```

Both set compatibility level 150 explicitly and apply EF migrations. Existing databases are never
touched (no drop/alter/reseed of anything else). Test DB can also be recreated by the xUnit
harness itself (`TestDatabaseSetup.EnsureReadyAsync`: create-if-missing + `Migrate()`).

Override the test connection (CI agents, named instances) WITHOUT code changes:

```powershell
$env:DentalLab_TestConnection = 'Server=.;Database=DentalLabOs_Test;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
```

## 2. Run the API (canonical: 127.0.0.1:5199 — matches the frontend proxy and E2E)

```powershell
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj
```

This binds `http://127.0.0.1:5199` via `Properties/launchSettings.json` (explicit IPv4
loopback: `localhost` may resolve to `::1` on some machines while Kestrel listens on
IPv4, which surfaces as proxy connection failures). Override the database WITHOUT code
changes: `$env:ConnectionStrings__Default = 'Server=localhost;Database=DentalLabOs_Test;...'`.

Rate limiting (`RateLimit` section, `src/DentalLab.Api/RateLimiting/`): fixed-window per-IP
policies `auth-login` (default 120/min: login/refresh/logout/change-password **plus
`/auth/otp/verify` and `/auth/otp/link**) and `auth-register` (default 120/min:
register/reset/confirm/invite-accept **plus `/auth/otp/request**). OTP endpoints additionally
enforce per-destination resend-cooldown and per-challenge attempt caps server-side, so one
abusive IP is throttled without letting anyone lock a victim's number by spamming requests. Rejections are
429 problem+json (`code: rate-limited`) with `Retry-After: 60` + correlation ID. Budgets are
deliberately generous: mandatory email confirmation + per-account lockout remain the real
account defenses (a 30/min trial 429'd the E2E suite's legitimate isolated-account bursts —
recorded). Override per environment WITHOUT code changes:
`$env:RateLimit__LoginPerMinute = '60'`. No throttle on business APIs by design.

## 2b. Run the frontend (M04 UI slice)

```powershell
cd frontend
npm install
npm run dev     # http://127.0.0.1:5173, proxies /api + /health to the .NET API (:5199)
```

Gates: `npm run typecheck` (tsc clean) and `npm run build` (tsc + production bundle).
Production API base is same-origin `/api/v1`; override at build time with `VITE_API_URL`.
Full flow to try: register → login → create first org → re-login with org → invite member →
suspend/reactivate → audit list. Details: `frontend/README.md`.

## 2d. Long runs: dev-process lifetime (E2E stability note)

Sandboxed background shells are reaped after ~25–30 minutes, which kills `dotnet run`
(API :5199) and `vite` (WEB :5173) mid-suite and cascades into `ECONNREFUSED` test
failures that look like product bugs but are not. Mitigations, in order:

1. Run one gate at a time (`-Project desktop`, then `-Project mobile`) inside a fresh
   server window — each suite takes ~6–7 min, well inside the lifetime.
2. `scripts/run-e2e.ps1` re-gates API/WEB readiness before EACH project and records
   `SERVERS-AFTER: API=… WEB=…` in the per-project log, so a reaped server fails fast
   with a clear message instead of dozens of connection errors.
3. If a full-suite run shows `ECONNREFUSED`/`Failed to fetch` clusters, check the tail
   `SERVERS-AFTER` line first: `DOWN` means restart the servers and rerun; isolated
   single-test failures with `UP` servers are real flakes/bugs — triage standalone.
4. Never "fix" this by loosening production rate limits or adding blanket test
   retries: the suite already has bounded, transient-only retries (`loginWithRetry`,
   `reloadWithSession` in `frontend/e2e/helpers.ts`).

## 2c. Files & digital assets (M07)

- Metadata lives in SQL (`files.DigitalAssets`, `files.CaseAssetLinks`); bytes live in the
  configured `FileStorage:RootPath` (default `filestore/` under the API base directory, gitignored,
  never web-served). Keys are generated and tenant-prefixed — user filenames never become paths.
- Accepted types and the size cap come from `FileStorage` in `appsettings.json`
  (`image/png`, `image/jpeg`, `application/pdf`, `application/zip`, `text/plain`,
  `model/stl`, `model/obj`, `model/ply`, `model/gltf-binary`; `MaxBytes` 200 MB). STL/OBJ/PLY are accepted only after structural
  sniffing (binary STL header + facet length, or ASCII `solid`/`facet`; OBJ must declare `v`/`f`;
  PLY must declare the `ply` magic + `end_header`); GLB (binary glTF) only after magic + version + length checks.
  Kestrel/FormOptions are aligned to that cap at startup.
- Endpoints: `POST /api/v1/orgs/{orgId}/files` (multipart `file` + optional `caseId`),
  `GET /api/v1/files/{id}`, `GET /api/v1/files/{id}/content` (authorized stream),
  `DELETE /api/v1/files/{id}`, `GET|POST /api/v1/cases/{id}/attachments`,
  `DELETE /api/v1/cases/{id}/attachments/{assetId}`. Permissions: `assets.read`,
  `assets.upload`, `assets.download`, `assets.delete` (owners bypass).
- Deletion is soft in SQL and removes the bytes once unlinked; the audit row remains.
- Not implemented in this slice: versioning, retention/purge jobs, previews/processing queue.

## 2c-bis. Studio: case models and measurements

- Open `/org/{orgId}/studio?caseId={caseId}` (the case Files panel links to it for STL/OBJ/PLY).
  The model is fetched through `GET /api/v1/files/{id}/content` and parsed in the browser; the
  bundled sample and local-file preview remain available and are labelled as not being case data.
- Measurements are stored in SQL (`studio.CaseMeasurements`) per case + asset:
  `GET|POST /api/v1/cases/{caseId}/measurements?assetId=`, `DELETE .../{measurementId}`.
  Permissions: `design.read` / `design.upload` (owners bypass). The asset must be attached to that
  case, and the server recomputes the distance from the stored points.
- Units are honest: STL/PLY/OBJ carry no physical unit, so results show model units (`u`) unless
  the operator explicitly ticks "This model is in millimetres" (stored with the measurement).
- Migrations: `M07_DigitalAssets`, then `M10_StudioMeasurements` (`scripts/setup-testdb.ps1`
  applies both to the Test DB).


## 2d. Development email confirmation

Local runs use `FileDevInbox`: confirmation/reset/invite tokens are written to the gitignored
`dev-inbox/` directory (no email provider). The directory is resolved once per host:

1. `E2E_INBOX_DIR` when set (absolute; use it for isolated/Release/published hosts);
2. otherwise `<AppContext.BaseDirectory>/dev-inbox` — next to the running binaries, whether
   that is `src/DentalLab.Api/bin/<Configuration>/net10.0`, a published folder, or the
   installed app folder.

The API creates the directory on startup and clears only stale token files
(`confirm-*`, `invite-*`, `reset-*`, `otp-*`) from the previous run; unrelated files are
left alone. `GET /api/v1/dev/inbox` reports the resolved path so the E2E harness never has
to guess or create a `%LOCALAPPDATA%\Programs\...` junction.

In development the registration screen offers "confirm using the local dev inbox", which
reads `GET /api/v1/dev/confirmation/{userId}` — mapped **only** in Development and behind
`DevTools:Enabled` (default true there). Production returns 404 for these routes;
confirmation policy is never bypassed. To disable locally:
`$env:DevTools__Enabled = 'false'`.

## 2e. OTP login and SMS providers (M36)

- Mobile + national-code + OTP sign-in: `POST /api/v1/auth/otp/request|verify`
  (anonymous) and `POST /api/v1/auth/otp/link` (authenticated). Mobile and national-code
  HMAC bind to the user account (unique, verified); unbound mobiles get a uniform 401
  on verify with no account signal.
- `ISmsSender` selection by `Sms:Provider` (see `DependencyInjection`): unset (and any
  Production value) → `DisabledSmsSender`, and OTP request fails closed with 503
  `dependency-unavailable` (never a fake 200). Development → `FileSmsInbox` (codes in
  gitignored `dev-inbox/`, operator/E2E copies them; masked in logs). `Test` (never in
  Production) → in-memory `TestSmsOutbox`.
- `Otp:NationalCodePepper` (min 16 chars, `ValidateOnStart`): required. Development reads
  it from git-ignored `appsettings.Development.json`; **Production MUST set it via
  environment/secret store** (`Otp__NationalCodePepper`) or the host refuses to start.
- No real SMS provider is wired: enabling one means implementing `ISmsSender` against the
  vendor contract (timeout/retry/idempotency, never logging codes) and setting
  `Sms:Provider` accordingly. Until then the 503 path is the honest production behavior.

Local config: `appsettings.json` (committed defaults, no secrets) +
`appsettings.Development.json` (git-ignored; copy from `appsettings.Development.example.json`).
`Jwt:SigningKey` MUST be overridden outside committed config (dev file, user-secrets, or env);
ValidateOnStart fails fast on missing/short keys. Production uses `LoggingSender`
(metadata-only mail/reset delivery, delivery=manual); Development writes full links to gitignored
`dev-inbox/` (operator copies them). First-org flow: register → confirm → login (memberless token)
→ POST /api/v1/orgs → re-login with orgId for a full token.
Probes: `GET /health/live`, `GET /health/ready`, `GET /api/v1/info`, OpenAPI `/openapi/v1.json`
(Development only). File store root `./filestore` is created on startup; Serilog file logs go to
`./logs` under the app base directory (both resolve inside `bin/` during local runs, hence untracked).

## 3. Build & tests

```powershell
dotnet restore DentalLab.slnx
dotnet build DentalLab.slnx --no-restore        # gate: 0 warnings, 0 errors
dotnet test DentalLab.slnx --no-build           # 106 tests (26 unit + 4 arch + 76 integration)
```

Integration tests need SQL Server + the Test DB (see §1); they reset the `platform`,
`identity`, `org`, `audit`, `crm`, and `catalog` schemas via Respawn and run serially
(`DisableTestParallelization`).

## 4. Migrations (repeatable)

```powershell
dotnet ef migrations add <Name> --project src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj `
  --startup-project src/DentalLab.Api/DentalLab.Api.csproj --context OperationsDbContext `
  --output-dir Persistence/Migrations
dotnet ef database update --project ... --startup-project ... --context OperationsDbContext
```

Rules: review SQL before applying; destructive changes need backfill + backup + rollback notes;
`EnsureCreated` is banned outside throwaway DBs; compat stays 150 (verify after every migration).

## 5. User Secrets (local dev passwords, when a future slice needs them — not needed in M03)

```powershell
dotnet user-secrets init --project src/DentalLab.Api/DentalLab.Api.csproj
dotnet user-secrets set "External:ApiKey" "dev-only-value" --project src/DentalLab.Api/DentalLab.Api.csproj
```

Never commit secrets: `.gitignore` already excludes `appsettings.Development.json`, `*.Local.json`,
`.env`, `*.pfx`, `*.key`.

## 6. Optional local AI (Ollama)

The copilot answers from data the signed-in user may read, and composes the
sentence with a local model when one is configured. The model runtime is **not**
bundled in the installer; without it the copilot returns a typed
`ai-provider-unavailable` error instead of a fabricated answer.

Install once per machine, per user:

```powershell
# 1. Portable Ollama under the app data folder:
#      %LOCALAPPDATA%\DentalLabOS\ollama\ollama.exe
#      %LOCALAPPDATA%\DentalLabOS\ollama\models\
#      %LOCALAPPDATA%\DentalLabOS\ollama\start-ollama.cmd
#    start-ollama.cmd sets OLLAMA_MODELS=%~dp0models and runs: ollama.exe serve

# 2. Pull a model once (about 1 GB):
$env:OLLAMA_MODELS = "$env:LOCALAPPDATA\DentalLabOS\ollama\models"
& "$env:LOCALAPPDATA\DentalLabOS\ollama\ollama.exe" pull qwen2.5:1.5b

# 3. Point the app at it, in the installed app folder's appsettings.Production.json:
#    "Ai": { "Provider": "ollama", "Model": "qwen2.5:1.5b", "TimeoutSeconds": 45 }
```

`Start-DentalLab.ps1` starts `start-ollama.cmd` when it exists and the model
server is not already listening, so the copilot comes back with the app. If the
server dies mid-session the copilot fails closed with the same typed error; the
next app start brings it back.

Verify:

```powershell
Invoke-RestMethod http://127.0.0.1:11434/api/tags   # lists qwen2.5:1.5b
```

Then in the app: Copilot, ask about one case. The engine panel must read
`ollama / qwen2.5:1.5b` and list the sources it read. A 1.5B model is used on
purpose: a 3B model exceeds a 4 GB GPU and generates at about 1 token/second.

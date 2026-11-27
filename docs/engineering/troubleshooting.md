# Troubleshooting local development

Run the doctor first; it usually names the blocker and the fix in one pass:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1
```

Each section below follows the same shape: **symptom -> cause -> fix**, then a
way to verify. Never paste a signing key, OTP pepper, SMTP password, webhook
secret, or connection string with credentials into an issue or chat.

---

## 1. `Hosting failed to start` with `OptionsValidationException`

**Symptom**

```text
[ERR] Hosting failed to start
System.AggregateException: One or more errors occurred.
(DataAnnotation validation failed for 'JwtOptions' members: 'SigningKey'
 with the error: 'The SigningKey field is required.'.)
(DataAnnotation validation failed for 'OtpOptions' members: 'NationalCodePepper'
 with the error: 'NationalCodePepper must be at least 16 characters.'.)
```

**Cause**

`Jwt:SigningKey` is missing or shorter than 32 characters, and/or
`Otp:NationalCodePepper` is missing or shorter than 16 characters. Options are
validated on start (`ValidateOnStart`) on purpose; there is no silent fallback
key. A fresh clone has no `appsettings.Development.json` until setup creates it.

**Fix**

```powershell
cd <repository-root>
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1
```

That copies the example config only if the target is missing. If the API is
started from a terminal that already has an environment override, confirm it is
not empty:

```powershell
$env:Jwt__SigningKey.Length
$env:Otp__NationalCodePepper.Length
```

If you intentionally deleted the local file, recreate it:

```powershell
Remove-Item src/DentalLab.Api/appsettings.Development.json
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1
```

Do not "fix" this by shortening the validators or pasting a production key into
a tracked file.

**Verify**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj
```

The doctor reports both keys as configured (it prints lengths, never values).

---

## 2. `A compatible .NET SDK was not found` / SDK pin mismatch

**Symptom**

```text
The command could not be loaded, possibly because:
  * You intended to execute a .NET SDK command:
      A compatible .NET SDK was not found.
Requested SDK version: 10.0.402
global.json file: ...\global.json
Installed SDKs:
```

or `dotnet --version` exits non-zero only inside this repository.

**Cause**

`global.json` requests the 10.0.4xx feature band with
`rollForward: latestFeature`. An installed 10.0.404 or later 10.0.4xx SDK
satisfies it; an 11.x-only machine does not. The project targets `net10.0`.

**Fix**

```powershell
dotnet --list-sdks
dotnet --version          # run at the repository root, where global.json applies
```

Install the .NET 10 SDK (10.0.4xx) from
<https://dotnet.microsoft.com/download>, reopen the terminal, and rerun:

```powershell
dotnet --version
```

Only change `global.json` deliberately, together with the team. Raising
`rollForward` to `latestMajor` to hide a missing 10.0.4xx SDK is not a supported
fix for this repo.

---

## 3. `The process cannot access the file ... DentalLab.Api.dll`

**Symptom**

```text
error MSB3021: Unable to copy file "...\DentalLab.Api.dll" to "...".
The process cannot access the file because it is being used by another process.
```

or a build succeeds but `dotnet run` fails to replace the output.

**Cause**

A previous API instance is still running from the same output folder. This is
common after closing a terminal without stopping `dotnet run`, or when two
worktrees accidentally point at the same build output.

**Fix**

Find only the listener on the API port, then stop that process:

```powershell
Get-NetTCPConnection -State Listen -LocalPort 5199 |
  Select-Object LocalAddress, LocalPort, OwningProcess
Get-Process -Id <pid>
Stop-Process -Id <pid>
```

Then rebuild:

```powershell
dotnet build src/DentalLab.Api/DentalLab.Api.csproj
```

Never run `Get-Process dotnet | Stop-Process` or a blanket `taskkill /IM
dotnet.exe`; other worktrees and tools may be using .NET at the same time.

**Verify**

```powershell
Get-NetTCPConnection -State Listen -LocalPort 5199 -ErrorAction SilentlyContinue
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj
```

---

## 4. SQL Server is not running or cannot be reached

**Symptom**

```text
A network-related or instance-specific error occurred while establishing a
connection to SQL Server. The server was not found or was not accessible.
```

or:

```text
Cannot open database "DentalLabOs_Dev" requested by the login.
The login failed.
```

`sqlcmd` may also report `Sqlcmd: Error: Microsoft ODBC Driver ...`.

**Cause**

The SQL Server service is stopped, the instance name is different, Windows
authentication does not have access, or the database has not been created.

**Fix**

```powershell
Get-Service | Where-Object { $_.Name -like 'MSSQL*' } |
  Select-Object Name, Status, DisplayName
Start-Service 'MSSQLSERVER'   # use the actual service name from the list
sqlcmd -S localhost -E -Q "SELECT @@VERSION"
sqlcmd -S localhost -E -Q "SELECT DB_ID(N'DentalLabOs_Dev')"
```

`DB_ID` returns `NULL` when the database is missing. Create it safely:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1
```

The script creates the database only if missing and never drops or resets it.
If the instance is not `localhost`, pass `-Server <instance>` to `dev-setup.ps1`
and `dev-doctor.ps1`, and update `ConnectionStrings__Default`.

**Verify**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1
```

The doctor reports the server version, database existence, compatibility level,
and migration count.

---

## 5. The database exists but has pending migrations

**Symptom**

The API starts but an endpoint fails with `Invalid object name 'identity.Users'`
or a similar missing-table error, or the doctor reports:

```text
[FAIL] Migrations - 0 applied / 100 in this checkout; 100 pending
```

**Cause**

The database was created before the current branch's migrations, or it was
created empty by another tool. The API does not run migrations at startup.

**Fix**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1 -ApplyMigrations
```

`-ApplyMigrations` is required for an existing database; the default setup
deliberately leaves an existing database untouched. Migrations in this repo are
additive and never drop or reseed data, but review the migration list if the
database contains data you care about.

**Verify**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1
```

Look for `0 pending` and `compatibility_level=150`.

---

## 6. `E2E DATABASE GUARD REFUSED`

**Symptom**

```text
E2E DATABASE GUARD REFUSED - the Playwright suite will not run.

E2E_DB_NAME is not set. ...
```

or a message that `E2E_DB_NAME` does not match
`^DentalLabOs_Test_E2E(_|$)`, or that the API is connected to a different
database.

**Cause**

The Playwright config is fail-closed by design. It requires a dedicated
isolated database and verifies the API process's actual SQL session, not just
the environment variable. `DentalLabOs_Dev` and the shared `DentalLabOs_Test`
are refused.

**Fix**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/setup-e2e-db.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290
```

Then in the test shell:

```powershell
$env:E2E_DB_NAME = 'DentalLabOs_Test_E2E'
$env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'
$env:E2E_WEB_URL = 'http://127.0.0.1:5290'
cd frontend
npx.cmd playwright test --project=desktop-1280
```

For a tagged isolated database, use
`DentalLabOs_Test_E2E_<tag>` in both the stack setup and `E2E_DB_NAME`. The
guard also needs `sqlcmd` plus permission to read
`sys.dm_exec_sessions`; a local Windows-authenticated SQL Server provides that.

**Verify**

```powershell
$env:E2E_DB_NAME = 'DentalLabOs_Test_E2E'
$env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'
cd frontend
node scripts/e2e-db-guard.mjs
```

The guard prints the expected database, the API's `/info` identity, readiness,
and the observed SQL database. It must say `verified isolated database`.

---

## 7. Playwright cannot find Chrome / browser executable

**Symptom**

```text
browserType.launch: Chromium distribution 'chrome' is not found at ...
```

or an `Executable doesn't exist` message for the browser channel.

**Cause**

`frontend/playwright.config.ts` uses `channel: 'chrome'`, so it launches the
system Google Chrome installation. It does not use Playwright's bundled
Chromium. The Playwright CDN is not reachable from every environment.

**Fix**

Install Google Chrome normally, or install the channel explicitly:

```powershell
cd frontend
npx.cmd playwright install chrome
```

Then verify the executable exists:

```powershell
Test-Path 'C:\Program Files\Google\Chrome\Application\chrome.exe'
Test-Path 'C:\Program Files (x86)\Google\Chrome\Application\chrome.exe'
```

Do not switch the config to `chromium` just to make a local run pass; the gate
is defined against system Chrome for this repository.

---

## 8. `npm.ps1 cannot be loaded because running scripts is disabled`

**Symptom**

```text
npm : File C:\Program Files\nodejs\npm.ps1 cannot be loaded because running
scripts is disabled on this system.
```

**Cause**

Windows PowerShell resolves `npm` to the `npm.ps1` shim, and the effective
execution policy is `Restricted` (the default on this baseline machine).

**Fix**

Use the `.cmd` shim; it always works without changing machine policy:

```powershell
cd frontend
npm.cmd install
npm.cmd run dev
npm.cmd run verify
```

If you prefer bare `npm` for your own shell, allow signed local scripts for the
current user (a machine-policy decision, not a repository change):

```powershell
Set-ExecutionPolicy -Scope CurrentUser RemoteSigned
```

The repository scripts (`dev-setup.ps1`, `dev-doctor.ps1`, `run-e2e.ps1`) invoke
`npm.cmd` themselves where needed.

---

## 9. Port 5199 or 5173 is already in use

**Symptom**

```text
Failed to bind to address http://127.0.0.1:5199: address already in use.
```

or Vite exits because `strictPort` is enabled and 5173 is taken.

**Cause**

Another API, dev server, or unrelated process owns the port. A worktree may
still have its API running from a previous session.

**Fix**

Identify the owner and stop only that process:

```powershell
Get-NetTCPConnection -State Listen -LocalPort 5199 |
  Select-Object LocalAddress, LocalPort, OwningProcess
Get-Process -Id <pid>
Stop-Process -Id <pid>
```

For a deliberate second instance, use another port:

```powershell
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj --urls http://127.0.0.1:5299
$env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'
$env:E2E_WEB_PORT = '5290'
cd frontend
npm.cmd run dev
```

The E2E stack script already does this on conflict-free ports.

---

## 10. Vite returns `503` with `API upstream is unreachable`

**Symptom**

The web page loads, but API calls fail with a `503` problem response whose title
is `API upstream is unreachable. Start the backend first.`

**Cause**

The API is stopped, crashed, or bound to a different port than the Vite proxy
target (`http://127.0.0.1:5199` by default).

**Fix**

Start the API in another terminal:

```powershell
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj
Invoke-RestMethod http://127.0.0.1:5199/api/v1/info
```

If the API intentionally runs elsewhere, start Vite with the matching target:

```powershell
$env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'
$env:E2E_WEB_PORT = '5173'
cd frontend
npm.cmd run dev
```

The proxy uses `127.0.0.1`, not `localhost`, because `localhost` can resolve to
`::1` while Kestrel listens on IPv4.

---

## 11. Login fails immediately after registration

**Symptom**

Registration returns a user id, but `/auth/login` returns a generic
authentication failure until the email is confirmed.

**Cause**

Unconfirmed accounts cannot sign in by policy. Repeated failed attempts do not
lock the account, but they will not succeed either.

**Fix**

Read the development confirmation token and confirm the email first. The
browser flow offers **Confirm using the local dev inbox**; the API equivalent is
in `docs/engineering/local-setup.md`. Check the token location:

```powershell
Invoke-RestMethod http://127.0.0.1:5199/api/v1/dev/inbox
```

If the token file does not exist yet, wait for the job worker (two-second poll
in the development config) and retry the endpoint. The token file is
`confirm-<userId without dashes>.txt`, on the `Confirm-Token:` line.

**Verify**

`POST /api/v1/auth/email/confirm` returns 200, then `/auth/login` returns a
memberless token (`requiresSelection: true`, zero memberships). That is the
expected state for a fresh account; create the first organization next.

---

## 12. `dotnet ef` is not installed when applying migrations

**Symptom**

`dotnet ef database update` fails with "Could not execute because the specified
command or file was not found" or `dotnet-ef` is not recognized.

**Cause**

The EF tool is a global/local tool, not part of the SDK. The baseline uses
9.0.10.

**Fix**

```powershell
dotnet tool install --global dotnet-ef --version 9.0.10
dotnet ef --version
```

If a previous version is installed, update it:

```powershell
dotnet tool update --global dotnet-ef --version 9.0.10
```

Then rerun `dev-setup.ps1 -ApplyMigrations`.

---

## 13. `appsettings.Development.json` is invalid JSON

**Symptom**

The host fails before options validation with a JSON reader error, or the doctor
reports:

```text
[FAIL] appsettings.Development.json - could not be parsed: ...
```

**Cause**

A manual edit removed a comma, added a trailing comma that PowerShell 5.1's
parser rejects, or used an unquoted value. The API's configuration reader
accepts `//` comments, but the file must otherwise be valid JSON.

**Fix**

Validate the file, or regenerate it from the tracked example. Regenerating is
safe only because the file is a git-ignored development file:

```powershell
Rename-Item src/DentalLab.Api/appsettings.Development.json appsettings.Development.json.broken
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1
```

Compare the broken file before deleting it if it contains local overrides you
need. The example contains no real secrets.

**Verify**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1
```

The configuration section should report the file as present and parsed.

---

## Still blocked?

1. Run `scripts/dev-doctor.ps1` and keep the full output.
2. Check `docs/engineering/local-setup.md` for the expected path and ports.
3. Check `docs/engineering/environment-variables.md` for the key that is
   missing or out of range.
4. When reporting a problem, include the command, the exact error line, the
   doctor output, and the environment (.NET/Node/SQL versions). Redact every
   secret and connection-string password.

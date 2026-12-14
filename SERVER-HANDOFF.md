# Morvariz 1.1.5 — server handoff

Everything needed to build, migrate and run the product on your own server.
No secret is stored in this archive: connection strings, JWT keys, the OTP
pepper and SMTP credentials are supplied by the operator at install time.

## What is in here

| Path | Contents |
| --- | --- |
| `DentalLab.slnx` | Solution: API, Application, Domain, Infrastructure (net10.0) + 3 test projects |
| `frontend/` | React 19 + Vite 7 + Tailwind 4 app, fa/en/ar/de, RTL |
| `src/DentalLab.Infrastructure/Persistence/Migrations/` | EF Core migrations — latest is **M137** (`20261213124407_M137_CaseInvoiceIdempotencyKeys`) |
| `deploy/windows/` | `Publish.ps1`, `Install.ps1`, `Uninstall.ps1`, `Build-Release.ps1`, `Verify-Installation.ps1`, Inno Setup script |
| `scripts/` | dev/test/E2E database setup, isolated E2E stack, gate runner |
| `docs/` | architecture, operations, security, release documentation |
| `reports/` | delivery evidence: continuation, finalization, implementation phase, audits |

## Requirements

- .NET SDK **10.0.402** (`global.json` pins it, `rollForward: latestFeature`)
- Node.js 20+ and npm (the frontend lockfile is committed)
- SQL Server 2019+ with compatibility level 150
- Windows only for the installer path (Inno Setup 6 needed only for `Build-Release.ps1`)

## Path A — single Windows server (installer layout)

```powershell
# 1. publish API (self-contained win-x64) + production frontend into deploy/windows/stage
powershell -ExecutionPolicy Bypass -File deploy/windows/Publish.ps1

# 2. install as a Windows service (run elevated)
powershell -ExecutionPolicy Bypass -File deploy/windows/Install.ps1 `
  -ConnectionString 'Server=localhost;Database=DentalLabOs;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True' `
  -Url 'http://0.0.0.0:5200' `
  -PublicUrl 'http://<your-host>:5200'

# 3. verify the deployed files against the version manifest
powershell -ExecutionPolicy Bypass -File deploy/windows/Verify-Installation.ps1 -TargetDir deploy/windows/stage
```

`Install.ps1` writes `appsettings.Production.json` (operator connection string,
generated JWT key, data directories outside the install directory), applies
migrations, registers the `DentalLabOs` service and polls `/health/ready`.
It never deletes or reseeds data, and it refuses to re-run over an existing
install — uninstall first.

No default admin account exists by design: the first operator registers the
owner account in the app (first-run bootstrap).

## Path B — manual publish (any host)

```powershell
dotnet build DentalLab.slnx
dotnet publish src/DentalLab.Api/DentalLab.Api.csproj -c Release -o <out-dir>

# apply migrations (the published binary supports --migrate)
<out-dir>/DentalLab.Api.exe --migrate

# frontend bundle
cd frontend
npm ci
npm run build      # runs encoding + i18n + typecheck + unit tests + vite build
# copy frontend/dist to your static host, or point Frontend:Path at it
```

If the API also serves the SPA, set `Frontend__Path` to the directory holding
`index.html`; the API then serves static files and maps the SPA fallback.
Leave it unset for API-only mode.

## Configuration (environment variables)

| Variable | Purpose |
| --- | --- |
| `ConnectionStrings__Default` | SQL Server connection string |
| `Jwt__SigningKey` | signing key, at least 32 characters, never committed |
| `Otp__NationalCodePepper` | pepper for national-code hashing |
| `Smtp__Host`, `Smtp__Port`, `Smtp__User`, `Smtp__Password`, `Smtp__From` | outbound email |
| `Frontend__Path` | optional SPA bundle directory |
| `FileStorage__RootPath` | file store root (defaults to `filestore`) |

Health probes: `/health/live` (process) and `/health/ready` (database and
essentials).

## Database notes

- Migrations are additive and ordered; M135–M137 add tenant indexes, branch
  stock pin filters and per-organization idempotency keys for case and invoice
  creation.
- Develop against separate databases (`DentalLabOs_Dev`, `DentalLabOs_Test`,
  `DentalLabOs_Test_E2E`). The E2E helpers in `scripts/` refuse to run against
  anything that does not match the `DentalLabOs_Test*` prefix.
- Backups: `deploy/windows/Backup-Database.ps1` and
  `deploy/windows/Restore-Verify.ps1`.

## Verify before deploying

```powershell
dotnet build DentalLab.slnx
dotnet test tests/DentalLab.UnitTests
dotnet test tests/DentalLab.ArchitectureTests

cd frontend
npm ci
npm run verify
```

End-to-end suites need the isolated stack:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1
cd frontend
npx playwright test e2e/cases.spec.ts e2e/studio.spec.ts --project=desktop-1280
```

## Pushing this work to GitHub

The work sits on the branch `release/1.1.5-hardening` (four commits on top of
`af05433`). It is pushed without force, so an unrelated remote history can never
be overwritten:

```powershell
git remote add origin https://github.com/SoroushShirazi/Morvariz.git
git push -u origin release/1.1.5-hardening
```

If the remote already has `main`/`master` with its own history, open a pull
request from `release/1.1.5-hardening` instead of pushing to the default branch.

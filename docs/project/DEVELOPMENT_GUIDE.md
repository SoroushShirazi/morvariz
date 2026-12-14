# Morvariz — Development Guide

Prerequisites: .NET 10 SDK (`global.json`), Node 20+, SQL Server 2019 on
`localhost` (databases `DentalLabOs_Dev`, `DentalLabOs_Test`), Playwright system
Chrome (repo pins `@playwright/test`; browsers via `npx playwright install` if missing).

## Backend (API on http://127.0.0.1:5199)
```powershell
dotnet build DentalLab.slnx
$env:ConnectionStrings__Default='Server=localhost;Database=DentalLabOs_Test;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
$env:ASPNETCORE_ENVIRONMENT='Development'
Start-Process dotnet 'run --project src/DentalLab.Api/DentalLab.Api.csproj --no-build --urls http://127.0.0.1:5199' -WindowStyle Hidden
```
Stop any running API before `dotnet build` (Windows DLL lock). Dev DB uses the
default connection string in `appsettings.json`; secrets live in gitignored
`appsettings.Development.json` / env — never commit them.

## Frontend (Vite on http://127.0.0.1:5173)
```powershell
cd frontend
npm run dev            # or: npx vite --port 5173 --strictPort --host 127.0.0.1
npm run build          # tsc --noEmit && vite build
```

## Tests
```powershell
dotnet test DentalLab.slnx --no-build        # backend: 26 + 4 + N integration
cd frontend; npx playwright test --reporter=line   # E2E vs Test DB (needs both servers)
node scripts/check-i18n.mjs                  # 4-language parity + prose audit
node scripts/validate-roadmap.mjs            # roadmap integrity
```
E2E requires both servers live; environment restarts kill background processes.

## Migrations
```powershell
dotnet ef migrations add Mxx_Name --project src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj --startup-project src/DentalLab.Api/DentalLab.Api.csproj
dotnet ef database update --project ... --startup-project ... --connection '<dev/test connection>'
```
Rules: additive only without explicit approval; update the model snapshot by
generating (never hand-edit); extend Respawn `SchemasToInclude` in
`tests/.../TestInfrastructure.cs` when adding a schema; Test DB auto-migrates
in the harness, Dev DB needs the manual update.

## Known gotchas
- Windows DLL lock: stop API before build.
- PowerShell has no `sed/tail/&&`; never use `Get-Content/Set-Content` roundtrips
  on non-ASCII files (mojibake) — use byte-level ops or the edit tool.
- Playwright `name` matches substrings (use `exact:true`/scoped locators); drawer
  stays mounted during exit animation (wait for detach); mobile has no sidebar.
- `addInitScript` re-runs on reload (seed language only if absent).
- Admin credentials via env only (`DENTALAB_ADMIN_PASSWORD`); Test DB destructive
  setup allowed, never against `DentalLabOs_Dev`.

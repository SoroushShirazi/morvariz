# Demo Environment Architecture (Batch108)

## Identity
- Environment name: `Demo`. Database: `DentalLabOs_Demo` (SQL Server localhost, compatibility 150, 55 migrations incl. M89, verified equal to Test_E2E).
- API: `dotnet run` DentalLab.Api on `http://127.0.0.1:5399` with `ConnectionStrings__Default` → Demo DB, dev-only Jwt/Otp keys from env (same values as `appsettings.Development.example.json`; real env wins), `ASPNETCORE_ENVIRONMENT=Development`.
- Web: vite on `:5390` (loopback) proxying `/api` + `/health` to the Demo API. Same-origin for browsers: no CORS weakening, no host hardcoding (`VITE_API_URL` unset → relative `/api/v1`).
- Mobile preview: second vite on `:5391` with `--host 0.0.0.0` (same proxy target). Phone loads page from LAN IP; API calls stay same-origin.

## What Demo is NOT
- Not a Production build serving path (guest sees vite dev server; documented in limitations + owner guide; no HMR/debug leaks of secrets — dev keys only).
- Not shared: Test (`:5199/:5190`), E2E (`:5299/:5290`), foreign `:5173` untouched; verified by PID/command-line ownership before every action.

## Ports
| Use | API | Web |
|---|---|---|
| Test (existing) | 5199 | 5190 |
| E2E (existing) | 5299 | 5290 |
| **Demo** | **5399** | **5390** (+5391 mobile preview, ephemeral) |

<div align="center">

![Morvariz — dental laboratory operating system](frontend/public/og-cover.png)

# Morvariz

**One auditable case record for the dental laboratory — from prescription intake to delivery.**

</div>

Morvariz is a dental-laboratory operating system. Every laboratory workflow hangs
off the same case record: intake, production, quality, files, finance, inventory,
equipment, licensing and clinic collaboration — so nothing lives in a side
spreadsheet and every state change is attributable.

## What it covers

- **Cases & intake** — multi-step prescription intake wizard, case lifecycle,
  dental chart, case presentation, job packs and design handoff.
- **Digital Studio** — 3D mesh viewer, clipping planes, exploded views,
  precision measurement, model comparison, mesh analysis and tooth selection.
- **Production** — task queue, execution center, control tower, CAD/CAM
  workspace, scheduling, forecasting and shipment tracking.
- **Quality** — inspection templates and execution, nonconformances, quality
  holds, corrective actions, release readiness gates and evidence.
- **Inventory & equipment** — lot/stock traceability, reservations, issue and
  movement records, equipment availability, calibration and workcells.
- **Commercial & finance** — clinics and dentists, price lists, commercial
  contracts, procurement, invoices, payments and reconciliation.
- **Organization & governance** — members and roles, branches, org structure,
  audit records, governance controls, imports and reports.
- **Knowledge & automation** — AI copilot, knowledge assistant, workflow builder
  and the in-app academy.
- **Collaboration** — clinic portal, approvals, notifications, shared calendar
  and a four-language interface.
- **Platform** — multi-tenant organizations, licensing, a configurable delivery
  pipeline and a Windows installer/deployment path.

## Stack

| Layer | Technology |
|---|---|
| Backend | C# / ASP.NET Core (net10), EF Core, SQL Server, clean architecture, modular monolith |
| Frontend | React 19, Vite 7, TypeScript, Tailwind 4, React Router, Three.js |
| Locales | Persian (`fa`), English (`en`), Arabic (`ar`), German (`de`) — RTL for fa/ar |
| Tests | xUnit unit / architecture / integration tests, Vitest, Playwright E2E |
| Packaging | Windows installer (Inno Setup) under `deploy/windows/` |

## Getting started

Requirements: Windows, .NET SDK `10.0.4xx` (pinned by `global.json`), Node
`^20.19.0` or `>=22.12.0`, SQL Server 2019+ on `localhost` with Windows
authentication, and `sqlcmd` on `PATH`.

```powershell
# 1. Diagnose the machine (read-only)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1

# 2. Create the dev DB/config only if missing; never overwrites
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1

# 3. API (terminal 1)
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj

# 4. Web app (terminal 2)
cd frontend
npm.cmd install
npm.cmd run dev
```

Open <http://127.0.0.1:5173>. The API listens on <http://127.0.0.1:5199>;
`/health/live`, `/health/ready` and `/api/v1/info` are the probes.

Use `npm.cmd` rather than bare `npm` on machines where PowerShell resolves the
`npm.ps1` shim under a restricted execution policy.

## Validation

From `frontend/`:

```powershell
npm.cmd run verify      # encoding + i18n/permissions + typecheck + unit tests + build
npm.cmd run build
```

From the repository root:

```powershell
dotnet build DentalLab.slnx
dotnet test DentalLab.slnx --no-build
```

Integration tests require SQL Server and a test database. Playwright is
fail-closed: it requires an isolated `E2E_DB_NAME` matching
`^DentalLabOs_Test_E2E(_|$)`, a Development API and a browser.

## Repository map

```text
src/DentalLab.Domain/          domain model and invariants
src/DentalLab.Application/     use cases, ports, policies
src/DentalLab.Infrastructure/  EF Core, stores, delivery, background workers
src/DentalLab.Api/             ASP.NET Core host and HTTP endpoints
tests/                         unit, architecture, and integration tests
frontend/                      React/Vite application and Playwright suites
marketing/                     marketing site
scripts/                       setup, doctor, E2E, and validation scripts
deploy/windows/                publish / install / release scripts and installer
release/                       release notes and manifests
tools/                         local tooling
```

## Configuration and secrets

Committed `appsettings.json` holds safe defaults only. Local development uses
the git-ignored `src/DentalLab.Api/appsettings.Development.json`, copied from
`appsettings.Development.example.json`. The example contains public
`__DEV_ONLY_REPLACE_ME__` sentinels, not secrets.

- Never commit signing keys, OTP peppers, SMTP passwords, webhook secrets or
  credential-bearing connection strings.
- Production supplies `Jwt__SigningKey`, `Otp__NationalCodePepper` and provider
  secrets from a secret store or environment variables.
- Never reuse local development sentinels outside a developer machine.

## Notes

- `global.json` requests SDK `10.0.402` with `rollForward: latestFeature`; an
  installed 10.0.4xx SDK satisfies it. Do not change the pin to mask a missing
  SDK.
- The API validates security-sensitive options at startup and refuses to run
  with missing or weak values. That is intentional; the doctor explains the
  missing key without printing its value.
- `DentalLabOs_Dev` may contain local accounts and data. Setup scripts never
  drop, reset or migrate it without an explicit flag.

---

## Documentation archive

Every previously separate markdown file (2,154 files, about 8.2 MB) is
preserved verbatim in [`DOCS-ARCHIVE.txt`](DOCS-ARCHIVE.txt), organised by its
original repository path. That plain-text archive is the single consolidated
document for historical engineering notes, audits, batch reports, release
evidence and legacy guides; this `README.md` is the single markdown document
in the repository.

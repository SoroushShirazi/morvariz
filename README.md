# Morvariz

Morvariz is an enterprise dental-laboratory operating system: one auditable
case record from prescription intake to delivery, with production, quality,
files, finance, inventory, equipment, and clinic collaboration attached to it.

> **Status:** active development. This repository is not a production-ready
> release, and no uptime, customer, certification, or performance claim is made
> here. See `docs/engineering/BASELINE.md` for measured facts.

## Stack

- **Backend:** C# / ASP.NET Core (net10), EF Core, SQL Server, clean
  architecture, modular monolith.
- **Frontend:** React 19, Vite 7, TypeScript, Tailwind 4, React Router 7.
- **Locales:** Persian (`fa`), English (`en`), Arabic (`ar`), German (`de`).
  Persian and Arabic are RTL.
- **Tests:** xUnit unit/architecture/integration tests, Playwright E2E.

## New developer: start here

Requirements: Windows, .NET SDK 10.0.4xx (pinned by `global.json`), Node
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

Open <http://127.0.0.1:5173>. The API listens on
<http://127.0.0.1:5199>; `/health/live`, `/health/ready`, and `/api/v1/info`
are the probes.

Use `npm.cmd`, not bare `npm`, on machines where PowerShell resolves the
`npm.ps1` shim under a `Restricted` execution policy.

The full 10-minute path, the exact register -> dev-inbox confirmation -> login
-> create-organization journey, and the safe migration flags are in
[`docs/engineering/local-setup.md`](docs/engineering/local-setup.md).

## Documentation

| Document | What it covers |
|---|---|
| [`docs/engineering/local-setup.md`](docs/engineering/local-setup.md) | Clone to running app, first-run account journey, E2E setup |
| [`docs/engineering/environment-variables.md`](docs/engineering/environment-variables.md) | Every configuration section, required/optional keys, dev values, production guidance, secret rules |
| [`docs/engineering/troubleshooting.md`](docs/engineering/troubleshooting.md) | Real local failures: options validation, SDK pin, DLL locks, SQL, E2E guard, Playwright/Chrome, npm execution policy, ports, migrations |
| [`docs/engineering/BASELINE.md`](docs/engineering/BASELINE.md) | Measured engineering baseline, environment, known findings |
| [`docs/operations/local-setup.md`](docs/operations/local-setup.md) | Desktop installer / one-click local run, test databases, legacy backend notes |
| [`docs/architecture/architecture-decisions/index.md`](docs/architecture/architecture-decisions/index.md) | Architecture decision records |
| [`AGENTS.md`](AGENTS.md) | Repository working rules, UI rules, validation gates |
| [`frontend/README.md`](frontend/README.md) | Frontend-specific run and gate notes |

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
docs/                          engineering, architecture, operations, product docs
```

## Validation

Run the gates that match the surface you changed. From `frontend/`:

```powershell
npm.cmd run verify
npm.cmd run build
npx.cmd playwright test e2e/landing.spec.ts --project=desktop-1280
```

From the repository root:

```powershell
dotnet build DentalLab.slnx
dotnet test DentalLab.slnx --no-build
```

Integration tests need SQL Server and a Test database; see
`docs/operations/local-setup.md`. Playwright is fail-closed: it requires
`E2E_DB_NAME` matching `^DentalLabOs_Test_E2E(_|$)`, a Development API, and
system Chrome. See `docs/engineering/troubleshooting.md` before disabling
anything.

## Configuration and secrets

Committed `appsettings.json` holds safe defaults only. Local development uses
the git-ignored `src/DentalLab.Api/appsettings.Development.json`, copied from
`appsettings.Development.example.json`. The example contains public
`__DEV_ONLY_REPLACE_ME__` sentinels, not secrets.

- Never commit signing keys, OTP peppers, SMTP passwords, webhook secrets, or
  credential-bearing connection strings.
- Production supplies `Jwt__SigningKey`, `Otp__NationalCodePepper`, and provider
  secrets from a secret store or environment variables.
- Never reuse local development sentinels outside a developer machine.

Key reference: [`docs/engineering/environment-variables.md`](docs/engineering/environment-variables.md).

## Notes

- `global.json` requests SDK `10.0.402` with `rollForward: latestFeature`; an
  installed 10.0.4xx SDK satisfies it. Do not change the pin to mask a missing
  SDK.
- The API validates security-sensitive options at startup and refuses to run
  with missing or weak values. That is intentional; the doctor explains the
  missing key without printing its value.
- `DentalLabOs_Dev` may contain local accounts and data. Setup scripts never
  drop, reset, or migrate it without an explicit flag.

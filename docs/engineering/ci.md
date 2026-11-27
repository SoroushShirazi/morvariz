# CI/CD and automated quality gates

Status: **pipeline definitions added; GitHub-hosted execution is not yet verified**
(see [Execution status](#execution-status)). This document describes what runs,
when, how to reproduce it locally, and what is deliberately not covered.

## Workflows

| File | Trigger | Purpose |
|---|---|---|
| `.github/workflows/ci.yml` | `pull_request` to `main`, `push` to `main` | Required build, test, frontend and security gates |
| `.github/workflows/nightly.yml` | Daily `02:00 UTC`, manual `workflow_dispatch` | Full integration suite and Playwright E2E |
| `.github/actions/trx-summary/action.yml` | Called by both workflows | TRX totals in the job summary and failure annotations |

Both workflows use `permissions: contents: read`. Neither uses
`pull_request_target`, repository secrets, or deployment credentials. PR runs
from forks therefore behave exactly like PR runs from branches.

`ci.yml` cancels superseded runs on the same ref:

```yaml
concurrency:
  group: ci-${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true
```

## PR / main pipeline (`ci.yml`)

| Job | Runner | Gate | Key commands |
|---|---|---|---|
| `backend` | `ubuntu-latest` | Yes | `dotnet restore`, `dotnet build -c Release`, unit tests, architecture tests |
| `integration` | `ubuntu-latest` + SQL Server 2022 service | Yes | `dotnet test` for `DentalLab.IntegrationTests` against a dedicated per-run database |
| `frontend` | `ubuntu-latest` | Yes | `npm ci`, `npm run verify`, `npm run test:unit`, `npm run build` |
| `security` | `ubuntu-latest` | Yes | NuGet vulnerable-package JSON scan, `npm audit --audit-level=high` |
| `format` | `ubuntu-latest` | **No - informational** | `dotnet format --verify-no-changes` |
| `gate` | `ubuntu-latest` | Yes | Fails unless `backend`, `integration`, `frontend` and `security` all succeeded |

`gate` exists so branch protection can require one stable check name instead of
four. It uses `if: always()` and inspects each dependency's result, so a failed
or cancelled job can never be reported as a green gate.

Analyzers are not a separate command: `Directory.Build.props` sets
`AnalysisLevel=latest`, `Nullable=enable`, `NuGetAudit=true`, and the Release
build runs them. The baseline has **196 compiler/analyzer warnings and 0
errors**. Warnings are therefore not treated as errors yet (see
[Not covered yet](#not-covered-yet)).

### Database isolation for integration tests

The job starts a throwaway SQL Server 2022 container and sets:

```
DentalLab_TestConnection =
  Server=127.0.0.1,1433;
  Database=DentalLabOs_Test_CI_<run_id>_<run_attempt>;
  User Id=sa;
  Password=<ephemeral CI-only password>;
  Encrypt=True; TrustServerCertificate=True;
```

The xUnit harness creates the database if missing, sets compatibility level 150,
applies EF migrations, and resets business schemas between classes. The database
name is scoped to the workflow run, and the service container is destroyed with
the job. The job also refuses to run unless the name starts with
`DentalLabOs_Test_CI_`.

The password in the workflow is a throwaway credential for an ephemeral,
job-local container. It is **not** a secret and must not be reused anywhere.

## Nightly (`nightly.yml`)

| Job | Runner | Purpose |
|---|---|---|
| `integration` | `ubuntu-latest` + SQL Server 2022 service | Full integration suite against `DentalLabOs_Test_Nightly_<run_id>_<attempt>` |
| `e2e` | `windows-latest` + SQL Server LocalDB | Playwright against an isolated E2E database |
| `gate` | `ubuntu-latest` | Fails if either nightly job failed |

The E2E job uses the repository's existing fail-closed guard
(`frontend/scripts/e2e-db-guard.mjs`). It creates a per-run database named
`DentalLabOs_Test_E2E_ci_<run_id>_<attempt>`, starts LocalDB, applies migrations,
starts the API on `127.0.0.1:5299` and Vite on `127.0.0.1:5290`, then runs
`scripts/run-e2e.ps1` (which invokes Playwright with the guard as
`globalSetup`).

The guard checks both the declared name and the database the API process is
actually connected to. The name convention enforced by the checked-in code is:

```
^DentalLabOs_Test_E2E(_|$)        (case-insensitive)
```

The transformation brief mentioned `^Morvariz_Test_E2E(_|$)`. The checked-in
guard, helpers, setup scripts and Playwright config all still use
`DentalLabOs_Test_E2E`; a workflow that declared a `Morvariz_...` name would be
refused before any test ran. The workflows follow the enforced code, not the
brief. Renaming the convention requires changing those files (outside this
workstream) and then updating the workflow name expression.

LocalDB is used because the guard's read-only observation invokes
`sqlcmd -E` (Windows integrated authentication); a Linux SQL container cannot
satisfy that path without changing the guard. The `windows-latest` image
(Windows Server 2025 at the time of writing) installs the Visual Studio SQL
LocalDB runtime and SQL command-line utilities; this was confirmed from the
public runner image manifest, not from a workflow execution.

## `dotnet format --verify-no-changes` decision

**The repository does not pass this check.** Measured before adding the
workflow:

```
dotnet format DentalLab.slnx --verify-no-changes --no-restore
```

exits non-zero with pre-existing findings, for example:

```
src/DentalLab.Api/Cases/Validators.cs(70,80): error WHITESPACE: Fix whitespace formatting. Insert '\n'.
src/DentalLab.Api/Endpoints/AuthEndpoints.cs(207,50): error WHITESPACE: Fix whitespace formatting. Delete 16 characters.
src/DentalLab.Application/AI/CopilotContracts.cs(55,32): error WHITESPACE: Fix whitespace formatting. Replace 6 characters with '\n    '.
```

There are hundreds of findings across all layers, so making it blocking would
fail every PR on day one for formatting that predates CI. The chosen option is
the honest one:

- `dotnet format` runs in a **separate job with `continue-on-error: true`**.
- It uploads a log artifact and writes the exit code and finding count to the
  job summary.
- It is **not** in `gate` and is not a required check.
- Once the tree is formatted in a dedicated change, remove
  `continue-on-error`, add the job to `gate`, and make it required.

A changed-files-only variant was rejected for now: it would still fail any PR
that touches one of the hundreds of unformatted regions, while implying the
rest of the tree is clean.

## Caching

| Ecosystem | Mechanism | Key source |
|---|---|---|
| NuGet | `actions/cache` on `~/.nuget/packages` | `global.json`, `Directory.Packages.props`, `**/*.csproj` |
| npm | `actions/setup-node` cache | `frontend/package-lock.json` |

The repository has **no `packages.lock.json`**, so NuGet cannot be keyed on a
lockfile today. The central package manifest plus project files are the
dependency lock surface and are the closest correct key. Adding NuGet lock
files (and `dotnet restore --locked-mode`) is a follow-up, not something this
workstream can silently invent.

## Reproduce locally

Prerequisites: .NET SDK 10, Node.js 24, npm, and (for the full run) SQL Server
on `localhost` with Windows authentication. Docker is not required locally.

```powershell
# Fast feedback: backend Release build + unit + architecture only
powershell -ExecutionPolicy Bypass -File scripts/ci-local.ps1 -FastOnly

# Full CI order: backend, integration, frontend, security, informational format
powershell -ExecutionPolicy Bypass -File scripts/ci-local.ps1

# Skip the long integration suite but keep everything else
powershell -ExecutionPolicy Bypass -File scripts/ci-local.ps1 -SkipIntegration

# Existing node_modules, no reinstall
powershell -ExecutionPolicy Bypass -File scripts/ci-local.ps1 -SkipInstall
```

The script fails fast on the first non-zero exit, writes TRX files under
`artifacts/test-results/`, writes the NuGet report under `artifacts/security/`,
and writes the format log under `artifacts/format/`. Integration runs use a new
`DentalLabOs_Test_CI_Local_<timestamp>_<pid>` database unless
`DentalLab_TestConnection` is already set. It never targets `DentalLabOs_Dev` or
the shared `DentalLabOs_Test` database by default.

The format check is the same informational check as CI: a non-zero exit is
printed but does not fail the local run.

To reproduce individual jobs:

```powershell
dotnet restore DentalLab.slnx
dotnet build DentalLab.slnx -c Release --no-restore
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj -c Release --no-build --no-restore
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj -c Release --no-build --no-restore

cd frontend
npm ci
npm run verify
npm run test:unit
npm run build
npm audit --audit-level=high
```

Integration tests need a SQL Server connection in `DentalLab_TestConnection`.
Local runs use Windows authentication:

```powershell
$env:DentalLab_TestConnection = 'Server=localhost;Database=DentalLabOs_Test_CI_Local;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj -c Release
```

## Required secrets

**None for PR builds, main builds or nightly runs.**

- No `secrets.*` references exist in either workflow.
- The SQL Server container password is an ephemeral, job-local credential
  written literally in the workflow because fork PRs do not receive secrets.
- The E2E JWT signing key and OTP pepper are the same dev-only, non-production
  values already used by `scripts/start-e2e-stack.ps1`; they only exist inside
  the disposable E2E API process.
- No publishing, package, deployment, or signing step exists, so no registry or
  cloud credentials are needed.

If a future job needs a real secret, add it as an environment-scoped secret and
document it here; do not add repository-wide secrets to PR workflows.

## Artifacts

| Artifact | Produced by | Retention |
|---|---|---|
| `backend-test-results` (TRX) | `ci.yml` backend | 14 days |
| `integration-test-results` (TRX) | `ci.yml` integration | 14 days |
| `nuget-vulnerability-report` (JSON) | `ci.yml` security | 14 days |
| `dotnet-format-log` | `ci.yml` format | 14 days |
| `frontend-playwright-report` | `ci.yml` frontend (only if a report exists) | 14 days |
| `nightly-integration-test-results` (TRX) | `nightly.yml` integration | 14 days |
| `playwright-nightly-<run_id>` (HTML report, traces, API/Vite logs) | `nightly.yml` e2e | 14 days |

Uploads use `if: always()` where they carry failure evidence, so a failed test
still produces diagnostics.

## Recommended branch protection

Require these checks on `main`:

- `CI required checks` (the aggregate gate)
- optionally `Backend build, analyzers, unit and architecture`,
  `Backend integration (SQL Server 2022)`, `Frontend verify, build and vitest`,
  and `Security scan (NuGet and npm)` for per-job visibility

Do **not** require the informational `dotnet format check` job. Nightly is
scheduled and should not block PR merges.

## Not covered yet

Explicit gaps in this workstream:

1. **GitHub-hosted execution is unverified.** Actions cannot run on this
   workstation; the YAML is parsed and locally reproducible gates were run, but
   no GitHub runner has executed these workflows.
2. **Integration tests on Linux are unverified.** The suite has never been
   executed in this baseline, and Linux/SQL-container compatibility (paths,
   native PDF/Skia assets, SQL features) is an assumption until the first run.
3. **Playwright E2E is unverified in CI.** LocalDB availability, Chrome channel
   behavior, the DB guard's `sqlcmd` observation, and the Windows runner's
   process model are all first-run risks.
4. **Formatting is not gated** (see above).
5. **Warnings are not errors.** 196 pre-existing warnings; no new-warning
   ratchet, no `TreatWarningsAsErrors`.
6. **No code coverage threshold.** TRX results are published, but no
   cobertura/coverlet collection or minimum coverage gate exists.
7. **No SAST/CodeQL, dependency review, secret scanning, container scanning,
   SBOM, license policy, or signed artifacts.**
8. **No deployment/release job.** This pipeline builds and tests only.
9. **No NuGet lock files / `--locked-mode`.** Transitive drift is possible even
   though central package versions are pinned.
10. **No mobile-native or macOS jobs.**
11. **No migration drift/database-diff gate.** Integration tests apply
    migrations but do not compare the model snapshot to migrations.
12. **No performance/load gate.** `PerfBaseline73Tests` is part of the
    integration assembly, not a separate budgeted stage.
13. **No flaky-test quarantine or retry policy.** A flaky test fails the job.
14. **No docs freshness/link check.**
15. **Playwright runs only on a schedule/dispatch**, never on PRs; PRs can merge
    UI changes that E2E would catch up to 24 hours later.
16. **Accessibility is covered only indirectly** by the nightly Playwright
    specs; there is no separate axe gate on PRs.
17. **The `E2E_DB_NAME` prefix is `DentalLabOs_Test_E2E`, not the
    `Morvariz_Test_E2E` named in the transformation brief.** This must be
    reconciled in the guard before the product rename is reflected in CI.

## Execution status

The following was done in this workstream and can be reproduced:

- Both workflow files were parsed with `js-yaml`; all job names and triggers
  were listed from the parsed documents.
- `scripts/ci-local.ps1 -FastOnly` was executed locally against the checked-in
  tree; its output is recorded in the change summary.
- `dotnet format --verify-no-changes` was executed and failed; the measured
  decision above is based on that run.

Not done, and therefore **BLOCKED**:

- GitHub Actions execution of `ci.yml` and `nightly.yml` (no runner in this
  environment).
- Any claim that the SQL Server service container, LocalDB E2E stack, or
  Playwright suite passes in CI.

# Morvariz — Verified Engineering Baseline

> Phase 0 deliverable for the enterprise transformation.
> Baseline commit: `af05433` (branch `enterprise/platform-hardening`).
> Everything below was measured in this repository, not copied from earlier reports.

## 1. Environment

| Item | Value |
|---|---|
| OS | Windows (local workstation), SQL Server 2019 on `localhost`, Windows auth |
| .NET SDK | 10.0.404 (pinned by `global.json` → 10.0.402, rollForward latestFeature) |
| Node / npm | Node 24.19.0, npm 12.x (lockfile: `frontend/package-lock.json`) |
| Solution | `DentalLab.slnx` (7 projects) |
| Dev database (untouched) | `DentalLabOs_Dev` |
| Transformation databases | `Morvariz_Platform_Dev`, `Morvariz_Platform_Test` |
| Branch | `enterprise/platform-hardening` (from `main`) |

Local secrets are supplied only through the git-ignored
`src/DentalLab.Api/appsettings.Development.json`. The shared dev database is not
used by this workstream.

## 2. Measured composition

| Layer | Files | Lines | Notes |
|---|---:|---:|---|
| `DentalLab.Domain` | 78 | 6,699 | 32 modules, 432 public types |
| `DentalLab.Application` | 311 | 64,403 | 175 services/engines/policies, 191 ports |
| `DentalLab.Infrastructure` | 349 | 513,061 | 250 files under `Persistence` (migrations + snapshot) |
| `DentalLab.Api` | 120 | 16,541 | 70 endpoint files |
| Unit tests | 41 | 4,229 | 627 executed test cases |
| Architecture tests | 2 | 183 | 10 executed test cases |
| Integration tests | 157 | 40,251 | 888 test attributes; **not executed in this baseline** |
| Frontend `src` | 195 | 126,772 | 99 routes, 91 pages |
| Frontend `e2e` | 133 | 22,459 | 131 Playwright specs |
| Docs | 1,968 md | 56,375 | no freshness gate |

Surface: **928 HTTP endpoints** in 120 groups, **969** `RequireAuthorization`
declarations, 148 permission scopes in the catalog (109 referenced by endpoints),
**231 SQL tables** across 29 schemas, **100** applied migrations, 199 `DbSet`s.

## 3. Executed verification (real results)

| Check | Status | Evidence |
|---|---|---|
| `dotnet build DentalLab.slnx` | **PASS** | 0 errors, 196 warnings |
| Unit tests | **PASS** | `Failed: 0, Passed: 627, Total: 627` |
| Architecture tests | **PASS** | `Failed: 0, Passed: 10, Total: 10` |
| Integration tests | **NOT RUN** | requires isolated database + long runtime; owned by the reliability workstream |
| `npm run verify` | **PASS** | encoding 3,588 files, i18n 4,961 keys × 4 locales, 140 permission labels × 4, typecheck clean |
| Playwright | **BLOCKED** | needs a dedicated E2E database guard run (`E2E_DB_NAME`) and a running API/vite pair |
| API boot on `Morvariz_Platform_Dev` | **PASS** | `/health/live` 200, `/health/ready` 200, `/api/v1/info` 200 |

## 4. Confirmed findings

### P0

| # | Finding | Evidence |
|---|---|---|
| P0-1 | No CI/CD pipeline exists; every quality gate is manual | `.github/` does not exist |
| P0-2 | No applied transport-security posture: no HSTS, no HTTPS redirection, no forwarded-header trust, no CORS policy | `Program.cs` contains only `UseExceptionHandler`, `UseStaticFiles`, `UseRouting`, `UseRateLimiter`, `UseAuthentication`, `UseAuthorization` |

### P1

| # | Finding | Evidence |
|---|---|---|
| P1-1 | Product identity is inconsistent: JWT issuer `dentallab`, log path `logs/dentallab-.log`, Windows service `DentalLabOs`, `/api/v1/info` reports `DentalLab.Api`, SMTP `DisplayName` is `Morvariz` | `appsettings.json`, `Program.cs:47`, live `/api/v1/info` |
| P1-2 | Domain layer is thin relative to Application (6.7k vs 64k lines); readiness/pricing/inspection rules live in application services | file/line measurements |
| P1-3 | API cannot start without local secrets (`Jwt:SigningKey`, `Otp:NationalCodePepper`); `ValidateOnStart` fails closed with a raw exception | reproduced: `Hosting failed to start` |
| P1-4 | 196 build warnings; 2 are actionable nullable warnings in `BrandingService.cs:510,513` | build output |
| P1-5 | Background processing (`Outbox`, `JobRunner`, webhooks, monitors) has no executed reliability evidence in this baseline | not yet measured |
| P1-6 | No backup/restore verification procedure has been executed; `deploy/windows/Backup-Database.ps1` exists unverified | not yet measured |

### P2

| # | Finding | Evidence |
|---|---|---|
| P2-1 | Architecture tests cover 2 files / 10 cases; module-boundary rules are not exhaustively enforced | test project listing |
| P2-2 | No demo/seed dataset; a fresh database shows only empty states | `sys.partitions` row counts on a fresh migrated DB |
| P2-3 | Documentation volume (1,968 files) without ownership or freshness validation; README was stale | README inspection |
| P2-4 | Migration snapshot is ~546 KB; migration governance is undocumented | file size |
| P2-5 | No OpenAPI contract test; contract drift is undetected | endpoint inventory |
| P2-6 | No load/performance baseline for any workflow | no perf scripts |

## 5. Constraints honoured by this workstream

1. `DentalLabOs_Dev` is never written to, reset, or migrated by transformation work.
2. No migration history is rewritten; all schema work is additive.
3. No endpoint, page, permission or module is removed.
4. No mock production integrations, no empty implementations, no tests that only assert `true`.
5. Every claim in a phase report is either an executed command result or explicitly marked NOT RUN / BLOCKED.

## 6. Execution sequence

| Phase | Focus | Workstreams |
|---|---|---|
| 1 | Critical risk reduction | CI, transport security, authorization matrix, tenant isolation, architecture tests, onboarding |
| 2 | Reliability & operations | outbox, jobs, webhooks, monitors, indexes, query audit |
| 3 | Data & security depth | audit trail, domain invariants (cases/inventory/finance), entitlements, upload security |
| 4 | Platform governance | feature flags, observability/SLO, API contracts, backup/DR, supply chain, migration standards |
| 5 | Frontend & capacity | accessibility, i18n/RTL, E2E permissions, demo seed, load tests, final verification |

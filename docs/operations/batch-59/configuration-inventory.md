# Batch 59 Phase 1 — Configuration & Deployment Inventory (Read-Only Discovery)

All facts verified from source in-batch (no changes made). Paths are repository-relative.

## 1. Solution & projects (`DentalLab.slnx`)

4 production: `Api`, `Application`, `Domain`, `Infrastructure`. 3 test: `UnitTests`, `IntegrationTests`, `ArchitectureTests`. Drill harness `tests/DentalLab.DrillTests/` intentionally OUTSIDE the solution (drill-only, never runs in suites).

## 2. API configuration (`src/DentalLab.Api/appsettings.json`, 66 lines)

Sections: `ConnectionStrings:Default` (LocalDB/dev default — MUST be overridden per environment; file itself is dev-oriented), `FileStorage` (RootPath `filestore`, 200MB cap, 8-type allowlist), `Outbox`/`Jobs` (poll 5s, batch 50, attempts 10, delay 15m), `Health` (overdue 30m, max 100), `Jwt` (issuer/audience fixed; **SigningKey empty** — must come from user-secrets/env, `ValidateOnStart` fails fast), `Membership` (invite TTL 7d), `Otp` (6-digit/5-min/5-attempts/60s cooldown, purposes login+link, pepper empty — env-only), `Serilog` (Console + rolling file `logs/dentallab-.log`, 14-day retention), `AllowedHosts: *`.

## 3. Secrets handling (verified, no values recorded)

Jwt signing key + OTP pepper: empty in source, `[Required]`/`[MinLength]`, `ValidateOnStart` fail-fast at boot (observed live during Batch 58 smoke runs). Delivery: user-secrets (dev) / environment variables (hosted). No committed secrets (Batch 49 secret scan clean; unchanged since — no new secret-typed settings added by UX/frontend work).

## 4. EF migrations & DB init

38 migrations M03→M43 + snapshot, compat 150, `__EFMigrationsHistory` 54 rows on Test (16 orphan rows M44–M59 from a removed chain — pre-existing, documented, harmless: unmapped tables). Startup: `--migrate` flag applies pending migrations then exits (`Program.cs:310-315`); normal boot does NOT migrate. Test harness migrates isolated Test DB only.

## 5. Static assets & uploads

Frontend: Vite build → `dist/` (served by installer bundle, not the API in dev; API has no SPA hosting — dev proxy `127.0.0.1:5199` per local-setup). Uploads stream to `IFileStore` rooted at configured dir; Kestrel `MaxRequestBodySize` = cap + 1MB (`Program.cs:199-202`); multipart/form limits aligned. Health: `/health/live` (self), `/health/ready` (SQL + filestore + outbox-lag) — both anonymous by design.

## 6. Logging / monitoring

Serilog (Console + rolling file, `{CorrelationId}` in template); `CorrelationIdMiddleware` accepts client GUID or mints; no OTLP/Prometheus exporter (console exporter dev-only per prior audits — operator decision required for staging monitoring). Diagnostics counters exist (`outbox.dispatched/deadlettered`, `jobs.executed/failed/deadlettered`).

## 7. Background workers

`OutboxRelay` + `JobRunner` as `AddHostedService` singletons (`DependencyInjection.cs:274-275`); per-batch scopes; cancellation-aware (`stoppingToken`); poll 5s/batch 50 from options. No scheduler beyond the two loops.

## 8. Existing scripts (`deploy/windows/`, 7 files) + runbooks (`docs/operations/backup-restore.md`, `local-setup.md`)

`Publish.ps1` (Release win-x64 self-contained + `npm ci` frontend build + SHA-256 manifest), `Install.ps1` (per-install RNG JWT key, ACL lock, `--migrate`, service registration, `/health/ready` poll), `Verify-Installation.ps1` (manifest SHA-256, zero missing/changed/extra), `Backup-Database.ps1` + `Restore-Verify.ps1` (Batch 58-executed, exit codes verified), `Uninstall.ps1` (preserves DB + data), `Write-VersionManifest.ps1`. No default credentials; test DB names appear only in example comments. No production secrets, no dev URLs as defaults (loopback/test names are params/examples).

## 9. Gaps relevant to staging (design inputs, not defects)

No staging host provisioned (EXTERNAL); no OTLP/monitoring stack (operator decision); backup scheduler absent (manual scripts only); TLS terminates at reverse proxy by design (no HSTS/forwarded-headers in app — proxy must preserve host/scheme); `AllowedHosts:*` (Kestrel host filter, not auth boundary — review at staging).

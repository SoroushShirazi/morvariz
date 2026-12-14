# Staging Architecture (Design for Future Rehearsal — Nothing Provisioned)

Status of this document: PROPOSED design grounded in Phase 1 verified facts. No host exists, no staging DB exists, nothing was provisioned, migrated, or connected in this phase.

## A. Architecture overview (as-built responsibilities reused unchanged)

- **API** (`DentalLab.Api`, Kestrel, self-contained win-x64 publish per `Publish.ps1`): serves `/api/*`, `/health/*`, static frontend bundle if deployed alongside (installer copies `dist/` next to the API; no SPA fallback in code — `MapFallback` serves `index.html` for non-API paths only where configured; verify at rehearsal).
- **Frontend**: static files built by `npm ci` + `vite build`; no server-side rendering; talks to API base URL baked at build time (`VITE_API_URL`, default same-origin in dev via proxy `127.0.0.1:5199`).
- **Database**: SQL Server 2019, compat 150, EF Core 10.0.13; migrations M03→M43 applied ONLY via explicit `--migrate` run (`Program.cs:308-315`), which exits without starting the host. No auto-migration on boot (verified — absence of `Database.Migrate/EnsureCreated` outside the migrator path).
- **Assets**: `IFileStore` rooted at configured `FileStorage:RootPath` (default relative `filestore/`; MUST be overridden per environment to an absolute scratch/staging dir). 200 MB cap + 8-type allowlist + streaming writes.
- **Workers**: `OutboxRelay` + `JobRunner` in-process hosted services (poll 5s/batch 50); no external broker; cancellation-aware shutdown.
- **Logging/health**: Serilog console + rolling file; correlation IDs; `/health/live` (self) + `/health/ready` (SQL + filestore + outbox-lag) — anonymous by design, suitable for load-balancer/rehearsal probes.
- **External dependencies**: NONE required at runtime (no providers, webhooks, OTLP exporters, or external services in code). Staging therefore needs no third-party contracts — only a SQL Server instance reachable with Windows auth and a filesystem location.

## B. Initial staging topology (proposed, loopback-only scratch)

- EXISTING: dev machine `SAZMANYAR-DEV01` (SQL Server 2019 host), repo, Test harness, 2 scratch DBs from Batch 58 (retained pending approved cleanup — NOT to be reused as staging without explicit approval).
- PROPOSED (unprovisioned): single loopback host (same or separate machine TBD by operator) running: (1) API via `dotnet DentalLab.Api.dll` on an explicit loopback port (e.g., `http://127.0.0.1:52xx`, NO fixed port claimed in advance), (2) frontend `dist/` served by the same host or any static server, (3) a NEW isolated SQL database (name TBD at provisioning, e.g. `DentalLabOs_Staging_<RunId>` pattern — name assigned at creation, never Dev/Test/any Batch 58 name), (4) a NEW absolute filestore root outside the repo and outside any prior scratch dir.
- EXTERNAL APPROVAL REQUIRED: the physical/virtual host itself, SQL Server instance access for a staging login, backup-share location if backups are rehearsed, TLS certificate + reverse proxy if the rehearsal must cover HTTPS (app terminates plain HTTP by design; TLS is a proxy concern — no HSTS/forwarded-headers in app).
- UNVERIFIED ASSUMPTIONS (explicit): loopback rehearsal proves deployment mechanics, NOT production networking, NOT multi-instance behavior (single Kestrel instance only), NOT backup scheduling (manual scripts only), NOT monitoring beyond console/file logs.

## C. Security boundaries

- Environment isolation: staging DB + filestore names MUST differ from Dev/Test/Batch-58 names; verified by `sys.databases` listing + `SELECT DB_NAME()` inside the migrated context before ANY write (same guard discipline as Batch 58).
- Secrets: JWT signing key (≥32 chars) + OTP pepper via environment ONLY (never committed, never logged); `Install.ps1` RNG pattern (`RNGCryptoServiceProvider`, lines 111–118) is the reference for per-environment key generation; `appsettings.Production.json` written by installer, ACL-restricted.
- AuthN/Z: unchanged (JWT HttpOnly-refresh + CSRF, lockout, anti-enumeration); staging uses synthetic accounts only.
- Cookies/tokens: same-origin loopback; no cross-site concerns in the proposed topology; `SameSite`/`Secure` semantics re-verified at rehearsal (Secure requires HTTPS — loopback HTTP rehearsal documents the cookie as non-Secure explicitly).
- HTTPS/reverse proxy: app serves plain HTTP; any TLS terminates at proxy (documented assumption — proxy must preserve host/scheme; NO `ForwardedHeaders` middleware in app — recorded gap, not a silent default).
- CORS: none configured (fail-closed; same-origin only) — no change needed for loopback rehearsal.
- Security headers: `nosniff`, same-origin referrer, `SAMEORIGIN` framing, minimal permissions-policy, `no-store` on API (verified in Batch 49/57).
- Database access: Windows-integrated auth only (no SQL logins/passwords in repo or scripts); staging login needs only the target DB — never sysadmin, never Dev/Test access.
- Tenant isolation: unchanged code paths; staging holds exactly one synthetic org set — cross-tenant probes from the existing test suite remain the evidence (no new tenants invented).
- Admin access: operator runs scripts locally/over approved admin channel; no platform-admin capability exists (and none is introduced).
- Backup/restore access: per Batch 58 runbook; staging rehearsal MUST NOT touch the Batch 58 retained artifacts (separate names/dirs).

## D. Database and migration strategy (design; never executed here)

- Isolation: fresh database created by operator (`CREATE DATABASE`, compat checked 150), connection string injected via env `ConnectionStrings__Default` — verified by echo + `SELECT DB_NAME()` before any write.
- Review: `--migrate` applies the additive M03→M43 chain; no destructive migration exists in-repo; snapshot verified current through M43 (Batch 57). Migration review = `dotnet ef migrations script --idempotent` eyeball + history-row count expectation (38 rows on fresh DB — the exact Batch 58 observation).
- Dev-write prevention: explicit connection-string echo + `DB_NAME()` gate before `--migrate`; `--migrate` NEVER pointed at Dev/Test (their names are blocklisted in the rehearsal runbook).
- Compatibility: app requires current-model schema; old app builds against migrated schema unsupported — document, don't work around.
- Failed deployment: app rollback = redeploy previous artifact (stateless service + filestore untouched); DB rollback = restore from the pre-migration backup taken immediately before `--migrate` (mandatory step in the runbook — application rollback NEVER implies schema rollback).

## E. Deployment and rollback design (future sequence)

1. Pre-deployment verification: build 0 errors, unit/arch green, `tsc` + `vite build` green, target DB name verified unused. 2. Artifact validation: Release publish + `version-manifest.json` SHA-256 check (`Verify-Installation.ps1` pattern). 3. Config validation: required env keys present, no placeholders, secrets from env only. 4. DB compatibility: snapshot-vs-history check on a scratch copy first. 5. Deploy: copy artifact + frontend bundle + env config. 6. Health: `/health/live` then `/health/ready` poll. 7. Smoke: login → org read → case read → queue depths + one negative probe (adapted Batch 51 checklist, synthetic data only). 8. Rollback decision: app → previous artifact; DB → pre-migration backup restore (explicit, never automatic).

## F. Operations (as designed for rehearsal)

- Startup/shutdown: `dotnet DentalLab.Api.dll` foreground (rehearsal; service registration deferred to a real host decision); Ctrl-C/ SIGTERM drains hosted workers via `stoppingToken` (verified in code review — no explicit `ShutdownTimeout` configured, host defaults apply).
- Health checks: as above; no alerting wired (gap — operator watches console/file logs during rehearsal).
- Worker lifecycle: in-process; restart = process restart; in-flight jobs resume or dead-letter by design.
- Log collection: console + `logs/dentallab-.log` under CWD (set CWD deliberately; Batch 58 lost server logs to an unset CWD — runbook pins CWD explicitly).
- Monitoring gaps: no APM/metrics exporter, no dashboard — rehearsal uses log tail + health endpoints only (stated, not hidden).
- Backup scheduling gaps: none exists — rehearsal backups are manual script runs with recorded checksums.
- Incident investigation: correlation IDs + per-section error contracts; audit export for tenant-scoped trails.
- Ownership: ALL unassigned (operator, monitoring, backup, credentials, incident command) — the rehearsal can still run; production cannot.

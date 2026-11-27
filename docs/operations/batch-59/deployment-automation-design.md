# Deployment Automation Design (Future Pipeline — Designed, Not Built)

Status: DESIGN ONLY. No code, no scripts, no config, no infra created or modified in this phase. Existing scripts are reused as-is; gaps are named, not filled.

## A. Deployment lifecycle (17 stages; each lists input → output → success → failure → human-auth?)

1. Source/branch verification — in: repo path + expected HEAD (`bacb410` today). Out: recorded HEAD + detached state + `git status` snapshot. Success: matches release record. Fail: STOP (unknown source). Human: no.
2. Working-tree/artifact verification — in: status snapshot. Out: modified/untracked file list archived with the release record. Success: no unexpected files. Fail: STOP, investigate. Human: no.
3. Build/test validation — in: clean tree state. Out: `dotnet build` 0 errors, unit/arch green, `tsc --noEmit` + `vite build` green, targeted integration selection green. (Full suite only if `src/` changed since its last green run — Batch 57: 366/366.) Fail: STOP, fix, re-run. Human: no.
4. Artifact generation — in: validated tree. Out: `Publish.ps1` stage dir (`app/`, `frontend/`, `version-manifest.json` with git HEAD + per-file SHA-256). Success: exe + index.html present. Fail: STOP. Human: no.
5. Artifact integrity verification — in: stage + manifest. Out: `Verify-Installation.ps1` result (0 missing/changed/extra). Fail: STOP, rebuild. Human: no.
6. Configuration validation — in: env-provided values (connection string, JWT key ≥32 chars, OTP pepper ≥16, filestore root, URL). Out: checklist pass. Fail: STOP (fail-fast mirrors app `ValidateOnStart`). Human: no (values supplied by operator beforehand).
7. Secret availability validation — in: env source. Out: presence-only check (values never printed/logged). Fail: STOP. Human: no.
8. Environment identity verification — in: target host + DB name. Out: `hostname`, SQL `@@SERVERNAME`, candidate DB name recorded; must differ from Dev/Test/any retained scratch name. Fail: STOP. Human: no.
9. Database target verification — in: connection string. Out: `SELECT DB_NAME()`, compat level, `__EFMigrationsHistory` count + latest vs expected model version. Fail: STOP on any mismatch or on Dev/Test identity. Human: no (automated gate).
10. Migration review + compatibility — in: pending-migration script (`dotnet ef migrations script --idempotent`, eyeballed) + backup readiness. Out: approved migration list. Fail: STOP, redesign. Human: YES (operator approves the exact migration set).
11. Pre-deployment backup verification — in: target DB. Out: fresh `BACKUP ... WITH CHECKSUM` + `VERIFYONLY` + SHA, recorded. Fail: STOP — no migration without a verified backup. Human: YES (operator confirms artifact).
12. Deployment execution — in: verified artifact + config. Out: files in install dir, config written + ACL-locked, `--migrate` exit 0, service created/started, `/health/ready` 200 within deadline (existing `Install.ps1` flow). Fail: go to rollback decision. Human: YES (explicit deploy authorization per release).
13–14. Startup/health verification — in: running service. Out: `/health/live` + `/health/ready` Healthy, log scan for exceptions. Fail: rollback decision. Human: no (automatic checks; human decides rollback).
15. Smoke tests — in: healthy service. Out: login → org read → case read → queue depths + one negative probe (synthetic data only). Fail: rollback decision. Human: no.
16. Post-deployment verification — in: smoke pass. Out: audit export spot-check, version-manifest re-verify against install dir. Fail: rollback decision. Human: no.
17. Result recording — deployment record (see §F) archived; witness sign-off where required. Human: YES (sign-off).

## B. Artifact strategy

Built: `dotnet publish` Release win-x64 self-contained + `npm ci` + `vite build` (existing `Publish.ps1` — deterministic given lockfiles). Versioned: `version-manifest.json` (UTC time + git HEAD/short + config + per-file SHA-256/bytes; travels inside `stage/app/`). Identified: git HEAD + manifest hash set. Stored: stage dir (short-lived) → install dir (durable); no external artifact service invented. Verified: `Verify-Installation.ps1` (0/0/0 rule). Promoted: copy-verbatim between environments with per-environment config overlay (never rebuild for promotion — same bits, different env). Audited: manifest + install receipt + deployment record (below). Distinguished: source (git) vs build (stage) vs config (env files) vs secrets (env only) vs DB state (migrations + backup) vs uploaded assets (filestore copy, hashed).

## C. Deployment safety (fail-closed gates — deployment STOPS unless ALL verify)

Target environment known + database identity matches approved name + configuration complete + required secrets present (presence-only) + artifact identity matches manifest + migration set reviewed + backup verified fresh. No fallback to Dev/another database under any circumstance (explicit refusal, never silent substitution — same rule as `Restore-Verify.ps1` target guard). Missing `--migrate` approval blocks migration; missing backup blocks migration; missing health blocks sign-off.

## D. Repeatability and idempotency (verified against actual scripts)

Already repeatable: `Publish.ps1` (rebuilds stage from scratch — `Remove-Item` + recreate; safe to re-run), `Verify-Installation.ps1` (pure read), `Uninstall.ps1` (preserves DB + data dir; double-run safe), `Backup-Database.ps1` (timestamped unique names; explicit `-OutFile` required to overwrite), `Restore-Verify.ps1` (refuses existing names; `-Keep` explicit). NOT repeatable by design (correct, not defects): `Install.ps1` refuses reinstall-over (protects data — rerun requires uninstall first or the future upgrade procedure); `--migrate` is forward-only (no down path). Needs redesign before autonomous reruns: dry-run/preview mode for the whole pipeline (none exists — proposed: `--WhatIf` walkthrough printing planned actions without executing); pre-migration backup as a pipeline stage (currently manual per Batch 58 runbook); idempotent service-registration (currently fails if service exists — acceptable with explicit delete/reinstall flow, document don't automate blindly).

## E. Rollback (application vs database are different recoveries)

- Application artifact rollback: redeploy previous verified stage (manifest-pinned), restart service, re-run health + smoke. Safe and repeatable (stateless service; filestore untouched by deploy).
- Configuration rollback: restore previous env/config file from the deployment record (config is versioned per release in the record; secrets re-supplied, never stored).
- Database recovery: restore the pre-migration backup to the SAME database name (requires explicit authorization; service stopped first); then verify migrations count + app smoke. REJECTED alternative: `dotnet ef database update <previous>` as a routine path (down-migrations are not authored/reviewed in this repo; data-loss risk on down paths is unreviewed).
- Asset/file recovery: restore filestore copy taken with the same backup window (SHA-verified), never mix generations.
- Rollback MUST stop and require operator intervention when: backup missing/unverifiable, CHECKDB fails on restore, migration-facts mismatch, health never recovers, or any step targets an unexpected database. Rollback itself is audited like a deployment.

## F. Auditability (deployment record schema — proposed, to be written by the future pipeline)

`{ releaseId, sourceRevision (HEAD + dirty flag), artifactId (manifest hash + file count), environment, operator/actor, startedAt/endedAtUtc, stagesAttempted[{name, result, detail}], migrationIds[], backupRef{path, sha256, verifyOk}, verificationResults{health, smoke, negativeProbe}, failures[], recoveryActions[], witnessSignOff }`. No such record exists today (stated, not invented) — `install.json` receipt + manifest are the existing fragments this design extends.

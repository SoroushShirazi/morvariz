# Deployment Runbook (DRAFT — Proposed Only, Not Approved, Not Executed)

Status: DRAFT. Every step below is proposed; nothing here authorizes execution. Marked (DESIGNED) where the underlying script/behavior already exists and was verified read-only; (PROPOSED) where it is new design.

## Preconditions

- Release record opened (id, source HEAD, operator). (PROPOSED)
- Build green: `dotnet build` 0 errors, unit/arch green, `tsc` + `vite build` green, targeted integration selection green. (DESIGNED — same gates as CI today)
- Staging host + SQL instance provisioned and reachable. (EXTERNAL — missing; BLOCKS execution, not design)
- Secrets available in env (presence-checked, never printed). (DESIGNED pattern)

## Procedure

1. Verify identity: record HEAD + `git status`; assert no unexpected files. (DESIGNED)
2. Authorization: record the human release authorization (who approved this deployment, scope, date); no step past pre-deployment verification proceeds without it. A backup permit is not a migrate permit; a staging approval is not a production approval. (PROPOSED — required gate)
3. Build artifact: run `Publish.ps1` (existing). Verify exe + `index.html` assertions pass. (DESIGNED)
4. Verify artifact: `Verify-Installation.ps1` on stage → expect `VERIFY-OK`, 0/0/0. (DESIGNED)
5. Validate config: required keys present, no placeholders, secrets from env; conflicting sources fail validation (no silent precedence). (PROPOSED checklist)
6. Verify DB identity: `sys.databases` listing + `DB_NAME()` + compat + history count vs expected; refuse Dev/Test/unexpected names. (PROPOSED harness; Batch 58 scripts are the pattern)
7. Verify backup: fresh `BACKUP ... WITH CHECKSUM` + `VERIFYONLY` + SHA recorded (mandatory before any migration). (DESIGNED — Batch 58 executed)
8. Review migrations: eyeball idempotent script + count/latest expectation. Human approval recorded. (PROPOSED)
9. Deploy: copy artifact + frontend bundle + write env config (ACL-locked), per `Install.ps1` pattern. (DESIGNED)
10. Migrate: explicit `--migrate` run; exit code checked. (DESIGNED)
11. Start + health: service start, `/health/live` then `/health/ready` poll. Set the process working directory explicitly and capture logs to absolute paths (Batch 58 lost server logs to an unset CWD — never rely on inherited CWD for log locations). (DESIGNED)
12. Smoke: login → org read → case read → queue depths + one negative probe (synthetic data only). (DESIGNED pattern; Batch 51 checklist adapted)
13. Failure handling: any step fails → STOP, preserve logs, go to rollback decision (below). (DESIGNED)
14. Rollback decision: app → previous verified artifact; config → recorded prior values; DB → pre-migration backup restore (explicitly authorized); files → paired filestore copy. Rollback that touches data requires a second explicit approval. (DESIGNED rules; UNEXECUTED procedure)
15. Post-deployment audit: export runbook record + manifest + install receipt + health/smoke transcripts. (PROPOSED format; fragments exist today)
16. Evidence retention: keep all transcripts + checksums with the release record. (PROPOSED)

## Failure/rollback notes

- Never auto-retry a failed migration; never down-migrate routinely; never mix backup generations with filestore generations (pair them).
- Rollback stops and escalates on: missing/unverifiable backup, CHECKDB failure, migration-facts mismatch, health never green, unexpected database identity.

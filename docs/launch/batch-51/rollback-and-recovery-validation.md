# Rollback and Recovery Validation

Classification: VERIFIED (procedures reviewed) | UNSUPPORTED (executed drill) | ASSUMPTION (forward-fix compatibility)

- Application rollback/forward recovery: `Uninstall.ps1` (stop/delete service, preserve DB + data) + reinstall prior `version-manifest` build; forward-fix preferred (same-revision app/DB coupling — old builds against migrated DB unsupported). No rollback executed in-batch (no pilot host); procedure reviewed against scripts.
- Database recovery: `Backup-Database.ps1` + `Restore-Verify.ps1` (scratch-only, CHECKDB, migration compare). P1-01 drill unwitnessed — blocks production data; pilot-with-rebuildable-data may proceed with fresh DB + rebuild acceptance.
- Assets: `DataDir/files` included in backup set (operator step); version links live in SQL so restore is consistent if both captured together; orphan-key risk on partial restore documented.
- Workers: restart with app; in-flight items resume or dead-letter (acceptable, documented); outbox redelivers via `EventId` dedupe.
- Notifications: no system — nothing to recover.
- Credentials: env re-issue + refresh-family revoke + password-reset revocation path; rotation owner unassigned (DECISION REQUIRED).
- Provider disconnection: nothing live to disconnect.
- ASSUMPTION recorded honestly: forward-fix compatibility across adjacent revisions is assumed from the additive history, not proven by an upgrade drill — first real upgrade follows the staged procedure (backup → migrate → smoke) with restore on failure.

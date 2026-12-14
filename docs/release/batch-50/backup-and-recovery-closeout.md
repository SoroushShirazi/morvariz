# Backup and Disaster-Recovery Closeout

Classification: VERIFIED (scripts) | UNSUPPORTED (executed restore proof) | DECISION REQUIRED

Honest separation (a documented procedure is not proof of restore):

- Documented + scripted (VERIFIED present, reviewed, not executed against prod): `Backup-Database.ps1` (`BACKUP WITH CHECKSUM,COMPRESSION` → `VERIFYONLY`, prints path/bytes/SHA256) and `Restore-Verify.ps1` (refuses existing names, restores `WITH RECOVERY,MOVE` to instance paths, `DBCC CHECKDB`, compares migration count+latest+`ONLINE`, drops unless `-Keep`, never overwrites live). `Uninstall.ps1` preserves DB + data unconditionally.
- Configured automated backups: UNSUPPORTED — no scheduler/agent job in-repo; operator-owned.
- Verified backup artifact / successful isolated restore / DB+asset consistency proof: UNSUPPORTED — the drill was not executed in-batch (requires operator-owned scratch SQL instance + backup share; must never target Dev/prod). This is the sole infrastructure P1 in the blocker register: launch requires one witnessed `Restore-Verify` run on scratch infra before any production data exists.
- Scope covered by scripts: SQL data, file bytes (data dir preserved by uninstall; include `DataDir/files` in the same backup set — operator step), metadata/version links (inside SQL), audit (inside SQL), outbox/job rows (inside SQL; in-flight items resume or dead-letter after restore — acceptable, documented), config (install receipt + manifest, not secrets — keys rotate per install).
- No RPO/RTO invented (DECISION REQUIRED + EXTERNAL drill ownership).

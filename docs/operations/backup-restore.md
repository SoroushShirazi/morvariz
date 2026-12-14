# Backup & Restore — Morvariz (G48-509)

Status: procedure exists, drill verified 2026-10-22 (see TEST_EVIDENCE "509").
This document is the operator procedure. It covers SQL Server full backups of
the application database and isolated restore verification. Dev (`DentalLabOs_Dev`)
is never a drill target; drills run against Test or a copy, restoring to a
new isolated name that is dropped afterwards.

## Prerequisites

- `sqlcmd` on PATH (ships with SQL Server tools; verified at
  `C:\Program Files\Microsoft SQL Server\Client SDK\ODBC\170\Tools\Binn\SQLCMD.EXE`).
- Windows-authenticated rights for BACKUP / RESTORE / CREATE DATABASE on the
  SQL instance (the drill used Trusted_Connection as the lab operator).
- Shared local backup dir `C:\DentalLabOsBackups`, created once with a Modify
  grant for the SQL Server service account:
  `icacls C:\DentalLabOsBackups /grant "NT SERVICE\MSSQLSERVER:(OI)(CI)M"`.
  (The instance Backup dir is service-ACL-only, so operator-side hashing
  cannot run there — hence the shared dir.)
- Free disk ≥ 2× database size (drill DB was ~530 MB on disk, 5 MB compressed).

## Backup

```powershell
powershell -ExecutionPolicy Bypass -File deploy/windows/Backup-Database.ps1 `
  -Server localhost -Database DentalLabOs_Test
```

Does: `BACKUP DATABASE ... WITH CHECKSUM, COMPRESSION` → `RESTORE VERIFYONLY`
→ prints path, bytes, SHA256. Record all three in the release/ops log.
Scripts are ASCII-only and PS 5.1-safe (same rule as the installer).

## Restore drill (isolated, non-destructive)

```powershell
powershell -ExecutionPolicy Bypass -File deploy/windows/Restore-Verify.ps1 `
  -Server localhost -SourceDatabase DentalLabOs_Test `
  -BackupFile 'C:\DentalLabOsBackups\<name>.bak' -RestoreName DentalLabOs_RestoreCheck
```

Does, in order: refuse if the restore name exists (never overwrites);
capture source migration facts (read-only); RESTORE WITH RECOVERY + MOVE;
`DBCC CHECKDB`; compare migration count + latest migration + ONLINE state;
DROP the restored copy (unless `-Keep`). Exit `RESTORE-VERIFY-OK` only if
every check matches. The source database is only read, never written.

## What this does NOT do

- No scheduled/automated backups (no scheduler exists; operator-run).
- No point-in-time / log-chain restores (full backups only; recovery model
  implications are the operator's decision).
- No production restores without a separate change order: restoring OVER a
  live database is outside this procedure (the script structurally refuses
  existing names).
- No off-machine copies (retention + offsite are operator policy, not code).

## Drill record 2026-10-22

- Source `DentalLabOs_Test` (Dev untouched): 23 migrations, latest
  `20261021205729_M28_Skills`.
- Artifact `DentalLabOs_Test-20261022-073730.bak`: 5,296,128 bytes,
  SHA256 `3ecd3e6cab82aa3fd9631b124e89cd39eafd1e09e04cf258d33e76051e95d2e7`,
  VERIFYONLY valid.
- Restored `DentalLabOs_RestoreCheck`: ONLINE, CHECKDB clean, 23 migrations,
  latest identical; copy dropped, only Dev+Test remain.

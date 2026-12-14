# Phase 12: isolated backup/restore verification (never destructive).
# BACKUPs the source database (read-only operation), RESTOREs it under a
# timestamped verify-only name, runs integrity + smoke checks, then DROPs the
# restored copy and removes the .bak. The source database is never written,
# never dropped, never reseeded.
#
# Refuses to run against anything outside the Test_E2E family.
# Requires sqlcmd + local Windows Auth.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/verify-restore.ps1
param(
  [string]$Server = 'localhost',
  [string]$Source = 'DentalLabOs_Test_E2E'
)

$ErrorActionPreference = 'Stop'

if ($Source -notmatch '^DentalLabOs_Test_E2E(_|$)') {
  throw "Refusing: restore verification only runs against the Test_E2E family (got '$Source')."
}

$stamp = Get-Date -Format 'yyyyMMddHHmmss'
$VerifyDb = "DentalLabOs_RestoreVerify_$stamp"
# The SQL Server service account (not the operator) writes the .bak, so the
# file must live under the instance backup directory — user temp fails with
# OS error 5 (verified incident). Restored data files go to the same dir and
# are removed with the verify database.
$BakDir = (sqlcmd -S $Server -E -h -1 -Q "SET NOCOUNT ON; SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(400));" 2>&1 |
  Where-Object { $_ -match '^[A-Z]:\\' } | Select-Object -First 1).Trim()
if ([string]::IsNullOrWhiteSpace($BakDir)) { throw 'Could not resolve the instance backup directory.' }
$BakFile = Join-Path $BakDir "$VerifyDb.bak"
$MdfFile = Join-Path $BakDir "$VerifyDb.mdf"
$LdfFile = Join-Path $BakDir "$VerifyDb`_log.ldf"

function Invoke-Sql([string]$Db, [string]$Query) {
  $out = sqlcmd -S $Server -E -d $Db -h -1 -Q "SET NOCOUNT ON; $Query" 2>&1
  if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $out" }
  return ($out | ForEach-Object { "$_".Trim() } | Where-Object { $_ -ne '' })
}

try {
  Write-Output "STEP 1/5: BACKUP [$Source] -> $BakFile"
  Invoke-Sql 'master' "BACKUP DATABASE [$Source] TO DISK = N'$BakFile' WITH INIT, COMPRESSION, CHECKSUM;"
  $bak = Get-Item $BakFile
  Write-Output "backup-bytes: $($bak.Length)"
  if ($bak.Length -le 0) { throw 'Backup file is empty.' }

  Write-Output 'STEP 2/5: RESTORE FILELISTONLY (logical names)'
  $files = sqlcmd -S $Server -E -h -1 -W -Q "SET NOCOUNT ON; RESTORE FILELISTONLY FROM DISK = N'$BakFile';" 2>&1 |
    Where-Object { $_ -match '\.mdf|\.ldf' }
  $mdf = ($files | Select-Object -First 1).Split(' ')[0].Trim()
  $ldf = ($files | Select-Object -Last 1).Split(' ')[0].Trim()
  Write-Output "logical-data: $mdf"
  Write-Output "logical-log: $ldf"

  Write-Output "STEP 3/5: RESTORE as [$VerifyDb]"
  Invoke-Sql 'master' "RESTORE DATABASE [$VerifyDb] FROM DISK = N'$BakFile' WITH MOVE N'$mdf' TO N'$MdfFile', MOVE N'$ldf' TO N'$LdfFile', RECOVERY;"

  Write-Output 'STEP 4/5: integrity + smoke checks'
  $checkdb = Invoke-Sql $VerifyDb 'DBCC CHECKDB WITH NO_INFOMSGS, TABLERESULTS;' | Select-Object -Last 2
  Write-Output "checkdb-tail: $($checkdb -join ' | ')"
  $migCount = Invoke-Sql $VerifyDb 'SELECT COUNT(*) FROM [__EFMigrationsHistory];'
  Write-Output "migrations-applied: $migCount"
  $memberships = Invoke-Sql $VerifyDb 'SELECT COUNT(*) FROM [identity].[Memberships];'
  Write-Output "identity-memberships: $memberships"
  $auditRows = Invoke-Sql $VerifyDb 'SELECT COUNT(*) FROM [audit].[AuditEvents];'
  Write-Output "audit-events: $auditRows"
  $refreshRows = Invoke-Sql $VerifyDb 'SELECT COUNT(*) FROM [identity].[RefreshTokens];'
  Write-Output "refresh-tokens: $refreshRows"

  Write-Output 'RESULT: restore verification PASSED (isolated copy, source untouched).'
}
finally {
  Write-Output "STEP 5/5: cleanup [$VerifyDb] + .bak"
  try { Invoke-Sql 'master' "IF DB_ID(N'$VerifyDb') IS NOT NULL BEGIN ALTER DATABASE [$VerifyDb] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$VerifyDb]; END" } catch { Write-Output "cleanup warning: $_" }
  Remove-Item $BakFile -Force -ErrorAction SilentlyContinue
  Remove-Item $MdfFile -Force -ErrorAction SilentlyContinue
  Remove-Item $LdfFile -Force -ErrorAction SilentlyContinue
  Write-Output 'cleanup done.'
}

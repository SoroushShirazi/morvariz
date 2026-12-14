#Requires -Version 5.1
<#
.SYNOPSIS
  Restore drill for a Morvariz backup (G48-509): restore to an isolated
  name, verify integrity, compare against the source, drop the copy.

.DESCRIPTION
  Never restores OVER an existing database: refuses when the restore target
  already exists. Captures source facts (migration history count + latest
  migration), restores WITH RECOVERY + MOVE, runs DBCC CHECKDB, compares the
  migration facts, then drops the restored copy unless -Keep is passed.
  The source database is only read, never written.
  ASCII-only (installer rule).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Restore-Verify.ps1 `
    -Server localhost -SourceDatabase DentalLabOs_Test `
    -BackupFile 'C:\...\DentalLabOs_Test-20261022-120000.bak' -RestoreName DentalLabOs_RestoreCheck
#>
[CmdletBinding()]
param(
  [string]$Server = 'localhost',
  [string]$SourceDatabase = '',
  [string]$BackupFile = '',
  [string]$RestoreName = '',
  [switch]$Keep
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($SourceDatabase)) { throw 'Pass -SourceDatabase explicitly. Refusing to guess.' }
if ([string]::IsNullOrWhiteSpace($BackupFile)) { throw 'Pass -BackupFile explicitly.' }
if ([string]::IsNullOrWhiteSpace($RestoreName)) { throw 'Pass -RestoreName explicitly.' }
if (-not (Test-Path $BackupFile)) { throw "Backup file not found: $BackupFile" }

function Invoke-Sql([string]$db, [string]$query) {
  $out = sqlcmd -S $Server -E -h -1 -b -d $db -Q $query 2>&1
  if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $out" }
  return ($out | Where-Object { $_ -ne $null } | ForEach-Object { $_.ToString().Trim() } | Where-Object { $_ -ne '' }) -join "`n"
}

function Invoke-Master([string]$query) { return Invoke-Sql 'master' $query }

Write-Host '[1/6] guard: restore target must not exist'
$exists = Invoke-Master "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = '$RestoreName';"
if ($exists -ne '0') { throw "Refusing: database [$RestoreName] already exists. Pick an unused name." }

Write-Host '[2/6] source facts (read-only)'
$srcMigCount = Invoke-Sql $SourceDatabase "SET NOCOUNT ON; SELECT COUNT(*) FROM dbo.__EFMigrationsHistory;"
$srcMigLatest = Invoke-Sql $SourceDatabase "SET NOCOUNT ON; SELECT MAX(MigrationId) FROM dbo.__EFMigrationsHistory;"
Write-Host "source migrations: $srcMigCount latest: $srcMigLatest"

Write-Host '[3/6] file list + restore WITH RECOVERY'
$files = sqlcmd -S $Server -E -h -1 -b -Q "RESTORE FILELISTONLY FROM DISK='$BackupFile';" 2>&1
if ($LASTEXITCODE -ne 0) { throw "FILELISTONLY failed: $files" }
$dataDir = Invoke-Master "SET NOCOUNT ON; SELECT SERVERPROPERTY('InstanceDefaultDataPath');"
$logDir = Invoke-Master "SET NOCOUNT ON; SELECT SERVERPROPERTY('InstanceDefaultLogPath');"
if ([string]::IsNullOrWhiteSpace($dataDir)) { throw 'Could not resolve the instance data path.' }
if ([string]::IsNullOrWhiteSpace($logDir)) { $logDir = $dataDir }
# Logical names come from FILELISTONLY columns
# (LogicalName, PhysicalName, Type, ...); take them positionally.
$moveClauses = @()
$rowCount = 0
foreach ($line in ($files | Where-Object { $_ -match '\S' })) {
  $cols = ($line -split '\s{2,}') | Where-Object { $_ -ne '' }
  if ($cols.Count -lt 3) { continue }
  $logical = $cols[0].Trim(); $type = $cols[2].Trim().ToUpperInvariant()
  if ($type -eq 'D') { $moveClauses += "MOVE '$logical' TO '${dataDir}${RestoreName}.mdf'"; $rowCount++ }
  elseif ($type -eq 'L') { $moveClauses += "MOVE '$logical' TO '${logDir}${RestoreName}_log.ldf'"; $rowCount++ }
}
if ($rowCount -eq 0) { throw 'Could not parse logical file names from FILELISTONLY.' }
$move = $moveClauses -join ', '
Invoke-Master "RESTORE DATABASE [$RestoreName] FROM DISK='$BackupFile' WITH RECOVERY, $move;"

Write-Host '[4/6] DBCC CHECKDB (integrity)'
Invoke-Master "DBCC CHECKDB([$RestoreName]) WITH NO_INFOMSGS;"

Write-Host '[5/6] compare migration facts'
$dstMigCount = Invoke-Sql $RestoreName "SET NOCOUNT ON; SELECT COUNT(*) FROM dbo.__EFMigrationsHistory;"
$dstMigLatest = Invoke-Sql $RestoreName "SET NOCOUNT ON; SELECT MAX(MigrationId) FROM dbo.__EFMigrationsHistory;"
$dstState = Invoke-Master "SET NOCOUNT ON; SELECT state_desc FROM sys.databases WHERE name = '$RestoreName';"
Write-Host "restored migrations: $dstMigCount latest: $dstMigLatest state: $dstState"
if ($dstMigCount -ne $srcMigCount) { throw "MISMATCH: migration count $dstMigCount vs source $srcMigCount." }
if ($dstMigLatest -ne $srcMigLatest) { throw "MISMATCH: latest migration $dstMigLatest vs source $srcMigLatest." }
if ($dstState -ne 'ONLINE') { throw "Restored database is not ONLINE (state=$dstState)." }

if ($Keep) {
  Write-Host "kept [$RestoreName] per -Keep."
} else {
  Write-Host '[6/6] drop the isolated copy'
  Invoke-Master "DROP DATABASE [$RestoreName];"
}
Write-Host 'RESTORE-VERIFY-OK'

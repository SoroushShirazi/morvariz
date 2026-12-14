#Requires -Version 5.1
<#
.SYNOPSIS
  Full online backup of a Morvariz SQL Server database (G48-509).

.DESCRIPTION
  BACKUP DATABASE ... WITH CHECKSUM, COMPRESSION to the instance backup
  directory, then RESTORE VERIFYONLY. Prints the file path, size and SHA256
  so the artifact can be recorded and independently re-verified.
  ASCII-only (installer rule). No system changes beyond the .bak file.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Backup-Database.ps1 `
    -Server localhost -Database DentalLabOs_Test
#>
[CmdletBinding()]
param(
  [string]$Server = 'localhost',
  [string]$Database = '',
  [string]$OutFile = ''
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($Database)) { throw 'Pass -Database explicitly. Refusing to guess.' }

function Invoke-Sql([string]$query) {
  $out = sqlcmd -S $Server -E -h -1 -b -Q $query 2>&1
  if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $out" }
  return ($out | Where-Object { $_ -ne $null } | ForEach-Object { $_.ToString().Trim() } | Where-Object { $_ -ne '' }) -join "`n"
}

$backupDir = Invoke-Sql "SET NOCOUNT ON; SELECT SERVERPROPERTY('InstanceDefaultBackupPath');"
if ([string]::IsNullOrWhiteSpace($backupDir)) { throw 'Could not resolve the instance backup path.' }
# The instance Backup dir is not readable by operators (service-only ACLs),
# so the hash/size step could not run there. Default to the shared local dir
# C:\DentalLabOsBackups (created once; NT SERVICE\MSSQLSERVER granted Modify).
# Pass -OutFile explicitly to use any other directory the service can write.
$sharedDir = 'C:\DentalLabOsBackups'
if ([string]::IsNullOrWhiteSpace($OutFile)) {
  if (-not (Test-Path $sharedDir)) { throw "Shared backup dir missing: $sharedDir (see docs/operations/backup-restore.md)." }
  $stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')
  $OutFile = Join-Path $sharedDir ("$Database-$stamp.bak")
}

Write-Host "[1/3] BACKUP DATABASE [$Database] -> $OutFile"
Invoke-Sql "BACKUP DATABASE [$Database] TO DISK='$OutFile' WITH CHECKSUM, COMPRESSION, INIT, NAME='Morvariz $Database full';"
Write-Host '[2/3] RESTORE VERIFYONLY'
Invoke-Sql "RESTORE VERIFYONLY FROM DISK='$OutFile';"
$hash = (Get-FileHash $OutFile -Algorithm SHA256).Hash.ToLowerInvariant()
$bytes = (Get-Item $OutFile).Length
Write-Host '[3/3] artifact identity'
Write-Host "path: $OutFile"
Write-Host "bytes: $bytes"
Write-Host "sha256: $hash"
Write-Host 'BACKUP-OK'

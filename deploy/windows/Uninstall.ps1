#Requires -Version 5.1
<#
.SYNOPSIS
  Uninstalls the Morvariz Windows service without touching lab data.

.DESCRIPTION
  Stops and deletes the service and removes the install directory (application
  binaries + generated frontend bundle + install receipt).

  PRESERVED (always): the SQL Server database, and the data directory
  (file-store uploads, unless -RemoveData is given with explicit confirmation).
  There is no silent data deletion path.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Uninstall.ps1
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Uninstall.ps1 -RemoveData
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
  [string]$InstallDir = 'C:\Program Files\DentalLabOS',
  [string]$ServiceName = 'DentalLabOs',
  [switch]$RemoveData,
  [switch]$Force
)

$ErrorActionPreference = 'Stop'

function Fail([string]$message) {
  Write-Host "ERROR: $message" -ForegroundColor Red
  exit 1
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
  ).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { Fail 'Uninstall.ps1 must run as Administrator.' }

$receiptPath = Join-Path $InstallDir 'install.json'
$dataDir = $null
if (Test-Path $receiptPath) {
  try {
    $receipt = Get-Content $receiptPath -Raw | ConvertFrom-Json
    if ($receipt.dataDir) { $dataDir = [string]$receipt.dataDir }
    if ($receipt.serviceName) { $ServiceName = [string]$receipt.serviceName }
  }
  catch { Write-Host 'WARNING: install.json unreadable -- using parameters as given.' -ForegroundColor Yellow }
}

Write-Host "Stopping service '$ServiceName' (if present)..."
sc.exe stop $ServiceName 2>&1 | Out-Null
$deadline = (Get-Date).AddSeconds(30)
while ($true) {
  $state = (sc.exe query $ServiceName 2>&1) -join "`n"
  if ($state -match 'FAILED 1060') { break }
  if ($state -match 'STOPPED') { break }
  if ((Get-Date) -gt $deadline) { Fail "service '$ServiceName' did not stop in 30s. Stop it manually, then re-run." }
  Start-Sleep -Seconds 2
}
$stateNow = (sc.exe query $ServiceName 2>&1) -join "`n"
if ($stateNow -notmatch 'FAILED 1060') {
  sc.exe delete $ServiceName | Out-Null
  Write-Host "Service '$ServiceName' deleted."
}
else { Write-Host "Service '$ServiceName' was not registered -- nothing to delete." }

if (Test-Path $InstallDir) {
  if ($PSCmdlet.ShouldProcess($InstallDir, 'Remove install directory')) {
    Remove-Item -Recurse -Force $InstallDir
    Write-Host "Removed $InstallDir."
  }
}
else { Write-Host "$InstallDir not present -- nothing to remove." }

if ($RemoveData) {
  if ([string]::IsNullOrWhiteSpace($dataDir)) { $dataDir = 'C:\ProgramData\DentalLabOS' }
  if (-not $Force) {
    Write-Host "About to PERMANENTLY delete the file store: $dataDir" -ForegroundColor Red
    $answer = Read-Host "Type DELETE to confirm (database in SQL Server is still untouched)"
    if ($answer -ne 'DELETE') { Fail 'confirmation mismatch -- data directory preserved.' }
  }
  if (Test-Path $dataDir) {
    if ($PSCmdlet.ShouldProcess($dataDir, 'Remove DATA directory (irreversible)')) {
      Remove-Item -Recurse -Force $dataDir
      Write-Host "Removed $dataDir." -ForegroundColor Yellow
    }
  }
  Write-Host 'NOTE: the SQL Server database was NOT dropped -- remove it manually if truly intended.' -ForegroundColor Yellow
}
else {
  if ($dataDir) { Write-Host "Data preserved: $dataDir (re-install points at it again)." -ForegroundColor Green }
  Write-Host 'Database preserved in SQL Server (uninstall never drops it).' -ForegroundColor Green
}

Write-Host 'Uninstall complete.'

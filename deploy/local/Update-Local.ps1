#Requires -Version 5.1
<#
.SYNOPSIS
  Rebuilds and updates the local Morvariz desktop install.

.DESCRIPTION
  After you change the backend or frontend source, run this once:
  - publishes a fresh self-contained build (API + production frontend),
  - stops the installed app, swaps in the new files,
  - preserves the generated local config (JWT key, OTP pepper, paths),
  - applies pending database migrations (additive only),
  - refreshes the shortcut icon and restarts the app.

  The SQL database and uploaded files are never deleted.

.PARAMETER Port
  Local HTTP port (default 5199).

.PARAMETER NoStart
  Update the files but do not start the app afterwards.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/local/Update-Local.ps1
#>
[CmdletBinding()]
param(
  [int]$Port = 5199,
  [switch]$NoStart
)

$ErrorActionPreference = 'Stop'
$installScript = Join-Path $PSScriptRoot 'Install-Local.ps1'

Write-Host '=== Morvariz local update ===' -ForegroundColor Cyan
$params = @{
  Rebuild = $true
  Port    = $Port
}
if (-not $NoStart) { $params.Start = $true }

& $installScript @params
$code = $LASTEXITCODE
if ($null -eq $code) { $code = if ($?) { 0 } else { 1 } }

if ($code -eq 0) {
  Write-Host ''
  Write-Host 'Update complete. Database and uploaded files were preserved.' -ForegroundColor Green
  if ($NoStart) { Write-Host "Start it with the 'Morvariz (Local)' shortcut when ready." }
  else { Write-Host "Morvariz is starting at http://127.0.0.1:$Port" }
}
exit $code

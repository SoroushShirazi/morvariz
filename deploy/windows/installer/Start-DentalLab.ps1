#Requires -Version 5.1
# Starts Morvariz for the current user. No admin rights required.
#
# Desktop flow (default): the API starts HIDDEN, the branded splash opens in
# the browser first, and this script exits — no console window lingers.
# Use -Foreground to run the API in this console (debugging only).
[CmdletBinding()]
param(
  [switch]$Foreground
)
$ErrorActionPreference = 'Stop'
$installDir = $PSScriptRoot
$appDir = Join-Path $installDir 'app'
$exe = Join-Path $appDir 'DentalLab.Api.exe'
$splash = Join-Path $installDir 'splash.html'
$port = '5199'
$url = "http://127.0.0.1:$port"

function Open-Splash([string]$extra) {
  $target = $splash
  if ($extra) { $target = "$splash?$extra" }
  if (Test-Path $splash) { Start-Process $target; return }
  Start-Process "$url/login"
}

if (-not (Test-Path $exe)) {
  if ($Foreground) {
    Write-Host "ERROR: application not found: $exe" -ForegroundColor Red
    Read-Host 'Press Enter to close'
    exit 1
  }
  Open-Splash 'error=missing'
  exit 1
}

if (Test-Path (Join-Path $appDir 'appsettings.Production.json')) {
  $env:ASPNETCORE_ENVIRONMENT = 'Production'
} else {
  $env:ASPNETCORE_ENVIRONMENT = 'Development'
}

# Already running and healthy? Hand straight to splash (instant redirect).
$busy = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
if ($busy) {
  try {
    $r = Invoke-WebRequest -Uri "$url/health/ready" -UseBasicParsing -TimeoutSec 3
    if ($r.StatusCode -eq 200) { Open-Splash ''; exit 0 }
  } catch { }
  Open-Splash 'error=port'
  exit 1
}

if ($Foreground) {
  Write-Host "Morvariz: $url" -ForegroundColor Cyan
  Write-Host 'Close this window (or Ctrl+C) to stop the app.' -ForegroundColor DarkGray
  Push-Location $appDir
  try { & $exe --contentRoot $appDir --urls $url }
  finally { Pop-Location }
  exit $LASTEXITCODE
}

# Local AI is optional: tools\Start-LocalAi.ps1 starts the model server when
# that runtime is installed and the port is idle. A machine without it keeps the
# copilot's typed "provider unavailable" error instead of a fake answer.
$ai = Join-Path $PSScriptRoot 'tools\Start-LocalAi.ps1'
if (Test-Path $ai) { . $ai; Start-LocalAi }

# Background start: hidden API, poll health here (no CORS issues for
# PowerShell), then open the splash which hands off to /login.
$proc = Start-Process -FilePath $exe -ArgumentList @('--contentRoot', $appDir, '--urls', $url) `
  -WorkingDirectory $appDir -WindowStyle Hidden -PassThru
$ready = $false
for ($i = 0; $i -lt 60; $i++) {
  Start-Sleep -Seconds 2
  try {
    $r = Invoke-WebRequest -Uri "$url/health/ready" -UseBasicParsing -TimeoutSec 3
    if ($r.StatusCode -eq 200) { $ready = $true; break }
  } catch { }
}
if (-not $ready) {
  try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch { }
  Open-Splash 'error=timeout'
  exit 1
}
Open-Splash ''
exit 0

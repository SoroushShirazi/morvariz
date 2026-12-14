#Requires -Version 5.1
<#
.SYNOPSIS
  Starts Morvariz locally on this machine (no Windows service, no admin).

.DESCRIPTION
  Local single-user run:
  - uses the existing local SQL Server (Windows Auth, DentalLabOs_Dev database),
  - serves the prebuilt frontend from frontend/dist through the API,
  - listens on http://127.0.0.1:5199 and opens the browser.

  The API runs in THIS window. Closing the window (or Ctrl+C) stops the app.
  Lab data is preserved in SQL Server and the filestore directory.

.PARAMETER Port
  HTTP port (default 5199).

.PARAMETER SkipDbSetup
  Skip the idempotent database/migration check.

.PARAMETER Rebuild
  Force a fresh frontend build.

.PARAMETER NoBrowser
  Do not open the browser automatically.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/local/Start-DentalLab.ps1
#>
[CmdletBinding()]
param(
  [int]$Port = 5199,
  [switch]$SkipDbSetup,
  [switch]$Rebuild,
  [switch]$NoBrowser
)

$ErrorActionPreference = 'Stop'

function Fail([string]$message) {
  Write-Host "ERROR: $message" -ForegroundColor Red
  exit 1
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$apiProject = Join-Path $repoRoot 'src/DentalLab.Api/DentalLab.Api.csproj'
$frontendDir = Join-Path $repoRoot 'frontend'
$distDir = Join-Path $frontendDir 'dist'
$devConfig = Join-Path $repoRoot 'src/DentalLab.Api/appsettings.Development.json'
$devExample = Join-Path $repoRoot 'src/DentalLab.Api/appsettings.Development.example.json'

# --- 1. prerequisites ---------------------------------------------------------
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
  Fail '.NET SDK not found. Install .NET SDK 10 from https://dotnet.microsoft.com/download.'
}
if (-not (Test-Path $apiProject)) { Fail "API project not found: $apiProject" }

# --- 2. development config (git-ignored, dev-only secrets) --------------------
if (-not (Test-Path $devConfig)) {
  if (-not (Test-Path $devExample)) { Fail "Missing $devExample" }
  Copy-Item $devExample $devConfig
  Write-Host "Created development config: $devConfig" -ForegroundColor Yellow
}

# --- 3. database + migrations (idempotent, never drops data) ------------------
if (-not $SkipDbSetup) {
  Write-Host '[1/3] checking database and migrations...' -ForegroundColor Cyan
  & (Join-Path $repoRoot 'scripts/setup-devdb.ps1')
  if ($LASTEXITCODE -ne 0) { Fail 'Database setup failed. Is local SQL Server running?' }
}
else {
  Write-Host '[1/3] database setup skipped (-SkipDbSetup).' -ForegroundColor Yellow
}

# --- 4. frontend bundle -------------------------------------------------------
Write-Host '[2/3] checking frontend bundle...' -ForegroundColor Cyan
$needBuild = $Rebuild -or -not (Test-Path (Join-Path $distDir 'index.html'))
if (-not $needBuild) {
  $distTime = (Get-Item (Join-Path $distDir 'index.html')).LastWriteTimeUtc
  $newer = Get-ChildItem (Join-Path $frontendDir 'src') -Recurse -File |
    Where-Object { $_.LastWriteTimeUtc -gt $distTime } | Select-Object -First 1
  if ($newer) { $needBuild = $true }
}
if ($needBuild) {
  if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    Fail 'npm not found and the frontend bundle is missing/stale. Install Node.js 20+ or copy a prebuilt frontend/dist.'
  }
  if (-not (Test-Path (Join-Path $frontendDir 'node_modules'))) {
    Write-Host '  installing frontend dependencies (first run)...' -ForegroundColor Yellow
    Push-Location $frontendDir
    try { & npm install; if ($LASTEXITCODE -ne 0) { Fail 'npm install failed.' } }
    finally { Pop-Location }
  }
  Write-Host '  building frontend...' -ForegroundColor Yellow
  Push-Location $frontendDir
  try { & npm run build; if ($LASTEXITCODE -ne 0) { Fail 'Frontend build failed.' } }
  finally { Pop-Location }
}
if (-not (Test-Path (Join-Path $distDir 'index.html'))) { Fail "Frontend bundle missing: $distDir" }

# --- 5. already running / port check -----------------------------------------
$url = "http://127.0.0.1:$Port"
$busy = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
if ($busy) {
  try {
    $r = Invoke-WebRequest -Uri "$url/health/ready" -UseBasicParsing -TimeoutSec 3
    if ($r.StatusCode -eq 200) {
      Write-Host "Morvariz is already running at $url." -ForegroundColor Green
      if (-not $NoBrowser) { Start-Process $url }
      exit 0
    }
  }
  catch { }
  Fail "Port $Port is already in use by another program. Close it or run with -Port <free-port>."
}

# --- 6. run API + serve frontend ---------------------------------------------
Write-Host "[3/3] starting Morvariz at $url ..." -ForegroundColor Cyan
Write-Host '      Press Ctrl+C or close this window to stop. Data is preserved.' -ForegroundColor DarkGray
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Frontend__Path = $distDir

if (-not $NoBrowser) {
  Start-Job -ScriptBlock {
    param($health, $target)
    for ($i = 0; $i -lt 90; $i++) {
      try {
        $r = Invoke-WebRequest -Uri $health -UseBasicParsing -TimeoutSec 2
        if ($r.StatusCode -eq 200) { Start-Process $target; break }
      }
      catch { }
      Start-Sleep -Seconds 2
    }
  } -ArgumentList "$url/health/ready", $url | Out-Null
}

Push-Location $repoRoot
try {
  & dotnet run --project $apiProject --no-launch-profile --urls $url
}
finally {
  Pop-Location
  Get-Job | Stop-Job -ErrorAction SilentlyContinue
  Get-Job | Remove-Job -Force -ErrorAction SilentlyContinue
}

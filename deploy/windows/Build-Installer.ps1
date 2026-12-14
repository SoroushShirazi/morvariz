#Requires -Version 5.1
<#
.SYNOPSIS
  Builds the Morvariz Windows Server setup wizard (setup.exe).

.DESCRIPTION
  1. Runs Publish.ps1 (self-contained win-x64 API + production frontend stage).
  2. Ensures the SQL Server Express 2019 bootstrapper is present.
  3. Compiles DentalLabOS.iss with Inno Setup into deploy/windows/out/.

  The setup wizard installs SQL Server Express when SQLEXPRESS is missing,
  applies migrations, registers the DentalLabOs Windows service, opens the
  firewall port, and preserves data on uninstall.

  Build prerequisites: .NET SDK (see global.json), Node/npm, and Inno Setup 6.
  Install Inno Setup for the current user with:
    winget install JRSoftware.InnoSetup --scope user --silent

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Build-Installer.ps1
#>
[CmdletBinding()]
param(
  [string]$Version = '0.4.0',
  [string]$StageDir = '',
  [string]$OutputDir = '',
  [switch]$SkipPublish,
  [switch]$SkipSqlDownload
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($StageDir)) {
  if ([string]::IsNullOrWhiteSpace($PSScriptRoot)) { throw 'Cannot determine script directory.' }
  $StageDir = Join-Path $PSScriptRoot 'stage'
}
if ([string]::IsNullOrWhiteSpace($OutputDir)) { $OutputDir = Join-Path $PSScriptRoot 'out' }
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path

function Fail([string]$message) {
  Write-Host "ERROR: $message" -ForegroundColor Red
  exit 1
}

# --- 1. application + frontend stage ------------------------------------------
if (-not $SkipPublish) {
  Write-Host '[1/3] publishing application stage...' -ForegroundColor Cyan
  & (Join-Path $PSScriptRoot 'Publish.ps1') -RepoRoot $repoRoot -StageDir $StageDir
  if ($LASTEXITCODE -ne 0) { Fail 'Publish.ps1 failed.' }
}
else {
  Write-Host '[1/3] publish skipped (-SkipPublish).' -ForegroundColor Yellow
}
$appExe = Join-Path $StageDir 'app/DentalLab.Api.exe'
$feIndex = Join-Path $StageDir 'frontend/index.html'
if (-not (Test-Path $appExe)) { Fail "stage app missing: $appExe" }
if (-not (Test-Path $feIndex)) { Fail "stage frontend missing: $feIndex" }

# --- 2. SQL Server Express bootstrapper ---------------------------------------
$prereqDir = Join-Path $PSScriptRoot 'prereq'
New-Item -ItemType Directory -Path $prereqDir -Force | Out-Null
$sqlInstaller = Join-Path $prereqDir 'SQL2019-SSEI-Expr.exe'
if (-not (Test-Path $sqlInstaller)) {
  if ($SkipSqlDownload) { Fail "SQL bootstrapper missing: $sqlInstaller" }
  Write-Host '[2/3] downloading SQL Server Express 2019 bootstrapper...' -ForegroundColor Cyan
  $url = 'https://go.microsoft.com/fwlink/?linkid=866658'
  try {
    Invoke-WebRequest -Uri $url -OutFile $sqlInstaller -UseBasicParsing -TimeoutSec 120
  }
  catch {
    if (Get-Command curl.exe -ErrorAction SilentlyContinue) {
      & curl.exe -L --max-time 180 -o $sqlInstaller $url
      if ($LASTEXITCODE -ne 0) { Fail "SQL bootstrapper download failed: $($_.Exception.Message)" }
    }
    else { Fail "SQL bootstrapper download failed: $($_.Exception.Message)" }
  }
}
if (-not (Test-Path $sqlInstaller) -or (Get-Item $sqlInstaller).Length -lt 1MB) {
  Fail "SQL bootstrapper is missing or too small: $sqlInstaller"
}
Write-Host "  SQL bootstrapper: $sqlInstaller" -ForegroundColor Green

# --- 3. Inno Setup compile ----------------------------------------------------
Write-Host '[3/3] compiling setup wizard (Inno Setup)...' -ForegroundColor Cyan
$isccCandidates = @(
  (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
  (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
  (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { $_ -and (Test-Path $_) }
$iscc = $isccCandidates | Select-Object -First 1
if (-not $iscc) {
  Fail 'Inno Setup 6 (ISCC.exe) not found. Install it with: winget install JRSoftware.InnoSetup --scope user --silent'
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
Push-Location $PSScriptRoot
try {
  & $iscc "/DMyAppVersion=$Version" 'DentalLabOS.iss'
  if ($LASTEXITCODE -ne 0) { Fail "Inno Setup compile failed (exit $LASTEXITCODE)." }
}
finally { Pop-Location }

$expected = Join-Path $PSScriptRoot ("out/Morvariz-Setup-$Version.exe")
if (-not (Test-Path $expected)) {
  $found = Get-ChildItem (Join-Path $PSScriptRoot 'out') -Filter 'Morvariz-Setup-*.exe' |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if ($found) { $expected = $found.FullName } else { Fail 'Setup exe was not produced.' }
}

Write-Host ''
Write-Host 'Installer ready:' -ForegroundColor Green
Write-Host "  $expected"
Write-Host ''
Write-Host 'Run it as Administrator on the target server. SQL Server Express installation requires internet access.' -ForegroundColor Yellow
exit 0

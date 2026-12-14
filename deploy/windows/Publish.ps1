#Requires -Version 5.1
<#
.SYNOPSIS
  Builds the Morvariz single-lab Windows deployment layout.

.DESCRIPTION
  Publishes the self-contained win-x64 API, builds the production frontend
  bundle, and stages both into deploy/windows/stage/:
    stage/app/       - API publish output (DentalLab.Api.exe + deps)
    stage/frontend/  - production frontend bundle (served by the API via Frontend:Path)
  Install.ps1 consumes the stage directory. No system changes are made here.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Publish.ps1
#>
[CmdletBinding()]
param(
  [string]$RepoRoot = '',
  [string]$StageDir = '',
  [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
# $PSScriptRoot is unreliable in parameter defaults under some hosts: resolve here.
if ([string]::IsNullOrWhiteSpace($StageDir)) {
  if ([string]::IsNullOrWhiteSpace($PSScriptRoot)) { throw 'Cannot determine script directory ($PSScriptRoot is empty). Pass -StageDir explicitly.' }
  $StageDir = Join-Path $PSScriptRoot 'stage'
}
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
  # StageDir defaults to <repo>/deploy/windows/stage: repo root is two levels
  # above the script directory (<repo>/deploy/windows).
  $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
}
Set-Location $RepoRoot

Write-Host "=== Morvariz publish ($Configuration) ===" -ForegroundColor Cyan

$appStage = Join-Path $StageDir 'app'
$feStage = Join-Path $StageDir 'frontend'
Remove-Item -Recurse -Force $StageDir -ErrorAction SilentlyContinue
New-Item -ItemType Directory $appStage, $feStage -Force | Out-Null

Write-Host '[1/4] dotnet publish (self-contained win-x64)...'
dotnet publish src/DentalLab.Api/DentalLab.Api.csproj -c $Configuration -r win-x64 `
  --self-contained true -o $appStage
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

Write-Host '[2/4] frontend production build...'
Push-Location (Join-Path $RepoRoot 'frontend')
try {
  if (-not (Test-Path 'node_modules')) { npm ci }
  # Same-origin API: the installer serves this bundle from the API itself.
  $env:VITE_API_URL = ''
  npm run build
  if ($LASTEXITCODE -ne 0) { throw 'frontend build failed' }
}
finally { Pop-Location }

Write-Host '[3/4] staging frontend bundle...'
Copy-Item (Join-Path $RepoRoot 'frontend/dist/*') $feStage -Recurse -Force

$exe = Join-Path $appStage 'DentalLab.Api.exe'
if (-not (Test-Path $exe)) { throw "publish output missing: $exe" }
if (-not (Test-Path (Join-Path $feStage 'index.html'))) { throw 'frontend bundle missing index.html' }

Write-Host '[4/4] version manifest (G50-510: identity + checksums)...'
& (Join-Path $PSScriptRoot 'Write-VersionManifest.ps1') -RepoRoot $RepoRoot -StageDir $StageDir -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw 'version manifest failed' }
# The manifest travels with the API binaries so an installation carries its
# own build identity (Install.ps1 copies stage/app/* verbatim). Re-run the
# writer afterwards so the traveled copy is itself covered (the root manifest
# always excludes only itself by name).
Copy-Item (Join-Path $StageDir 'version-manifest.json') $appStage -Force
& (Join-Path $PSScriptRoot 'Write-VersionManifest.ps1') -RepoRoot $RepoRoot -StageDir $StageDir -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw 'version manifest re-run failed' }

Write-Host ''
Write-Host 'Stage ready:' -ForegroundColor Green
Write-Host "  app:      $appStage"
Write-Host "  frontend: $feStage"
Write-Host 'Next: run Install.ps1 as Administrator (see DEPLOYMENT_AND_INSTALLATION.md).'

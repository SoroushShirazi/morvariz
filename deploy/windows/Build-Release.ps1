#Requires -Version 5.1
<#
.SYNOPSIS
  Builds the Morvariz 1.1.x Windows release and Inno Setup installer.

.DESCRIPTION
  - verifies a clean git working tree
  - publishes the self-contained win-x64 API
  - builds the production frontend bundle
  - stages app/frontend
  - writes the version manifest
  - compiles the per-user Inno Setup installer
  - records SHA256 checksums and release/manifest.json

  No source, database, or installed application is changed by this script.
#>
[CmdletBinding()]
param(
    [string]$Version = '1.1.17',
    [string]$RepoRoot = '',
    [string]$StageDir = '',
    [string]$OutputDir = '',
    [ValidateSet('Release', 'Debug')][string]$Configuration = 'Release',
    [switch]$TestInstall,
    [switch]$SkipFrontend
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
}
Set-Location $RepoRoot
if ([string]::IsNullOrWhiteSpace($StageDir)) { $StageDir = Join-Path $PSScriptRoot 'stage' }
if ([string]::IsNullOrWhiteSpace($OutputDir)) { $OutputDir = Join-Path $RepoRoot "artifacts\releases\$Version" }
$StageDir = [IO.Path]::GetFullPath($StageDir)
$OutputDir = [IO.Path]::GetFullPath($OutputDir)
$iscc = Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'
if (-not (Test-Path $iscc)) { throw "Inno Setup compiler not found: $iscc" }

$status = (git status --porcelain)
if ($status) { throw "Refusing release build from a dirty tree. Commit or archive changes first:`n$status" }
$sha = (git rev-parse HEAD).Trim()
$short = (git rev-parse --short HEAD).Trim()
if ([string]::IsNullOrWhiteSpace($sha)) { throw 'Cannot resolve git HEAD.' }

Write-Host "=== Morvariz release $Version ($short) ===" -ForegroundColor Cyan
if (Test-Path $StageDir) { Remove-Item $StageDir -Recurse -Force }
$appStage = Join-Path $StageDir 'app'
$feStage = Join-Path $StageDir 'frontend'
New-Item -ItemType Directory -Force -Path $appStage, $feStage, $OutputDir | Out-Null

Write-Host '[1/6] dotnet publish (self-contained win-x64)...'
dotnet publish src/DentalLab.Api/DentalLab.Api.csproj -c $Configuration -r win-x64 --self-contained true `
    -p:Version=$Version -p:SourceRevisionId=$sha -p:IncludeSourceRevisionInInformationalVersion=true -o $appStage
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
if (-not (Test-Path (Join-Path $appStage 'DentalLab.Api.exe'))) { throw 'publish output missing DentalLab.Api.exe' }

# Never ship development configuration or credentials. Existing installed config is preserved by the installer.
foreach ($devFile in 'appsettings.Development.json', 'appsettings.Development.example.json') {
    $p = Join-Path $appStage $devFile
    if (Test-Path $p) { Remove-Item $p -Force }
}

if (-not $SkipFrontend) {
    Write-Host '[2/6] frontend production build...'
    Push-Location (Join-Path $RepoRoot 'frontend')
    try {
        if (-not (Test-Path 'node_modules')) { throw 'frontend/node_modules is missing; run npm ci first.' }
        $env:VITE_API_URL = ''
        npm run build
        if ($LASTEXITCODE -ne 0) { throw 'frontend build failed' }
    } finally { Pop-Location }
}
if (-not (Test-Path (Join-Path $RepoRoot 'frontend\dist\index.html'))) { throw 'frontend dist/index.html missing' }
Copy-Item (Join-Path $RepoRoot 'frontend\dist\*') $feStage -Recurse -Force

Write-Host '[3/6] version manifest...'
& (Join-Path $PSScriptRoot 'Write-VersionManifest.ps1') -RepoRoot $RepoRoot -StageDir $StageDir -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw 'version manifest failed' }
Copy-Item (Join-Path $StageDir 'version-manifest.json') (Join-Path $appStage 'version-manifest.json') -Force
& (Join-Path $PSScriptRoot 'Write-VersionManifest.ps1') -RepoRoot $RepoRoot -StageDir $StageDir -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { throw 'version manifest re-run failed' }

Write-Host '[4/6] compile installer...'
$innoArgs = @(
    "/DMyAppVersion=$Version",
    "/DMyAppVersionQuad=$Version.0",
    "/DStageDir=$StageDir",
    "/DOutputDir=$OutputDir",
    "/DInstallerDir=$(Join-Path $PSScriptRoot 'installer')",
    "/DReleaseDir=$(Join-Path $RepoRoot 'release')"
)
if ($TestInstall) { $innoArgs += '/DTESTINSTALL' }
& $iscc @innoArgs (Join-Path $PSScriptRoot 'DentalLabOS.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed' }

$setupName = if ($TestInstall) { 'Morvariz-Setup-TEST.exe' } else { "Morvariz-Setup-$Version.exe" }
$setupPath = Join-Path $OutputDir $setupName
if (-not (Test-Path $setupPath)) { throw "installer not found: $setupPath" }
$hash = (Get-FileHash $setupPath -Algorithm SHA256).Hash.ToLowerInvariant()
$bytes = (Get-Item $setupPath).Length

Write-Host '[5/6] checksums and release manifest...'
$checksumPath = Join-Path $OutputDir 'Morvariz-Checksums.sha256'
"$hash  $setupName" | Set-Content $checksumPath -Encoding ASCII

$setupManifest = [ordered]@{
    product = 'Morvariz'
    productVersion = $Version
    releaseChannel = 'local'
    buildNumber = $short
    gitCommit = $sha
    gitBranch = (git rev-parse --abbrev-ref HEAD).Trim()
    buildDateUtc = [DateTime]::UtcNow.ToString('o')
    backendVersion = $Version
    frontendVersion = $Version
    installerVersion = $Version
    databaseMigrationBaseline = 'M137_Licensing'
    targetFramework = 'net10.0'
    runtimeIdentifier = 'win-x64'
    architecture = 'x64'
    buildConfiguration = $Configuration
    dependencyVersions = [ordered]@{
        sdk = (dotnet --version)
        node = (node --version)
        innoSetup = '6.7.3'
    }
    artifactName = $setupName
    artifactBytes = $bytes
    artifactSha256 = $hash
    unsigned = $true
}
$setupManifest | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $OutputDir 'Morvariz-Release-Manifest.json') -Encoding UTF8
$repoRelease = Join-Path $RepoRoot 'release'
New-Item -ItemType Directory -Force -Path $repoRelease | Out-Null
$setupManifest | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $repoRelease 'manifest.json') -Encoding UTF8
Copy-Item (Join-Path $OutputDir 'Morvariz-Release-Manifest.json') (Join-Path $repoRelease 'manifest.json') -Force

Write-Host '[6/6] release inventory...'
Get-ChildItem $OutputDir | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
Write-Host "SETUP=$setupPath" -ForegroundColor Green
Write-Host "SHA256=$hash"

#Requires -Version 5.1
# Post-install / startup helper for the per-user Morvariz installation.
# It preserves existing configuration and data, generates a fresh configuration
# only for a new install, applies migrations, starts the app and waits for health.
param(
    [Parameter(Mandatory = $true)][string]$InstallDir,
    [ValidateSet('PostInstall', 'StartForeground')][string]$Mode = 'PostInstall',
    [string]$Version = '1.1.5'
)

$ErrorActionPreference = 'Stop'
$installRoot = [IO.Path]::GetFullPath($InstallDir)
$appDir = Join-Path $installRoot 'app'
$exe = Join-Path $appDir 'DentalLab.Api.exe'
$dataRoot = Join-Path $env:LOCALAPPDATA 'DentalLabOS\data'
$filesDir = Join-Path $dataRoot 'files'
$logsDir = Join-Path $dataRoot 'logs'
$url = 'http://127.0.0.1:5199'
$health = "$url/health/ready"

if (-not (Test-Path $exe)) { throw "Application executable not found: $exe" }
New-Item -ItemType Directory -Force -Path $filesDir, $logsDir | Out-Null

$devConfig = Join-Path $appDir 'appsettings.Development.json'
$prodConfig = Join-Path $appDir 'appsettings.Production.json'
$baseConfig = Join-Path $appDir 'appsettings.json'

function New-RandomBase64([int]$bytes) {
    $buffer = New-Object byte[] $bytes
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($buffer) } finally { $rng.Dispose() }
    return [Convert]::ToBase64String($buffer)
}

# Windows PowerShell 5.1's ConvertFrom-Json rejects the comment lines that
# .NET's configuration loader accepts, so a shipped appsettings.json with
# documentation comments silently broke first install. Strip whole-line
# comments and trailing commas before parsing instead of weakening the file.
function Read-AppConfig([string]$path) {
    $raw = [IO.File]::ReadAllText($path)
    $kept = ($raw -split "`r?`n") | Where-Object { $_ -notmatch '^\s*//' }
    $text = [regex]::Replace(($kept -join "`n"), ',(\s*[}\]])', '$1')
    return $text | ConvertFrom-Json
}

if (-not (Test-Path $devConfig) -and -not (Test-Path $prodConfig)) {
    if (-not (Test-Path $baseConfig)) { throw "Base configuration not found: $baseConfig" }
    $config = Read-AppConfig $baseConfig

    if (-not $config.ConnectionStrings) {
        $config | Add-Member -NotePropertyName ConnectionStrings -NotePropertyValue ([pscustomobject]@{}) -Force
    }
    $config.ConnectionStrings | Add-Member -NotePropertyName Default -NotePropertyValue 'Server=localhost;Database=DentalLabOs;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;' -Force

    if (-not $config.Jwt) { $config | Add-Member -NotePropertyName Jwt -NotePropertyValue ([pscustomobject]@{}) -Force }
    $config.Jwt | Add-Member -NotePropertyName SigningKey -NotePropertyValue (New-RandomBase64 32) -Force
    $config.Jwt | Add-Member -NotePropertyName Issuer -NotePropertyValue 'dentallab' -Force
    $config.Jwt | Add-Member -NotePropertyName Audience -NotePropertyValue 'dentallab-api' -Force
    $config.Jwt | Add-Member -NotePropertyName AccessMinutes -NotePropertyValue 15 -Force

    if (-not $config.Otp) { $config | Add-Member -NotePropertyName Otp -NotePropertyValue ([pscustomobject]@{}) -Force }
    $config.Otp | Add-Member -NotePropertyName NationalCodePepper -NotePropertyValue (New-RandomBase64 32) -Force
    $config.Otp | Add-Member -NotePropertyName CodePepper -NotePropertyValue (New-RandomBase64 32) -Force

    if (-not $config.DeliveryWebhooks) { $config | Add-Member -NotePropertyName DeliveryWebhooks -NotePropertyValue ([pscustomobject]@{}) -Force }
    $config.DeliveryWebhooks | Add-Member -NotePropertyName Secret -NotePropertyValue (New-RandomBase64 32) -Force
    $config.DeliveryWebhooks | Add-Member -NotePropertyName MaxSkewSeconds -NotePropertyValue 300 -Force
    $config.DeliveryWebhooks | Add-Member -NotePropertyName MaxBodyBytes -NotePropertyValue 65536 -Force

    if (-not $config.FileStorage) { $config | Add-Member -NotePropertyName FileStorage -NotePropertyValue ([pscustomobject]@{}) -Force }
    $config.FileStorage | Add-Member -NotePropertyName RootPath -NotePropertyValue $filesDir -Force
    if (-not $config.FileStorage.MaxBytes) { $config.FileStorage | Add-Member -NotePropertyName MaxBytes -NotePropertyValue 209715200 -Force }

    if (-not $config.Frontend) { $config | Add-Member -NotePropertyName Frontend -NotePropertyValue ([pscustomobject]@{}) -Force }
    $config.Frontend | Add-Member -NotePropertyName Path -NotePropertyValue '../frontend' -Force

    $config.Serilog = [pscustomobject]@{
        MinimumLevel = [pscustomobject]@{ Default = 'Information'; Override = [pscustomobject]@{ Microsoft = 'Warning'; 'Microsoft.Hosting.Lifetime' = 'Information'; System = 'Warning' } }
        WriteTo = @(
            [pscustomobject]@{ Name = 'Console' },
            [pscustomobject]@{ Name = 'File'; Args = [pscustomobject]@{ path = (Join-Path $logsDir 'dentallab-.log'); retainedFileCountLimit = 14; rollingInterval = 'Day' } }
        )
    }
    $config | ConvertTo-Json -Depth 20 | Set-Content $prodConfig -Encoding UTF8
    $envName = 'Production'
    Write-Host "Created new production configuration at $prodConfig (secrets not logged)."
} elseif (Test-Path $prodConfig) {
    $envName = 'Production'
} else {
    $envName = 'Development'
}

# Upgrade safety: configurations generated before Otp:CodePepper was required must
# receive a fresh pepper before the new API validates options on startup.
foreach ($existingConfigPath in @($devConfig, $prodConfig)) {
    if (-not (Test-Path $existingConfigPath)) { continue }
    try {
        $existingCfg = Get-Content $existingConfigPath -Raw | ConvertFrom-Json
        if ($existingCfg.Otp -and -not [string]::IsNullOrWhiteSpace([string]$existingCfg.Otp.CodePepper)) { continue }
        if (-not $existingCfg.Otp) {
            $existingCfg | Add-Member -NotePropertyName Otp -NotePropertyValue ([pscustomobject]@{}) -Force
        }
        $existingCfg.Otp | Add-Member -NotePropertyName CodePepper -NotePropertyValue (New-RandomBase64 32) -Force
        $existingCfg | ConvertTo-Json -Depth 20 | Set-Content $existingConfigPath -Encoding UTF8
        Write-Host "Updated $existingConfigPath with Otp:CodePepper."
    }
    catch {
        Write-Host "WARNING: could not verify Otp:CodePepper in $existingConfigPath" -ForegroundColor Yellow
    }
}

$env:ASPNETCORE_ENVIRONMENT = $envName
$stopHelper = Join-Path $PSScriptRoot 'Stop-DentalLab.ps1'
if (Test-Path $stopHelper) { & $stopHelper -InstallDir $installRoot }

Write-Host "Applying database migrations ($envName)..."
& $exe --migrate
if ($LASTEXITCODE -ne 0) { throw "Database migration failed with exit code $LASTEXITCODE." }

if ($Mode -eq 'StartForeground') {
    Push-Location $appDir
    try { & $exe --contentRoot $appDir --urls $url } finally { Pop-Location }
    return
}

Write-Host 'Starting Morvariz...'
# Bring the optional local model server up with the app (no-op when absent).
$aiLauncher = Join-Path $PSScriptRoot 'Start-LocalAi.ps1'
if (Test-Path $aiLauncher) { . $aiLauncher; Start-LocalAi }
$proc = Start-Process -FilePath $exe -ArgumentList @('--contentRoot', $appDir, '--urls', $url) -WorkingDirectory $appDir -WindowStyle Hidden -PassThru
$deadline = (Get-Date).AddSeconds(120)
$ready = $false
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
    try {
        $response = Invoke-WebRequest -Uri $health -UseBasicParsing -TimeoutSec 3
        if ($response.StatusCode -eq 200) { $ready = $true; break }
    } catch { }
}
if (-not $ready) {
    throw "Morvariz did not become healthy at $health. Check $logsDir."
}

$info = $null
try { $info = (Invoke-WebRequest -Uri "$url/api/v1/info" -UseBasicParsing -TimeoutSec 5).Content } catch { }
$manifestPath = Join-Path $appDir 'version-manifest.json'
$gitShort = ''
if (Test-Path $manifestPath) {
    try { $gitShort = (Get-Content $manifestPath -Raw | ConvertFrom-Json).gitShort } catch { }
}
$installRecord = [pscustomobject]@{
    product = 'Morvariz'
    installedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    installDir = $installRoot
    dataDir = $dataRoot
    environment = $envName
    version = $Version
    gitShort = $gitShort
    apiUrl = $url
    processId = $proc.Id
}
$installRecord | ConvertTo-Json | Set-Content (Join-Path $installRoot 'install.json') -Encoding UTF8
Write-Host "Morvariz is healthy: $health"
if ($info) { Write-Host "API info: $info" }

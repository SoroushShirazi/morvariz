#Requires -Version 5.1
<#
.SYNOPSIS
  Installs Morvariz for the current Windows user (no administrator rights).

.DESCRIPTION
  Copies the self-contained publish output to
  %LOCALAPPDATA%\Programs\DentalLabOS, keeps the SQL database and uploaded
  files outside the install directory, writes a development-mode config, applies
  EF migrations, and creates Desktop + Start Menu shortcuts.

  This is the local single-user mode: the API runs in the foreground while the
  app is open. It is not a Windows service and needs no admin rights.

  The local SQL Server must be running and reachable with Windows Auth
  (default: localhost, database DentalLabOs_Dev). Use -ConnectionString to
  point at another instance.

.PARAMETER StageDir
  Publish stage containing app\ and frontend\. Defaults to
  deploy/windows/stage; built automatically with Publish.ps1 when missing.

.PARAMETER InstallDir
  Defaults to %LOCALAPPDATA%\Programs\DentalLabOS.

.PARAMETER Port
  Local HTTP port (default 5199).

.PARAMETER Start
  Start the app after installation.

.PARAMETER Rebuild
  Always publish a fresh self-contained build (API + frontend) even when a
  previous stage exists. Use this to install code changes.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/local/Install-Local.ps1 -Start

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/local/Install-Local.ps1 -Rebuild -Start
#>
[CmdletBinding()]
param(
  [string]$StageDir = '',
  [string]$InstallDir = '',
  [string]$DataDir = '',
  [string]$ConnectionString = 'Server=localhost;Database=DentalLabOs_Dev;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;',
  [int]$Port = 5199,
  [switch]$Start,
  [switch]$Rebuild,
  [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'

function Fail([string]$message) {
  Write-Host "ERROR: $message" -ForegroundColor Red
  exit 1
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if ([string]::IsNullOrWhiteSpace($StageDir)) { $StageDir = Join-Path $repoRoot 'deploy/windows/stage' }
if ([string]::IsNullOrWhiteSpace($InstallDir)) { $InstallDir = Join-Path $env:LOCALAPPDATA 'Programs/DentalLabOS' }
if ([string]::IsNullOrWhiteSpace($DataDir)) { $DataDir = Join-Path $env:LOCALAPPDATA 'DentalLabOS/data' }
$appDir = Join-Path $InstallDir 'app'
$feDir = Join-Path $InstallDir 'frontend'
$logDir = Join-Path $DataDir 'logs'
$filesDir = Join-Path $DataDir 'files'
$configPath = Join-Path $appDir 'appsettings.Development.json'
$launcherPath = Join-Path $InstallDir 'Start-DentalLab.ps1'
$iconSource = Join-Path $repoRoot 'deploy/local/assets/dentallab.ico'
$iconTarget = Join-Path $InstallDir 'dentallab.ico'

# --- 1. publish stage ---------------------------------------------------------
if (-not $SkipPublish) {
  $stageReady = (Test-Path (Join-Path $StageDir 'app/DentalLab.Api.exe')) -and
                (Test-Path (Join-Path $StageDir 'frontend/index.html'))
  if ($Rebuild -or -not $stageReady) {
    Write-Host '[1/4] building self-contained application stage...' -ForegroundColor Cyan
    & (Join-Path $repoRoot 'deploy/windows/Publish.ps1') -RepoRoot $repoRoot -StageDir $StageDir
    if ($LASTEXITCODE -ne 0) { Fail 'Publish.ps1 failed.' }
  }
  else {
    Write-Host '[1/4] using existing publish stage (pass -Rebuild to rebuild).' -ForegroundColor Cyan
  }
}
else {
  Write-Host '[1/4] publish skipped (-SkipPublish).' -ForegroundColor Yellow
}

$srcExe = Join-Path $StageDir 'app/DentalLab.Api.exe'
$srcIndex = Join-Path $StageDir 'frontend/index.html'
if (-not (Test-Path $srcExe)) { Fail "publish output missing: $srcExe" }
if (-not (Test-Path $srcIndex)) { Fail "frontend bundle missing: $srcIndex" }

# --- 2. stop an installed instance before replacing files ---------------------
$existing = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
foreach ($conn in $existing) {
  $proc = Get-Process -Id $conn.OwningProcess -ErrorAction SilentlyContinue
  if ($proc -and $proc.Path -and $proc.Path.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase)) {
    Write-Host "  stopping the installed app (pid $($proc.Id))..." -ForegroundColor Yellow
    Stop-Process -Id $proc.Id -Force
    Start-Sleep -Seconds 1
  }
}

# --- 3. copy application + frontend ------------------------------------------
Write-Host '[2/4] installing application files...' -ForegroundColor Cyan
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
New-Item -ItemType Directory -Path $DataDir -Force | Out-Null
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
New-Item -ItemType Directory -Path $filesDir -Force | Out-Null

# Preserve the generated local config across upgrades (it holds the JWT key
# and OTP pepper, and local paths).
$existingConfig = $null
if (Test-Path $configPath) { $existingConfig = Get-Content $configPath -Raw }

Remove-Item -Recurse -Force $appDir -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force $feDir -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $appDir -Force | Out-Null
Copy-Item (Join-Path $StageDir 'app/*') $appDir -Recurse -Force
Copy-Item (Join-Path $StageDir 'frontend') $InstallDir -Recurse -Force

# --- 4. config (generated once, preserved on upgrade) ------------------------
if ($existingConfig) {
  try {
    $parsedConfig = $existingConfig | ConvertFrom-Json
    if (-not $parsedConfig.Otp) {
      $parsedConfig | Add-Member -NotePropertyName Otp -NotePropertyValue ([pscustomobject]@{}) -Force
    }
    if ([string]::IsNullOrWhiteSpace([string]$parsedConfig.Otp.CodePepper)) {
      $migrateRng = New-Object Security.Cryptography.RNGCryptoServiceProvider
      $migrateCodePepperBytes = New-Object byte[] 32
      $migrateRng.GetBytes($migrateCodePepperBytes)
      $migrateRng.Dispose()
      $parsedConfig.Otp | Add-Member -NotePropertyName CodePepper -NotePropertyValue ([Convert]::ToBase64String($migrateCodePepperBytes)) -Force
      $existingConfig = $parsedConfig | ConvertTo-Json -Depth 10
    }
  }
  catch {
    Write-Host '  WARNING: could not parse existing local configuration; preserving as-is.' -ForegroundColor Yellow
  }
  Set-Content -Path $configPath -Value $existingConfig -Encoding UTF8
  Write-Host '  keeping existing local configuration.' -ForegroundColor DarkGray
}
else {
  Write-Host '  generating local configuration...' -ForegroundColor Cyan
  $rng = New-Object Security.Cryptography.RNGCryptoServiceProvider
  $keyBytes = New-Object byte[] 32
  $pepperBytes = New-Object byte[] 32
  $codePepperBytes = New-Object byte[] 32
  $rng.GetBytes($keyBytes)
  $rng.GetBytes($pepperBytes)
  $rng.GetBytes($codePepperBytes)
  $rng.Dispose()
  $config = [ordered]@{
    ConnectionStrings = @{ Default = $ConnectionString }
    Jwt               = @{ SigningKey = [Convert]::ToBase64String($keyBytes) }
    Otp               = @{ NationalCodePepper = [Convert]::ToBase64String($pepperBytes); CodePepper = [Convert]::ToBase64String($codePepperBytes) }
    FileStorage       = @{ RootPath = $filesDir }
    Frontend          = @{ Path = '../frontend' }
    Serilog           = @{
      WriteTo = @(
        @{ Name = 'Console' },
        @{
          Name = 'File'
          Args = @{
            path                  = (Join-Path $logDir 'dentallab-.log')
            rollingInterval       = 'Day'
            retainedFileCountLimit = 14
          }
        }
      )
    }
  }
  $config | ConvertTo-Json -Depth 6 | Set-Content -Path $configPath -Encoding UTF8
}

# --- 5. database + migrations ------------------------------------------------
Write-Host '[3/4] applying database migrations...' -ForegroundColor Cyan
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$installedExe = Join-Path $appDir 'DentalLab.Api.exe'
Push-Location $appDir
try {
  & $installedExe --migrate
  if ($LASTEXITCODE -ne 0) {
    Fail "Migration failed (exit $LASTEXITCODE). Check that SQL Server is running and the connection string is correct."
  }
}
finally { Pop-Location }

# --- 6. launcher + shortcuts -------------------------------------------------
Write-Host '[4/4] creating launcher and shortcuts...' -ForegroundColor Cyan
$launcher = @'
#Requires -Version 5.1
# Starts Morvariz (local, per-user install). No admin rights.
$ErrorActionPreference = 'Stop'
$installDir = $PSScriptRoot
$appDir = Join-Path $installDir 'app'
$exe = Join-Path $appDir 'DentalLab.Api.exe'
$port = '@PORT@'
$url = "http://127.0.0.1:$port"

if (-not (Test-Path $exe)) {
  Write-Host "ERROR: application not found: $exe" -ForegroundColor Red
  Read-Host 'Press Enter to close'
  exit 1
}

$busy = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
if ($busy) {
  try {
    $r = Invoke-WebRequest -Uri "$url/health/ready" -UseBasicParsing -TimeoutSec 3
    if ($r.StatusCode -eq 200) {
      Start-Process $url
      exit 0
    }
  }
  catch { }
  Write-Host "ERROR: port $port is already in use by another program." -ForegroundColor Red
  Read-Host 'Press Enter to close'
  exit 1
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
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

Write-Host "Morvariz: $url" -ForegroundColor Cyan
Write-Host 'Close this window (or Ctrl+C) to stop the app.' -ForegroundColor DarkGray
Push-Location $appDir
try { & $exe --contentRoot $appDir --urls $url }
finally {
  Pop-Location
  Get-Job | Stop-Job -ErrorAction SilentlyContinue
  Get-Job | Remove-Job -Force -ErrorAction SilentlyContinue
}
'@
$launcher = $launcher.Replace('@PORT@', [string]$Port)
Set-Content -Path $launcherPath -Value $launcher -Encoding UTF8

if (Test-Path $iconSource) { Copy-Item $iconSource $iconTarget -Force }
$wsh = New-Object -ComObject WScript.Shell
$icon = $iconTarget
if (-not (Test-Path $icon)) {
  $icon = Join-Path $feDir 'favicon.ico'
  if (-not (Test-Path $icon)) { $icon = "$env:SystemRoot\System32\shell32.dll,13" }
}
foreach ($dir in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) {
  $lnk = Join-Path $dir 'Morvariz (Local).lnk'
  $s = $wsh.CreateShortcut($lnk)
  $s.TargetPath = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
  $s.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$launcherPath`""
  $s.WorkingDirectory = $InstallDir
  $s.IconLocation = $icon
  $s.Description = 'Morvariz local application'
  $s.Save()
}

Write-Host ''
Write-Host 'Morvariz installed for the current user.' -ForegroundColor Green
Write-Host "  install: $InstallDir"
Write-Host "  data:    $DataDir"
Write-Host "  app:     http://127.0.0.1:$Port"
Write-Host '  shortcut: Morvariz (Local) on the Desktop and in the Start Menu'
Write-Host ''
Write-Host 'The SQL database (DentalLabOs_Dev) and uploaded files are preserved by uninstall.' -ForegroundColor DarkGray

if ($Start) {
  Start-Process 'powershell.exe' -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$launcherPath`""
}

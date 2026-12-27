#Requires -Version 5.1
<#
.SYNOPSIS
  Installs Morvariz as a single-lab Windows service.

.DESCRIPTION
  Copies the Publish.ps1 stage output to the install directory, writes
  appsettings.Production.json (operator-supplied connection string, generated
  JWT key, data dirs outside the install dir), applies EF migrations
  (--migrate), registers and starts the DentalLabOs Windows service, and polls
  /health/ready.

  Data (SQL Server database + DataDir file store) is NEVER deleted or reseeded.
  Re-running over an existing install is refused -- uninstall first (or wait for
  the upgrade procedure, which is not implemented yet).

  Must run as Administrator (service registration). No default credentials are
  created: the first operator registers the owner account in the app
  (first-run bootstrap, see DEPLOYMENT_AND_INSTALLATION.md).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Install.ps1 `
    -ConnectionString 'Server=localhost;Database=DentalLabOs;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True'
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory = $true)]
  [string]$ConnectionString,
  [string]$StageDir = '',
  [string]$InstallDir = 'C:\Program Files\DentalLabOS',
  [string]$DataDir = 'C:\ProgramData\DentalLabOS',
  [string]$ServiceName = 'DentalLabOs',
  [string]$Url = 'http://127.0.0.1:5200',
  [string]$HealthUrl = '',
  [string]$PublicUrl = '',
  [string]$Version = '0.4.0',
  [switch]$SkipPrereqs
)

$ErrorActionPreference = 'Stop'

function Fail([string]$message) {
  Write-Host "ERROR: $message" -ForegroundColor Red
  exit 1
}

# Bind URL and client URLs are separate: a server install binds 0.0.0.0, while
# the health probe and the Start Menu shortcut must use loopback.
$bindUri = $null
if (-not [Uri]::TryCreate($Url, [UriKind]::Absolute, [ref]$bindUri)) {
  Fail "invalid -Url: $Url"
}
if ([string]::IsNullOrWhiteSpace($HealthUrl)) { $HealthUrl = "http://127.0.0.1:$($bindUri.Port)" }
if ([string]::IsNullOrWhiteSpace($PublicUrl)) { $PublicUrl = "http://localhost:$($bindUri.Port)" }

if ([string]::IsNullOrWhiteSpace($StageDir)) {
  if ([string]::IsNullOrWhiteSpace($PSScriptRoot)) { Fail 'Cannot determine script directory ($PSScriptRoot is empty). Pass -StageDir explicitly.' }
  $StageDir = Join-Path $PSScriptRoot 'stage'
}

# --- 0. Administrator ---------------------------------------------------------
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
  ).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { Fail 'Install.ps1 must run as Administrator (service registration).' }

$appStage = Join-Path $StageDir 'app'
$feStage = Join-Path $StageDir 'frontend'
if (-not (Test-Path (Join-Path $appStage 'DentalLab.Api.exe'))) {
  Fail "stage app missing: $appStage (run Publish.ps1 first)."
}
if (-not (Test-Path (Join-Path $feStage 'index.html'))) {
  Fail "stage frontend missing: $feStage (run Publish.ps1 first)."
}

$receipt = Join-Path $InstallDir 'install.json'
if (Test-Path $receipt) {
  Fail "existing install detected at $InstallDir (see install.json). Uninstall first -- reinstall-over is refused to protect data."
}

# --- 1. Prerequisites ----------------------------------------------------------
if (-not $SkipPrereqs) {
  Write-Host '[1/6] prerequisite checks...' -ForegroundColor Cyan
  $server = $ConnectionString -replace '(?i).*?(?:Server|Data Source)\s*=\s*([^;]+).*', '$1'
  if ([string]::IsNullOrWhiteSpace($server) -or $server -eq $ConnectionString) { $server = 'localhost' }
  $hostOnly = ($server -split '[,\\]')[0].Trim()
  $port = 1433
  if ($server -match ',(\d+)\s*$') { $port = [int]$Matches[1] }
  if ($server -match '\\') {
    # Named instance (e.g. localhost\SQLEXPRESS): local shared-memory/named-pipe
    # connections do not require TCP 1433. --migrate performs the authoritative
    # connectivity check with the full connection string.
    Write-Host "  named SQL instance detected ($server); skipping TCP port probe."
  }
  else {
    $tcp = New-Object Net.Sockets.TcpClient
    try {
      $iar = $tcp.BeginConnect($hostOnly, $port, $null, $null)
      if (-not $iar.AsyncWaitHandle.WaitOne(5000)) { Fail "SQL Server unreachable at ${hostOnly}:${port} (parsed from connection string). Start SQL Server or fix -ConnectionString. Bypass with -SkipPrereqs." }
      $tcp.EndConnect($iar)
    }
    catch { Fail "SQL Server unreachable at ${hostOnly}:${port}: $($_.Exception.Message). Bypass with -SkipPrereqs." }
    finally { $tcp.Close() }
    Write-Host "  SQL Server reachable at ${hostOnly}:${port}."
  }
  $uri = $bindUri
  $portProbe = New-Object Net.Sockets.TcpClient
  try {
    $iar2 = $portProbe.BeginConnect('127.0.0.1', $uri.Port, $null, $null)
    if ($iar2.AsyncWaitHandle.WaitOne(2000)) { Fail "port $($uri.Port) is already in use (Url=$Url). Choose another -Url." }
  }
  finally { $portProbe.Close() }
  Write-Host "  port $($uri.Port) is free."
}
else { Write-Host '[1/6] prerequisite checks SKIPPED (-SkipPrereqs).' -ForegroundColor Yellow }

# --- 2. Copy files --------------------------------------------------------------
Write-Host '[2/6] copying application files...' -ForegroundColor Cyan
New-Item -ItemType Directory $InstallDir -Force | Out-Null
Copy-Item (Join-Path $appStage '*') $InstallDir -Recurse -Force
$frontendDir = Join-Path $InstallDir 'frontend'
Remove-Item -Recurse -Force $frontendDir -ErrorAction SilentlyContinue
New-Item -ItemType Directory $frontendDir -Force | Out-Null
Copy-Item (Join-Path $feStage '*') $frontendDir -Recurse -Force
$filesDir = Join-Path $DataDir 'files'
New-Item -ItemType Directory $filesDir -Force | Out-Null

# --- 3. Configuration (secrets live here, ACL-locked below) -----------------------
Write-Host '[3/6] writing production configuration...' -ForegroundColor Cyan
$rng = New-Object Security.Cryptography.RNGCryptoServiceProvider
$keyBytes = New-Object byte[] 32
$rng.GetBytes($keyBytes)
$pepperBytes = New-Object byte[] 32
$rng.GetBytes($pepperBytes)
$codePepperBytes = New-Object byte[] 32
$rng.GetBytes($codePepperBytes)
$rng.Dispose()
$jwtKey = [Convert]::ToBase64String($keyBytes)
$otpPepper = [Convert]::ToBase64String($pepperBytes)
$otpCodePepper = [Convert]::ToBase64String($codePepperBytes)
$config = [ordered]@{
  ConnectionStrings = @{ Default = $ConnectionString }
  Jwt               = @{ SigningKey = $jwtKey }
  Otp               = @{ NationalCodePepper = $otpPepper; CodePepper = $otpCodePepper }
  FileStorage       = @{ RootPath = $filesDir }
  Frontend          = @{ Path = $frontendDir }
  Hosting           = @{ WindowsService = $true }
  Kestrel           = @{ EndPoints = @{ Http = @{ Url = $Url } } }
}
$configPath = Join-Path $InstallDir 'appsettings.Production.json'
$config | ConvertTo-Json -Depth 5 | Set-Content -Path $configPath -Encoding UTF8
try {
  $acl = Get-Acl $configPath
  $acl.SetAccessRuleProtection($true, $false)
  foreach ($account in @('SYSTEM', 'Administrators')) {
    $rule = New-Object Security.AccessControl.FileSystemAccessRule(
      $account, 'FullControl', 'Allow')
    $acl.AddAccessRule($rule)
  }
  Set-Acl $configPath $acl
  Write-Host '  ACL locked to SYSTEM + Administrators.'
}
catch { Write-Host '  WARNING: could not lock config ACL -- protect appsettings.Production.json manually.' -ForegroundColor Yellow }

# --- 4. Migrations ----------------------------------------------------------------
Write-Host '[4/6] applying database migrations (--migrate)...' -ForegroundColor Cyan
$exe = Join-Path $InstallDir 'DentalLab.Api.exe'
$env:ASPNETCORE_ENVIRONMENT = 'Production'
Push-Location $InstallDir
try {
  & $exe --migrate
  if ($LASTEXITCODE -ne 0) { Fail "--migrate exited with code $LASTEXITCODE. Fix the database and re-run Install.ps1 (config/files are staged; service not yet created)." }
}
finally { Pop-Location }

# --- 5. Service --------------------------------------------------------------------
Write-Host '[5/6] registering Windows service...' -ForegroundColor Cyan
$existing = (sc.exe query $ServiceName 2>&1) -join "`n"
if ($existing -notmatch 'FAILED 1060') { Fail "service '$ServiceName' already exists. Delete it (sc.exe delete $ServiceName) or use another -ServiceName." }
sc.exe create $ServiceName binPath= "`"$exe`" --contentRoot `"$InstallDir`"" start= auto obj= LocalSystem | Out-Null
if ($LASTEXITCODE -ne 0) { Fail 'sc.exe create failed.' }
sc.exe description $ServiceName 'Morvariz single-lab API + hosted frontend.' | Out-Null
sc.exe start $ServiceName | Out-Null

# --- 6. Health -----------------------------------------------------------------------
Write-Host '[6/6] waiting for /health/ready...' -ForegroundColor Cyan
$readyUri = ($HealthUrl.TrimEnd('/') + '/health/ready')
$deadline = (Get-Date).AddSeconds(120)
$ready = $false
while ((Get-Date) -lt $deadline) {
  try {
    $res = Invoke-WebRequest -Uri $readyUri -UseBasicParsing -TimeoutSec 5
    if ($res.StatusCode -eq 200) { $ready = $true; break }
  }
  catch { Start-Sleep -Seconds 3 }
}
if (-not $ready) { Fail "service started but $readyUri never became ready. Check $InstallDir/logs/ and the Windows event log." }

@{
  version     = $Version
  installedAt = (Get-Date).ToString('o')
  installDir  = $InstallDir
  dataDir     = $DataDir
  serviceName = $ServiceName
  url         = $PublicUrl
  bindUrl     = $Url
} | ConvertTo-Json | Set-Content -Path $receipt -Encoding UTF8

Write-Host ''
Write-Host 'Morvariz installed and healthy.' -ForegroundColor Green
Write-Host "  app:     $PublicUrl  (open in the browser, register the OWNER account -- first-run bootstrap)"
Write-Host "  data:    $DataDir (preserved by Uninstall.ps1)"
Write-Host "  service: $ServiceName (automatic start)"
Write-Host '  SQLite is NOT supported; SQL Server stays operator-managed (back it up).'

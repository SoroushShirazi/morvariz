# Batch108: start the isolated Demo stack for the EXACT current worktree.
# Demo DB (DentalLabOs_Demo) + API + vite. Never Dev/Test/E2E/Production.
# Ports default to :5399/:5390 to avoid the foreign :5173 occupant, the
# Test stack (:5199/:5190) and the E2E stack (:5299/:5290).
# PID ownership: records its own PIDs to $env:TEMP; stop-demo.ps1 stops
# ONLY those PIDs. Never stops foreign processes.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/demo/start-demo.ps1
#   powershell -ExecutionPolicy Bypass -File scripts/demo/start-demo.ps1 -ApiPort 5399 -WebPort 5390

param(
    [int]$ApiPort = 5399,
    [int]$WebPort = 5390,
    [int]$ReadyTimeoutSec = 240
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$frontendDir = Join-Path $repoRoot 'frontend'
if (-not (Test-Path (Join-Path $repoRoot 'src/DentalLab.Api/DentalLab.Api.csproj'))) {
    throw "Not a Morvariz worktree root: $repoRoot"
}
$logDir = Join-Path $env:TEMP 'opencode'
if (-not (Test-Path $logDir)) { New-Item -ItemType Directory -Path $logDir | Out-Null }

# Fail fast: Demo DB must exist and carry the EF history (setup-demo-db.ps1).
$dbCheck = sqlcmd -b -S localhost -E -d DentalLabOs_Demo -h -1 -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM __EFMigrationsHistory;" 2>&1 |
    Where-Object { $_ -match '^\s*\d+\s*$' } | Select-Object -Last 1
if (-not $dbCheck -or [int]$dbCheck.Trim() -lt 1) {
    throw 'DentalLabOs_Demo is missing or unmigrated. Run scripts/demo/setup-demo-db.ps1 first.'
}
Write-Host "Demo DB OK (DentalLabOs_Demo, $($dbCheck.Trim()) migrations)."

foreach ($p in @($ApiPort, $WebPort)) {
    $taken = Get-NetTCPConnection -LocalPort $p -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($taken) { throw "Port $p is already in use (PID $($taken.OwningProcess)). Pick free ports or stop your own stack first." }
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$apiLog = Join-Path $logDir "demo-stack-api-$ApiPort-$stamp.log"
$webLog = Join-Path $logDir "demo-stack-web-$WebPort-$stamp.log"

$jwtKey = if ($env:Jwt__SigningKey) { $env:Jwt__SigningKey } else { 'dev-only-key-NOT-FOR-PRODUCTION-0123456789abcdef' }
$otpPepper = if ($env:Otp__NationalCodePepper) { $env:Otp__NationalCodePepper } else { 'dev-only-pepper-NOT-FOR-PRODUCTION-0123456789abcdef' }
$otpCodePepper = if ($env:Otp__CodePepper) { $env:Otp__CodePepper } else { 'dev-only-otp-pepper-NOT-FOR-PRODUCTION-0123456789abcdef' }

$spawn = @{
    ConnectionStrings__Default = 'Server=localhost;Database=DentalLabOs_Demo;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
    Jwt__SigningKey = $jwtKey
    Otp__NationalCodePepper = $otpPepper
    Otp__CodePepper = $otpCodePepper
    ASPNETCORE_ENVIRONMENT = 'Development'
    E2E_API_URL = "http://127.0.0.1:$ApiPort/api/v1"
    E2E_WEB_PORT = "$WebPort"
}
$saved = @{}
foreach ($k in $spawn.Keys) {
    $saved[$k] = if (Test-Path "env:$k") { (Get-Item "env:$k").Value } else { $null }
    Set-Item "env:$k" $spawn[$k]
}

try {
    Write-Host "Starting Demo API (:$ApiPort, DentalLabOs_Demo) ..."
    $apiProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList "run --project src/DentalLab.Api/DentalLab.Api.csproj --no-launch-profile --urls http://127.0.0.1:$ApiPort" `
        -WorkingDirectory $repoRoot -NoNewWindow -PassThru `
        -RedirectStandardOutput $apiLog -RedirectStandardError "$apiLog.err"

    Write-Host "Starting Demo WEB (:$WebPort, proxies to :$ApiPort) ..."
    $webProc = Start-Process -FilePath 'cmd.exe' `
        -ArgumentList '/c', "npx vite --port $WebPort --strictPort --host 127.0.0.1" `
        -WorkingDirectory $frontendDir -NoNewWindow -PassThru `
        -RedirectStandardOutput $webLog -RedirectStandardError "$webLog.err"
} finally {
    foreach ($k in $saved.Keys) {
        if ($null -eq $saved[$k]) { Remove-Item "env:$k" -ErrorAction SilentlyContinue }
        else { Set-Item "env:$k" $saved[$k] }
    }
}

"{ `"apiPid`": $($apiProc.Id), `"webPid`": $($webProc.Id), `"apiPort`": $ApiPort, `"webPort`": $WebPort, `"db`": `"DentalLabOs_Demo`" }" |
    Out-File (Join-Path $logDir 'demo-stack-pids.json') -Encoding utf8

function Wait-Url([string]$name, [string]$url) {
    $deadline = (Get-Date).AddSeconds($ReadyTimeoutSec)
    while ((Get-Date) -lt $deadline) {
        try {
            $r = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5
            if ($r.StatusCode -lt 500) { Write-Host "$name ready: $url"; return }
        } catch { }
        Start-Sleep -Seconds 3
    }
    throw "$name did not become ready: $url (logs: $apiLog, $webLog)"
}

Wait-Url 'Demo API' "http://127.0.0.1:$ApiPort/api/v1/info"
Wait-Url 'Demo WEB' "http://127.0.0.1:$WebPort/"

Write-Host ''
Write-Host "DEMO UP: WEB=http://127.0.0.1:$WebPort (API :$ApiPort, DentalLabOs_Demo, apiPid $($apiProc.Id), webPid $($webProc.Id))"
Write-Host 'Seed with:  powershell -ExecutionPolicy Bypass -File scripts/demo/seed-demo-data.ps1 -ApiUrl http://127.0.0.1:5399 -WebUrl http://127.0.0.1:5390'
Write-Host 'Stop with:  powershell -ExecutionPolicy Bypass -File scripts/demo/stop-demo.ps1  (only these two PIDs)'

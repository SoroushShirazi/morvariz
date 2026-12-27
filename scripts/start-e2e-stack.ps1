# Batch73 T2: start an isolated E2E stack for the EXACT current worktree.
# Starts API + vite on caller-chosen ports (defaults avoid the foreign :5173
# occupant and the shared :5199 API), waits for readiness, then prints the
# command run-e2e.ps1 needs. Companion to scripts/run-e2e.ps1, which only
# gates and never starts servers. PowerShell 5.1 compatible.
#
# Databases: -Db Test uses DentalLabOs_Test (shared); -Db E2E uses the
# dedicated DentalLabOs_Test_E2E (create it first with setup-e2e-db.ps1).
# Dev (DentalLabOs_Dev) is never an option.
#
# Auth config: dev-only Jwt/Otp keys are supplied via environment (same values
# as appsettings.Development.example.json); real env vars of the same names
# win when already set. Never production credentials. Env vars are set only
# to spawn the two child processes, then restored (see finally block).
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290
#   powershell -ExecutionPolicy Bypass -File scripts/run-e2e.ps1 -ApiUrl http://127.0.0.1:5299 -WebUrl http://127.0.0.1:5290
# Stop when done: Stop-Process -Id <apiPid>,<webPid>  (only these two PIDs).

param(
    [ValidateSet('Test', 'E2E')]
    [string]$Db = 'E2E',
    [int]$ApiPort = 5299,
    [int]$WebPort = 5290,
    [int]$ReadyTimeoutSec = 180
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$frontendDir = Join-Path $repoRoot 'frontend'
$logDir = Join-Path $env:TEMP 'opencode'
if (-not (Test-Path $logDir)) { New-Item -ItemType Directory -Path $logDir | Out-Null }

$dbName = if ($Db -eq 'E2E') { 'DentalLabOs_Test_E2E' } else { 'DentalLabOs_Test' }
# Export the target so the Playwright DB guard can verify it against the API's
# actual connection instead of trusting a variable.
$env:E2E_DB_NAME = $dbName
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$apiLog = Join-Path $logDir "e2e-stack-api-$ApiPort-$stamp.log"
$webLog = Join-Path $logDir "e2e-stack-web-$WebPort-$stamp.log"

$jwtKey = if ($env:Jwt__SigningKey) { $env:Jwt__SigningKey } else { 'dev-only-key-NOT-FOR-PRODUCTION-0123456789abcdef' }
$otpPepper = if ($env:Otp__NationalCodePepper) { $env:Otp__NationalCodePepper } else { 'dev-only-pepper-NOT-FOR-PRODUCTION-0123456789abcdef' }
$otpCodePepper = if ($env:Otp__CodePepper) { $env:Otp__CodePepper } else { 'dev-only-otp-pepper-NOT-FOR-PRODUCTION-0123456789abcdef' }

# Spawn-scoped environment (children inherit; restored afterwards).
$spawn = @{
    ConnectionStrings__Default = "Server=localhost;Database=$dbName;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
    Jwt__SigningKey = $jwtKey
    Otp__NationalCodePepper = $otpPepper
    Otp__CodePepper = $otpCodePepper
    ASPNETCORE_ENVIRONMENT = 'Development'
    E2E_API_URL = "http://127.0.0.1:$ApiPort/api/v1"
    E2E_WEB_PORT = "$WebPort"
    # Feature 45: deterministic sandbox billing + test-only platform operators.
    Saas__Platform__DevEmailDomain = 'lab.test'
    Saas__Billing__Provider = 'sandbox'
    Saas__Billing__WebhookSecret = 'e2e-only-billing-webhook-secret-0123456789abcdef'
    Saas__Billing__AllowSandboxCompletion = 'true'
    Saas__Billing__AutoSettleRenewals = 'true'
    Saas__Billing__MonitorEnabled = 'false'
}
$saved = @{}
foreach ($k in $spawn.Keys) {
    $saved[$k] = if (Test-Path "env:$k") { (Get-Item "env:$k").Value } else { $null }
    Set-Item "env:$k" $spawn[$k]
}

try {
    Write-Host "Starting API (:$ApiPort, $dbName) ..."
    $apiProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList "run --project src/DentalLab.Api/DentalLab.Api.csproj --no-launch-profile --urls http://127.0.0.1:$ApiPort" `
        -WorkingDirectory $repoRoot -NoNewWindow -PassThru `
        -RedirectStandardOutput $apiLog -RedirectStandardError "$apiLog.err"

    Write-Host "Starting WEB (:$WebPort, proxies to :$ApiPort) ..."
    # npx is a .cmd shim: Start-Process needs cmd.exe as the image (otherwise
    # "%1 is not a valid Win32 application").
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

function Wait-Url([string]$name, [string]$url) {
    $deadline = (Get-Date).AddSeconds($ReadyTimeoutSec)
    while ((Get-Date) -lt $deadline) {
        try {
            $res = Invoke-WebRequest -Uri $url -TimeoutSec 5 -UseBasicParsing
            if ($res.StatusCode -eq 200) { Write-Host "$name ready: $url"; return }
        } catch { Start-Sleep -Seconds 3 }
    }
    Write-Error "$name NOT ready after ${ReadyTimeoutSec}s: $url. Logs: $apiLog, $webLog"
    exit 2
}

Wait-Url 'API' "http://127.0.0.1:$ApiPort/api/v1/info"
Wait-Url 'WEB' "http://127.0.0.1:$WebPort/"

Write-Host ''
Write-Host "STACK UP: API=http://127.0.0.1:$ApiPort ($dbName, pid $($apiProc.Id)) WEB=http://127.0.0.1:$WebPort (pid $($webProc.Id))"
Write-Host 'Run the gate with:'
Write-Host "  powershell -ExecutionPolicy Bypass -File scripts/run-e2e.ps1 -ApiUrl http://127.0.0.1:$ApiPort -WebUrl http://127.0.0.1:$WebPort"
Write-Host "Stop with: Stop-Process -Id $($apiProc.Id),$($webProc.Id)  (only these two PIDs)"

# E2E gate runner (Morvariz, Test DB only).
# Runs the Playwright suites only after the dev servers prove ready, so a
# stale/stopped API or WEB fails fast HERE with a clear message instead of
# cascading into dozens of ECONNREFUSED test failures mid-suite.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/run-e2e.ps1
#   powershell -ExecutionPolicy Bypass -File scripts/run-e2e.ps1 -Project desktop
#   powershell -ExecutionPolicy Bypass -File scripts/run-e2e.ps1 -Project mobile
#   # Batch73: isolated stack on custom ports (see scripts/start-e2e-stack.ps1):
#   powershell -ExecutionPolicy Bypass -File scripts/run-e2e.ps1 -ApiUrl http://127.0.0.1:5299 -WebUrl http://127.0.0.1:5290 -Tag e2e-local
#
# The script never starts or stops servers itself: start API and WEB first,
# e.g. via docs/operations/local-setup.md or scripts/start-e2e-stack.ps1.
# It only gates on their readiness, then runs the suites sequentially with
# per-suite logs.

param(
    [ValidateSet('all', 'desktop', 'mobile')]
    [string]$Project = 'all',
    [int]$ReadyTimeoutSec = 120,
    [string]$ApiUrl = 'http://127.0.0.1:5199',
    [string]$WebUrl = 'http://127.0.0.1:5173',
    [string]$Tag = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$frontendDir = Join-Path $repoRoot 'frontend'
$logDir = Join-Path $env:TEMP 'opencode'
if (-not (Test-Path $logDir)) { New-Item -ItemType Directory -Path $logDir | Out-Null }

function Wait-Ready([string]$name, [string]$url) {
    $deadline = (Get-Date).AddSeconds($ReadyTimeoutSec)
    while ((Get-Date) -lt $deadline) {
        try {
            $res = Invoke-WebRequest -Uri $url -TimeoutSec 5 -UseBasicParsing
            if ($res.StatusCode -eq 200) { Write-Host "$name ready: $url ($($res.StatusCode))"; return }
        } catch { Start-Sleep -Seconds 3 }
    }
    Write-Error "$name NOT ready after ${ReadyTimeoutSec}s: $url. Start the dev servers first (see docs/operations/local-setup.md) and rerun. No tests were executed."
    exit 2
}

Wait-Ready 'API' "$ApiUrl/api/v1/info"
Wait-Ready 'WEB' "$WebUrl/"

$specs = @(
    'e2e/account.spec.ts', 'e2e/auth.spec.ts', 'e2e/billing-journey.spec.ts', 'e2e/cases.spec.ts',
    'e2e/chart-navigation.spec.ts', 'e2e/command-search.spec.ts', 'e2e/confirm-journey.spec.ts',
    'e2e/crm.spec.ts', 'e2e/dashboard.spec.ts', 'e2e/delivery.spec.ts',
    'e2e/dental-chart.spec.ts', 'e2e/design.spec.ts', 'e2e/desk.spec.ts',
    'e2e/display.spec.ts', 'e2e/equipment.spec.ts', 'e2e/errors-i18n.spec.ts',
    'e2e/exceptions.spec.ts', 'e2e/files.spec.ts', 'e2e/finance.spec.ts', 'e2e/finance-window.spec.ts', 'e2e/finance-ledger.spec.ts',
    'e2e/forecast.spec.ts', 'e2e/governance.spec.ts', 'e2e/import.spec.ts', 'e2e/intelligence.spec.ts',
    'e2e/inventory.spec.ts', 'e2e/inventory-paging.spec.ts', 'e2e/landing.spec.ts', 'e2e/leave.spec.ts',
    'e2e/locale.spec.ts', 'e2e/notes.spec.ts', 'e2e/onboarding.spec.ts',
    'e2e/ops.spec.ts', 'e2e/otp.spec.ts', 'e2e/preflight.spec.ts',
    'e2e/procurement.spec.ts', 'e2e/production.spec.ts', 'e2e/pwa.spec.ts',
    'e2e/queue.spec.ts', 'e2e/release.spec.ts', 'e2e/reports.spec.ts', 'e2e/shell.spec.ts',
    'e2e/studio.spec.ts', 'e2e/tasks-triage.spec.ts', 'e2e/timeline.spec.ts', 'e2e/ux-hardening.spec.ts',
    'e2e/workspace.spec.ts'
)
# Serve-only / collaborator probes are excluded from gates by design.

$projects = if ($Project -eq 'all') { @('desktop-1280', 'mobile-390') }
            elseif ($Project -eq 'desktop') { @('desktop-1280') }
            else { @('mobile-390') }

$failed = @()
foreach ($p in $projects) {
    # Long runs can outlive the dev servers (background shells are reaped after
    # ~30 min): re-gate on readiness before EACH project so a dead API/WEB fails
    # fast here instead of cascading into dozens of ECONNREFUSED test failures.
    Wait-Ready 'API' "$ApiUrl/api/v1/info"
    Wait-Ready 'WEB' "$WebUrl/"
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $log = Join-Path $logDir "e2e-$p-$stamp.log"
    Write-Host "=== project $p (log: $log) ==="
    Push-Location $frontendDir
    $env:E2E_API_URL = "$ApiUrl/api/v1"
    $env:E2E_WEB_URL = $WebUrl
    # The fail-closed DB guard refuses without this. The guard cross-checks the
    # database the API is actually connected to, so a wrong value fails safely.
    if (-not $env:E2E_DB_NAME) { $env:E2E_DB_NAME = 'DentalLabOs_Test_E2E' }
    if ($Tag) { $env:E2E_RUN_TAG = $Tag }
    npx playwright test --project=$p @specs > $log 2>&1
    $code = $LASTEXITCODE
    Pop-Location
    "EXIT:$code" >> $log
    try {
        $apiStatus = (Invoke-WebRequest -Uri "$ApiUrl/api/v1/info" -TimeoutSec 5 -UseBasicParsing).StatusCode
    } catch { $apiStatus = 'DOWN' }
    try {
        $webStatus = (Invoke-WebRequest -Uri "$WebUrl/" -TimeoutSec 5 -UseBasicParsing).StatusCode
    } catch { $webStatus = 'DOWN' }
    "SERVERS-AFTER: API=$apiStatus WEB=$webStatus" >> $log
    $tail = Get-Content $log | Select-Object -Last 5
    Write-Host ($tail -join "`n")
    if ($code -ne 0) { $failed += $p }
}

if ($failed.Count -gt 0) {
    Write-Error "E2E FAILED for: $($failed -join ', '). See logs above."
    exit 1
}
Write-Host 'E2E gates green.'

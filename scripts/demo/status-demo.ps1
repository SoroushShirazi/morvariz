# Batch108: Demo status — processes, Demo DB identity, health, LAN URL.
# Read-only: never starts, stops, or writes anything.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/demo/status-demo.ps1
param(
    [int]$ApiPort = 5399,
    [int]$WebPort = 5390
)
$ErrorActionPreference = 'Stop'
Write-Host '=== Demo processes (PID file) ==='
$pidFile = Join-Path (Join-Path $env:TEMP 'opencode') 'demo-stack-pids.json'
if (Test-Path $pidFile) { Get-Content $pidFile -Raw | Write-Host } else { Write-Host 'No Demo PID file.' }
Write-Host '=== Listening sockets ==='
Get-NetTCPConnection -LocalPort $ApiPort, $WebPort -State Listen -ErrorAction SilentlyContinue |
    Select-Object LocalPort, OwningProcess, State | Format-Table -AutoSize | Out-String | Write-Host
Write-Host '=== Demo DB ==='
sqlcmd -b -I -S localhost -E -d DentalLabOs_Demo -h -1 -Q "SET NOCOUNT ON; SELECT 'migrations=' + CAST(COUNT(*) AS NVARCHAR) FROM __EFMigrationsHistory; SELECT 'demoOrgs=' + CAST(COUNT(*) AS NVARCHAR) FROM [org].[Organizations] WHERE LegalName = 'Demo Dental Lab';" 2>&1 | Write-Host
Write-Host '=== Health ==='
foreach ($u in @("http://127.0.0.1:$ApiPort/api/v1/info", "http://127.0.0.1:$WebPort/")) {
    try {
        $r = Invoke-WebRequest -Uri $u -UseBasicParsing -TimeoutSec 8
        Write-Host "OK $($r.StatusCode) $u"
    } catch { Write-Host "FAIL $u : $($_.Exception.Message)" }
}
$lan = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' -and $_.PrefixOrigin -ne 'WellKnown' } | Select-Object -First 1).IPAddress
Write-Host "=== LAN (same Wi-Fi) === http://${lan}:$WebPort  (requires start-mobile-preview.ps1 binding, see OWNER-DEMO-GUIDE.md)"

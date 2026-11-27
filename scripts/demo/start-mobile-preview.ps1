# Batch108: mobile LAN preview. Restarts ONLY the Demo web on 0.0.0.0 so a phone
# on the same Wi-Fi can open the real app; the API stays on loopback (the web
# Same-origin /api proxy serves the phone — the phone never calls localhost).
# Prints the LAN URL + a terminal QR (generated locally via npx; URL never
# leaves the machine). Never touches Dev/Test/Prod or foreign processes.
#
# Usage: powershell -ExecutionPolicy Bypass -File scripts/demo/start-mobile-preview.ps1
param(
    [int]$ApiPort = 5399,
    [int]$WebPort = 5391
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$frontendDir = Join-Path $repoRoot 'frontend'
if (-not (Test-Path (Join-Path $repoRoot 'src/DentalLab.Api/DentalLab.Api.csproj'))) {
    throw "Not a Morvariz worktree root: $repoRoot"
}
$taken = Get-NetTCPConnection -LocalPort $WebPort -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if ($taken) { throw "Port $WebPort in use (PID $($taken.OwningProcess)). Stop it first or pick another -WebPort." }
$apiUp = Get-NetTCPConnection -LocalPort $ApiPort -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $apiUp) { throw "Demo API :$ApiPort is not listening. Run scripts/demo/start-demo.ps1 first." }

$logDir = Join-Path $env:TEMP 'opencode'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$webLog = Join-Path $logDir "demo-mobile-web-$WebPort-$stamp.log"
$env:E2E_API_URL = "http://127.0.0.1:$ApiPort/api/v1"
$env:E2E_WEB_PORT = "$WebPort"
$webProc = Start-Process -FilePath 'cmd.exe' `
    -ArgumentList '/c', "npx vite --port $WebPort --strictPort --host 0.0.0.0" `
    -WorkingDirectory $frontendDir -NoNewWindow -PassThru `
    -RedirectStandardOutput $webLog -RedirectStandardError "$webLog.err"
"{ `"mobileWebPid`": $($webProc.Id), `"webPort`": $WebPort }" |
    Out-File (Join-Path $env:TEMP 'demo-mobile-pid.json') -Encoding utf8

$deadline = (Get-Date).AddSeconds(120)
for (;;) {
    try {
        $r = Invoke-WebRequest -Uri "http://127.0.0.1:$WebPort/" -UseBasicParsing -TimeoutSec 5
        if ($r.StatusCode -lt 500) { break }
    } catch { }
    if ((Get-Date) -gt $deadline) { throw "Mobile web did not become ready (log: $webLog)" }
    Start-Sleep -Seconds 3
}
$lan = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' -and $_.PrefixOrigin -ne 'WellKnown' } | Select-Object -First 1).IPAddress
$url = "http://${lan}:$WebPort"
Write-Host ''
Write-Host "MOBILE PREVIEW: $url  (PID $($webProc.Id), log $webLog)"
Write-Host 'Phone and PC must share the same Wi-Fi. API calls go same-origin through this web server.'
try {
    npx -y qrcode-terminal "$url" 2>$null
} catch {
    Write-Host '(QR unavailable offline — type the URL manually.)'
}
Write-Host "Stop with: Stop-Process -Id $($webProc.Id)"

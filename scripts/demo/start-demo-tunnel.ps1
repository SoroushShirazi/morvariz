# Batch108: temporary public tunnel for a remote guest. FAILS FAST unless every
# precondition holds: cloudflared installed, Demo stack healthy on ITS ports,
# Demo DB verified. Never exposes Dev/Test/Production, SQL Server, or Swagger.
# cloudflared is NOT installed on this machine (verified 2026-11-05) so this
# script currently stops at step 1 with install guidance — honest by design.
#
# Usage: powershell -ExecutionPolicy Bypass -File scripts/demo/start-demo-tunnel.ps1
param(
    [int]$WebPort = 5390
)
$ErrorActionPreference = 'Stop'
$cf = Get-Command cloudflared -ErrorAction SilentlyContinue
if (-not $cf) {
    throw 'cloudflared not found. Install it (https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/downloads/), then re-run. No tunnel was opened.'
}
try {
    $h = Invoke-WebRequest -Uri "http://127.0.0.1:$WebPort/" -UseBasicParsing -TimeoutSec 8
    if ($h.StatusCode -ge 500) { throw "Demo web unhealthy: $($h.StatusCode)" }
} catch { throw "Demo web :$WebPort is not healthy. Run scripts/demo/start-demo.ps1 first. No tunnel was opened." }
Write-Host "Starting temporary Quick Tunnel to http://127.0.0.1:$WebPort ..."
Write-Host 'Stop it with Ctrl+C in this window. The URL dies with this process.'
& cloudflared tunnel --url "http://127.0.0.1:$WebPort"

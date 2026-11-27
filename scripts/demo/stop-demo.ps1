# Batch108: stop ONLY the Demo stack processes recorded by start-demo.ps1.
# Refuses to touch anything else: PIDs are read from $env:TEMP/demo-stack-pids.json
# and each PID's command line is verified to belong to this Demo stack before stopping.
param()

$ErrorActionPreference = 'Stop'
$pidFile = Join-Path (Join-Path $env:TEMP 'opencode') 'demo-stack-pids.json'
if (-not (Test-Path $pidFile)) { Write-Host 'No Demo stack PID file. Nothing to stop.'; exit 0 }

$rec = Get-Content $pidFile -Raw | ConvertFrom-Json
$stopped = @()
foreach ($id in @($rec.apiPid, $rec.webPid)) {
    if (-not $id) { continue }
    $proc = Get-CimInstance Win32_Process -Filter "ProcessId=$id" -ErrorAction SilentlyContinue
    if (-not $proc) { Write-Host "PID $id already gone."; continue }
    $cmd = $proc.CommandLine
    $mine = ($cmd -like '*DentalLab.Api*' -and $cmd -like "*$($rec.apiPort)*") -or
            ($cmd -like '*vite*' -and $cmd -like "*$($rec.webPort)*")
    if (-not $mine) {
        Write-Host "PID $id is NOT this Demo stack ($cmd). Refusing to stop it."
        continue
    }
    Stop-Process -Id $id -Force
    $stopped += $id
    Write-Host "Stopped PID $id."
}
Remove-Item $pidFile -Force -ErrorAction SilentlyContinue
Write-Host "Demo stack stopped: $($stopped -join ', ')"

# Batch108: read-only Demo gate chain. States GO/NO-GO per check, exits 1 on
# any NO-GO. Changes nothing: never starts/stops servers, seeds, or resets.
# Usage: powershell -ExecutionPolicy Bypass -File scripts/demo/validate-demo-environment.ps1
param(
    [int]$ApiPort = 5399,
    [int]$WebPort = 5390
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fail = 0
function Gate([string]$Name, [scriptblock]$Check) {
    try {
        $detail = & $Check
        Write-Host "GO   $Name $detail"
    } catch {
        $script:fail = 1
        Write-Host "NO-GO $Name : $($_.Exception.Message)"
    }
}
Gate 'worktree-root' { if (-not (Test-Path (Join-Path $repoRoot 'src/DentalLab.Api/DentalLab.Api.csproj'))) { throw 'not a Morvariz root' }; return $repoRoot }
Gate 'sqlcmd' { $null = Get-Command sqlcmd -ErrorAction Stop; return 'present' }
Gate 'demo-db-migrated' {
    $n = sqlcmd -b -I -S localhost -E -d DentalLabOs_Demo -h -1 -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM __EFMigrationsHistory;" 2>&1 |
        Where-Object { $_ -match '^\s*\d+\s*$' } | Select-Object -Last 1
    if (-not $n -or [int]$n.Trim() -lt 1) { throw 'missing or unmigrated (run setup-demo-db.ps1)' }
    return "$($n.Trim()) migrations"
}
Gate 'demo-org-seeded' {
    $n = sqlcmd -b -I -S localhost -E -d DentalLabOs_Demo -h -1 -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM [cases].[Cases] WHERE OrgId = (SELECT OrgId FROM [org].[Organizations] WHERE LegalName = 'Demo Dental Lab');" 2>&1 |
        Where-Object { $_ -match '^\s*\d+\s*$' } | Select-Object -Last 1
    if (-not $n -or [int]$n.Trim() -lt 1) { throw 'no demo cases (run seed-demo-data.ps1)' }
    return "$($n.Trim()) demo cases"
}
Gate 'demo-api-healthy' {
    $r = Invoke-WebRequest -Uri "http://127.0.0.1:$ApiPort/api/v1/info" -UseBasicParsing -TimeoutSec 8
    if ($r.StatusCode -ge 500) { throw "status $($r.StatusCode)" }
    return "200 :$ApiPort"
}
Gate 'demo-web-healthy' {
    $r = Invoke-WebRequest -Uri "http://127.0.0.1:$WebPort/" -UseBasicParsing -TimeoutSec 8
    if ($r.StatusCode -ge 500) { throw "status $($r.StatusCode)" }
    return "200 :$WebPort"
}
Gate 'demo-credentials-present' {
    $f = Join-Path $env:TEMP 'demo-credentials.json'
    if (-not (Test-Path $f)) { throw 'missing (run seed-demo-data.ps1)' }
    return $f
}
if ($fail -ne 0) { Write-Host 'VALIDATION: NO-GO'; exit 1 }
Write-Host 'VALIDATION: GO — demo is presentable.'

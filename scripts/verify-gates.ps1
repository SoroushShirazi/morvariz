# Batch95: local verification gates (safe by design).
#
# Runs ONLY local, non-destructive gates against the current worktree:
# restore, build, frontend typecheck, unit tests, architecture tests.
# Integration tests are opt-in (-Integration) because they take minutes and
# need the isolated Test database; E2E suites stay in scripts/run-e2e.ps1.
#
# Never touches Dev or Production. Never deploys, migrates, backs up, or
# restores anything. Exit code is non-zero on the first failing gate.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/verify-gates.ps1
#   powershell -ExecutionPolicy Bypass -File scripts/verify-gates.ps1 -Integration

param(
    [switch]$Integration
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$frontendDir = Join-Path $repoRoot 'frontend'

function Invoke-Gate([string]$name, [scriptblock]$body) {
    Write-Host "=== gate: $name ==="
    & $body
    if ($LASTEXITCODE -ne 0) {
        Write-Error "GATE FAILED: $name (exit $LASTEXITCODE). Stopping — no further gates ran."
        exit 1
    }
    Write-Host "--- gate passed: $name ---"
}

Push-Location $repoRoot
try {
    Invoke-Gate 'dotnet-restore' { dotnet restore DentalLab.slnx }
    Invoke-Gate 'dotnet-build' { dotnet build DentalLab.slnx --no-restore --nologo -v q }
} finally {
    Pop-Location
}

Push-Location $frontendDir
try {
    Invoke-Gate 'tsc-noemit' { npx tsc --noEmit --pretty false }
    Invoke-Gate 'unit-tests' { npm run test:unit }
} finally {
    Pop-Location
}

Push-Location $repoRoot
try {
    Invoke-Gate 'architecture-tests' { dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj --nologo -v q }
    if ($Integration) {
        Invoke-Gate 'integration-tests' { dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --nologo -v q }
    } else {
        Write-Host '=== gate: integration-tests SKIPPED (pass -Integration to run) ==='
    }
} finally {
    Pop-Location
}

Write-Host 'ALL SELECTED GATES GREEN.'

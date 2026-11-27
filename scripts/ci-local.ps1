# CI-LOCAL - reproduce the GitHub Actions pipeline on a workstation, fail fast.
#
# Order mirrors .github/workflows/ci.yml:
#   1. backend restore + Release build (analyzers) + unit + architecture
#   2. integration tests (dedicated local database, never Dev/Test)
#   3. frontend npm ci + verify + vitest + production build
#   4. security: NuGet vulnerable packages (High/Critical) + npm audit --audit-level=high
#   5. dotnet format --verify-no-changes (INFORMATIONAL; the tree does not pass)
#
# Usage (from any directory):
#   powershell -ExecutionPolicy Bypass -File scripts/ci-local.ps1 -FastOnly
#   powershell -ExecutionPolicy Bypass -File scripts/ci-local.ps1
#   powershell -ExecutionPolicy Bypass -File scripts/ci-local.ps1 -SkipIntegration
#
# -FastOnly runs only the backend build + unit + architecture jobs (the fast
# feedback loop). A full run requires local SQL Server (Windows auth) and
# network access for npm audit / NuGet vulnerability data.

[CmdletBinding()]
param(
    [switch]$FastOnly,
    [switch]$SkipIntegration,
    [switch]$SkipFrontend,
    [switch]$SkipSecurity,
    [switch]$SkipFormat,
    [switch]$SkipInstall,
    [string]$SqlServer = 'localhost',
    [string]$IntegrationDbName = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $repoRoot 'artifacts/test-results'
$npm = if ($env:OS -eq 'Windows_NT') { 'npm.cmd' } else { 'npm' }
$exitCode = 0

function Assert-LastExit([string]$Label) {
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed with exit code $LASTEXITCODE."
    }
}

function Write-Step([string]$Text) {
    Write-Host ''
    Write-Host "== $Text ==" -ForegroundColor Cyan
}

try {
    Push-Location $repoRoot

    Write-Host "CI LOCAL - repository: $repoRoot"
    Write-Host "FastOnly=$FastOnly SkipIntegration=$SkipIntegration SkipFrontend=$SkipFrontend SkipSecurity=$SkipSecurity SkipFormat=$SkipFormat"
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'dotnet SDK not found on PATH.' }
    Write-Host "dotnet: $(& dotnet --version)"

    New-Item -ItemType Directory -Force -Path $artifactsRoot | Out-Null

    # ---------------------------------------------------------------- backend
    Write-Step 'Backend: restore'
    dotnet restore DentalLab.slnx
    Assert-LastExit 'dotnet restore'

    Write-Step 'Backend: Release build (analyzers enabled by Directory.Build.props)'
    dotnet build DentalLab.slnx --configuration Release --no-restore
    Assert-LastExit 'dotnet build'

    Write-Step 'Backend: unit tests'
    dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj `
        --configuration Release --no-build --no-restore `
        --logger 'trx;LogFileName=unit.trx' `
        --results-directory (Join-Path $artifactsRoot 'unit')
    Assert-LastExit 'unit tests'

    Write-Step 'Backend: architecture tests'
    dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj `
        --configuration Release --no-build --no-restore `
        --logger 'trx;LogFileName=architecture.trx' `
        --results-directory (Join-Path $artifactsRoot 'architecture')
    Assert-LastExit 'architecture tests'

    if ($FastOnly) {
        Write-Host ''
        Write-Host 'CI LOCAL: PASS (FastOnly: backend build + unit + architecture only)' -ForegroundColor Green
        return
    }

    # ------------------------------------------------------------ integration
    if (-not $SkipIntegration) {
        Write-Step 'Backend: integration tests (dedicated database)'
        if ([string]::IsNullOrWhiteSpace($IntegrationDbName)) {
            $IntegrationDbName = "DentalLabOs_Test_CI_Local_$(Get-Date -Format 'yyyyMMddHHmmss')_$PID"
        }
        if ($env:DentalLab_TestConnection) {
            $connection = $env:DentalLab_TestConnection
            Write-Host 'Using the existing DentalLab_TestConnection environment variable.'
        }
        else {
            $connection = "Server=$SqlServer;Database=$IntegrationDbName;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=60;"
        }
        $redacted = $connection -replace '(?i)(Password|Pwd)=[^;]*', '$1=***'
        Write-Host "DentalLab_TestConnection: $redacted"
        $env:DentalLab_TestConnection = $connection

        dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj `
            --configuration Release --no-build --no-restore `
            --logger 'trx;LogFileName=integration.trx' `
            --results-directory (Join-Path $artifactsRoot 'integration')
        Assert-LastExit 'integration tests'
    }
    else {
        Write-Host 'Integration tests skipped (-SkipIntegration).' -ForegroundColor Yellow
    }

    # --------------------------------------------------------------- frontend
    if (-not $SkipFrontend) {
        if (-not (Get-Command node -ErrorAction SilentlyContinue)) { throw 'Node.js not found on PATH.' }
        Write-Host "node: $(& node --version) / npm: $(& $npm --version)"
        Push-Location (Join-Path $repoRoot 'frontend')
        try {
            if (-not $SkipInstall) {
                Write-Step 'Frontend: npm ci'
                & $npm ci
                Assert-LastExit 'npm ci'
            }
            Write-Step 'Frontend: verify (encoding, i18n, permissions, types)'
            & $npm run verify
            Assert-LastExit 'npm run verify'

            Write-Step 'Frontend: vitest'
            & $npm run test:unit
            Assert-LastExit 'npm run test:unit'

            Write-Step 'Frontend: production build'
            & $npm run build
            Assert-LastExit 'npm run build'
        }
        finally {
            Pop-Location
        }
    }
    else {
        Write-Host 'Frontend checks skipped (-SkipFrontend).' -ForegroundColor Yellow
    }

    # --------------------------------------------------------------- security
    if (-not $SkipSecurity) {
        Write-Step 'Security: NuGet vulnerable packages (fail on High/Critical)'
        $securityDir = Join-Path $repoRoot 'artifacts/security'
        New-Item -ItemType Directory -Force -Path $securityDir | Out-Null
        $nugetReport = Join-Path $securityDir 'nuget-vulnerabilities.json'
        dotnet list DentalLab.slnx package --vulnerable --include-transitive --format json |
            Set-Content -Path $nugetReport -Encoding utf8
        Assert-LastExit 'dotnet list package --vulnerable'

        $report = Get-Content -LiteralPath $nugetReport -Raw | ConvertFrom-Json
        $findings = @()
        foreach ($project in @($report.projects)) {
            foreach ($framework in @($project.frameworks)) {
                foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
                    if (-not $package) { continue }
                    foreach ($vulnerability in @($package.vulnerabilities)) {
                        if (-not $vulnerability) { continue }
                        if ([string]$vulnerability.severity -in @('High', 'Critical')) {
                            $findings += [pscustomobject]@{
                                Package  = $package.id
                                Version  = $package.resolvedVersion
                                Severity = $vulnerability.severity
                                Advisory = $vulnerability.advisoryUrl
                            }
                        }
                    }
                }
            }
        }
        if ($findings.Count -gt 0) {
            $findings | Format-Table -AutoSize | Out-String | Write-Host
            throw "$($findings.Count) High/Critical NuGet vulnerabilities found."
        }
        Write-Host 'No High/Critical NuGet vulnerabilities found.'

        Write-Step 'Security: npm audit (fail on High/Critical)'
        Push-Location (Join-Path $repoRoot 'frontend')
        try {
            & $npm audit --audit-level=high
            Assert-LastExit 'npm audit'
        }
        finally {
            Pop-Location
        }
    }
    else {
        Write-Host 'Security scans skipped (-SkipSecurity).' -ForegroundColor Yellow
    }

    # ----------------------------------------------------------------- format
    if (-not $SkipFormat) {
        Write-Step 'Format: dotnet format --verify-no-changes (informational, non-blocking)'
        $formatDir = Join-Path $repoRoot 'artifacts/format'
        New-Item -ItemType Directory -Force -Path $formatDir | Out-Null
        $formatLog = Join-Path $formatDir 'dotnet-format.log'
        dotnet format DentalLab.slnx --verify-no-changes --no-restore --verbosity minimal 2>&1 |
            Tee-Object -FilePath $formatLog
        $formatExit = $LASTEXITCODE
        if ($formatExit -eq 0) {
            Write-Host 'dotnet format: clean.' -ForegroundColor Green
        }
        else {
            Write-Host "dotnet format: $formatExit (INFORMATIONAL - not a gate; see docs/engineering/ci.md)." -ForegroundColor Yellow
        }
    }
    else {
        Write-Host 'Format check skipped (-SkipFormat).' -ForegroundColor Yellow
    }

    Write-Host ''
    Write-Host 'CI LOCAL: PASS' -ForegroundColor Green
}
catch {
    Write-Host ''
    Write-Host "CI LOCAL: FAIL - $($_.Exception.Message)" -ForegroundColor Red
    $exitCode = 1
}
finally {
    Pop-Location
}

exit $exitCode

# Morvariz development setup (idempotent and non-destructive).
#
# What it does:
#   1. Checks .NET SDK resolution against global.json and reports Node/npm versions.
#   2. Creates the development database ONLY if it does not already exist
#      (reuses scripts/ensure-database.ps1; never drops, resets, or reseeds).
#   3. Applies EF migrations only when explicitly requested for an existing
#      database, or automatically for a database this run just created.
#   4. Copies appsettings.Development.example.json to
#      appsettings.Development.json ONLY if the target does not exist.
#   5. Prints the exact commands to start the API and the web app.
#
# Safety rules:
#   - The database name must start with DentalLabOs_Dev or Morvariz_Platform_Dev.
#   - An existing appsettings.Development.json is never overwritten.
#   - An existing database is never migrated without -ApplyMigrations.
#   - No secret value is ever printed or generated into a tracked file.
#
# Usage (from the repository root):
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1 -ApplyMigrations
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1 -WhatIf
#
# PowerShell 5.1 compatible.

[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$Database = 'DentalLabOs_Dev',
    [string]$Server = 'localhost',
    [switch]$ApplyMigrations,
    [switch]$SkipMigrations,
    [switch]$SkipConfig
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$exampleConfig = Join-Path $repoRoot 'src/DentalLab.Api/appsettings.Development.example.json'
$targetConfig = Join-Path $repoRoot 'src/DentalLab.Api/appsettings.Development.json'
$infraProject = Join-Path $repoRoot 'src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj'
$apiProject = Join-Path $repoRoot 'src/DentalLab.Api/DentalLab.Api.csproj'

function Write-Section([string]$Text) {
    Write-Host ''
    Write-Host "== $Text ==" -ForegroundColor Cyan
}

function Write-Ok([string]$Text) {
    Write-Host "  [OK]   $Text" -ForegroundColor Green
}

function Write-Note([string]$Text) {
    Write-Host "  [NOTE] $Text" -ForegroundColor Yellow
}

function Write-Step([string]$Text) {
    Write-Host "  -> $Text"
}

function Stop-Setup([string]$Message, [string]$Fix) {
    Write-Host ''
    Write-Host "[FAIL] $Message" -ForegroundColor Red
    if ($Fix) { Write-Host "       Fix: $Fix" -ForegroundColor Yellow }
    exit 1
}

function Invoke-Sql([string]$Query, [string]$TargetDatabase) {
    $arguments = @('-S', $Server, '-E', '-l', '5', '-b', '-h', '-1', '-W')
    if ($TargetDatabase) { $arguments += @('-d', $TargetDatabase) }
    $arguments += @('-Q', "SET NOCOUNT ON; $Query")
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $output = & sqlcmd @arguments 2>&1
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $previousPreference
    return [pscustomobject]@{
        ExitCode = $exitCode
        Lines    = @($output | ForEach-Object { "$_".Trim() } | Where-Object { $_ -ne '' })
    }
}

function Test-DatabaseExists {
    $result = Invoke-Sql "SELECT DB_ID(N'$Database');"
    if ($result.ExitCode -ne 0) { return $null }
    $value = @($result.Lines | Select-Object -Last 1)
    if ($value.Count -eq 0) { return $false }
    return ($value[0] -match '^\d+$')
}

function Get-AppliedMigrationCount {
    if (-not (Test-DatabaseExists)) { return $null }
    $result = Invoke-Sql -Query "SELECT COUNT(*) FROM [dbo].[__EFMigrationsHistory];" -TargetDatabase $Database
    if ($result.ExitCode -ne 0) { return $null }
    $value = @($result.Lines | Select-Object -Last 1)
    if ($value.Count -eq 0 -or $value[0] -notmatch '^\d+$') { return $null }
    return [int]$value[0]
}

# ---------------------------------------------------------------------------
# 0. Repository and database-name guard
# ---------------------------------------------------------------------------
Write-Host ''
Write-Host 'Morvariz development setup' -ForegroundColor White
Write-Host "Repository: $repoRoot"

if (-not (Test-Path -LiteralPath (Join-Path $repoRoot 'DentalLab.slnx'))) {
    Stop-Setup "This does not look like the Morvariz repository: DentalLab.slnx is missing." 'Run the script from the repository root (scripts/dev-setup.ps1).'
}

if ($ApplyMigrations -and $SkipMigrations) {
    Stop-Setup '-ApplyMigrations and -SkipMigrations cannot be combined.' 'Choose one, or omit both (existing databases are left untouched).'
}

$allowedPrefixes = @('DentalLabOs_Dev', 'Morvariz_Platform_Dev')
$databaseAllowed = $false
foreach ($prefix in $allowedPrefixes) {
    if ($Database -eq $prefix -or $Database.StartsWith($prefix + '_', [System.StringComparison]::OrdinalIgnoreCase)) {
        $databaseAllowed = $true
        break
    }
}
if (-not $databaseAllowed) {
    Stop-Setup "Refusing to touch database '$Database'." "Use a development database that starts with one of: $($allowedPrefixes -join ', '). This script must never create, migrate, or reset Test/E2E/production databases."
}
if ($Database -notmatch '^[A-Za-z0-9_]+$') {
    Stop-Setup "Database name '$Database' contains unsupported characters." 'Use letters, digits, and underscores only.'
}

# ---------------------------------------------------------------------------
# 1. Toolchain
# ---------------------------------------------------------------------------
Write-Section 'Toolchain'

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    Stop-Setup '.NET SDK was not found on PATH.' 'Install the .NET 10 SDK from https://dotnet.microsoft.com/download and reopen the terminal.'
}

$globalJson = Join-Path $repoRoot 'global.json'
$requestedSdk = $null
$rollForward = $null
if (Test-Path -LiteralPath $globalJson) {
    try {
        $global = Get-Content -LiteralPath $globalJson -Raw | ConvertFrom-Json
        $requestedSdk = [string]$global.sdk.version
        $rollForward = [string]$global.sdk.rollForward
    } catch {
        Stop-Setup "global.json could not be parsed: $($_.Exception.Message)" 'Restore the committed global.json or fix its JSON syntax.'
    }
}

Push-Location $repoRoot
try {
    $dotnetVersionOutput = & dotnet --version 2>&1
    $dotnetVersionExit = $LASTEXITCODE
} finally {
    Pop-Location
}
if ($dotnetVersionExit -ne 0) {
    $detail = (@($dotnetVersionOutput) -join ' ').Trim()
    Stop-Setup "dotnet --version failed: $detail" "Install an SDK that satisfies global.json ($requestedSdk, rollForward=$rollForward). Run 'dotnet --list-sdks' to see what is installed."
}
$resolvedSdk = (@($dotnetVersionOutput | Where-Object { "$_" -match '^\d+\.\d+\.\d+' }) | Select-Object -First 1)
if (-not $resolvedSdk) {
    Stop-Setup "Could not parse the .NET SDK version from dotnet --version." "Run 'dotnet --version' manually and check global.json."
}
$resolvedSdk = "$resolvedSdk".Trim()

if ($requestedSdk) {
    $requestedParts = $requestedSdk.Split('.')
    $resolvedParts = $resolvedSdk.Split('.')
    if ($requestedParts.Length -lt 2 -or $resolvedParts.Length -lt 2 -or
        $requestedParts[0] -ne $resolvedParts[0] -or $requestedParts[1] -ne $resolvedParts[1]) {
        Stop-Setup "Resolved SDK $resolvedSdk does not match global.json ($requestedSdk, rollForward=$rollForward)." "Install the .NET 10 SDK band requested by global.json, or update global.json deliberately. Do not edit the pin just to silence the error."
    }
    if ([version]$resolvedSdk -lt [version]$requestedSdk) {
        Stop-Setup "Resolved SDK $resolvedSdk is older than global.json ($requestedSdk)." "Install SDK $requestedSdk or a later 10.0.x feature band."
    }
    Write-Ok ".NET SDK $resolvedSdk (global.json requests $requestedSdk, rollForward=$rollForward)"
} else {
    Write-Ok ".NET SDK $resolvedSdk (no global.json found)"
}

$node = Get-Command node -ErrorAction SilentlyContinue
if ($node) {
    $nodeOutput = & node --version 2>&1
    $nodeExit = $LASTEXITCODE
    $nodeVersion = (@($nodeOutput | Select-Object -First 1) -join '').Trim()
    if ($nodeExit -eq 0 -and $nodeVersion -match '^v(\d+)\.(\d+)') {
        $nodeMajor = [int]$Matches[1]
        $nodeMinor = [int]$Matches[2]
        $nodeTooOld = ($nodeMajor -lt 20) -or ($nodeMajor -eq 20 -and $nodeMinor -lt 19) -or ($nodeMajor -eq 22 -and $nodeMinor -lt 12)
        if ($nodeTooOld) {
            Write-Note "Node $nodeVersion is older than Vite 7 requires (20.19+ or 22.12+). The API can still run; the web app may not."
        } else {
            Write-Ok "Node $nodeVersion"
        }
    } else {
        Write-Note 'Node is present but its version could not be parsed. The API can still run.'
    }
} else {
    Write-Note 'Node.js was not found on PATH. The API can still run; install Node 20.19+ or 22.12+ for the web app.'
}

$npmCmd = Get-Command npm.cmd -ErrorAction SilentlyContinue
if ($npmCmd) {
    $npmOutput = & npm.cmd --version 2>&1
    $npmExit = $LASTEXITCODE
    $npmVersion = @($npmOutput | Select-Object -First 1)
    if ($npmExit -eq 0 -and $npmVersion) {
        $npmVersion = "$npmVersion".Trim()
        Write-Ok "npm $npmVersion (invoked as npm.cmd so PowerShell execution policy cannot block it)"
    } else {
        Write-Note 'npm.cmd exists but did not return a version. Run npm.cmd --version manually.'
    }
} else {
    Write-Note 'npm.cmd was not found on PATH. Install Node.js (which includes npm) before running the web app.'
}

# ---------------------------------------------------------------------------
# 2. Database (create only if missing)
# ---------------------------------------------------------------------------
Write-Section "Database [$Database] on $Server"

$sqlcmd = Get-Command sqlcmd -ErrorAction SilentlyContinue
if (-not $sqlcmd) {
    Stop-Setup 'sqlcmd was not found on PATH, so database state cannot be verified.' 'Install the SQL Server command-line tools (sqlcmd) and reopen the terminal. See docs/engineering/troubleshooting.md.'
}

$dbExists = Test-DatabaseExists
if ($null -eq $dbExists) {
    Stop-Setup "Could not query SQL Server at '$Server'." 'Start SQL Server, confirm Windows authentication works, and verify the server name. Run: sqlcmd -S localhost -E -Q "SELECT 1".'
}

$createdThisRun = $false
$databaseMissingAtStart = -not $dbExists
if (-not $dbExists) {
    Write-Step "Database does not exist. It will be created (and nothing else will be touched)."
    if ($PSCmdlet.ShouldProcess("database [$Database] on $Server", 'Create if missing')) {
        $previousPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        $createOutput = & "$PSScriptRoot/ensure-database.ps1" -Database $Database -Server $Server 2>&1
        $ErrorActionPreference = $previousPreference
        foreach ($line in @($createOutput)) { if ("$line".Trim()) { Write-Host "     $line" } }

        $dbExists = Test-DatabaseExists
        if (-not $dbExists) {
            Stop-Setup "Database [$Database] was not created." 'Check that the current Windows account can create databases on this SQL Server, then rerun the script. See docs/engineering/troubleshooting.md.'
        }
        $createdThisRun = $true
        Write-Ok "Database [$Database] created with compatibility level 150 (by scripts/ensure-database.ps1)."
    }
} else {
    Write-Ok "Database [$Database] already exists. It will not be created, dropped, or reset."
}

# ---------------------------------------------------------------------------
# 3. Migrations (existing database: explicit flag only)
# ---------------------------------------------------------------------------
Write-Section 'Migrations'

$migrationDir = Join-Path $repoRoot 'src/DentalLab.Infrastructure/Persistence/Migrations'
$sourceMigrations = @()
if (Test-Path -LiteralPath $migrationDir) {
    $sourceMigrations = @(Get-ChildItem -LiteralPath $migrationDir -Filter '*.cs' |
        Where-Object { $_.Name -notlike '*.Designer.cs' -and $_.Name -notlike '*Snapshot.cs' })
}
$appliedCount = Get-AppliedMigrationCount

$shouldMigrate = $false
if (-not $SkipMigrations) {
    if ($createdThisRun -or ($WhatIfPreference -and $databaseMissingAtStart)) {
        $shouldMigrate = $true
    } elseif ($ApplyMigrations) {
        $shouldMigrate = $true
    }
}

if ($SkipMigrations) {
    Write-Note 'Migrations skipped by -SkipMigrations. The database schema was not changed.'
} elseif ($shouldMigrate) {
    $ef = Get-Command dotnet-ef -ErrorAction SilentlyContinue
    $efCheck = $null
    if (-not $ef) {
        $previousPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        $efCheck = & dotnet ef --version 2>&1
        $efExit = $LASTEXITCODE
        $ErrorActionPreference = $previousPreference
        if ($efExit -ne 0) {
            Stop-Setup 'The dotnet-ef tool is not available, so migrations cannot be applied.' 'Install it once: dotnet tool install --global dotnet-ef --version 9.0.10 (then reopen the terminal).'
        }
    }
    if ($null -ne $efCheck) { Write-Step "dotnet-ef: $(@($efCheck | Select-Object -Last 1))" }

    if ($PSCmdlet.ShouldProcess("database [$Database]", 'Apply EF migrations (additive only)')) {
        $connectionString = "Server=$Server;Database=$Database;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
        Write-Step "Applying migrations to [$Database] (no drop, no reseed)..."
        $previousPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        & dotnet ef database update --project $infraProject --startup-project $apiProject --context OperationsDbContext --connection $connectionString 2>&1 |
            ForEach-Object { Write-Host "     $_" }
        $migrationExit = $LASTEXITCODE
        $ErrorActionPreference = $previousPreference
        if ($migrationExit -ne 0) {
            Stop-Setup "EF migrations failed for [$Database]." 'Read the first error above. If the API is running and locking build output, stop it and rerun. See docs/engineering/troubleshooting.md.'
        }
        $appliedCount = Get-AppliedMigrationCount
        Write-Ok "Migration check complete. Applied now: $appliedCount of $($sourceMigrations.Count) in this checkout."
    } elseif ($WhatIfPreference) {
        Write-Note 'Would apply migrations to the newly created database.'
    }
} else {
    if ($null -ne $appliedCount) {
        Write-Ok "Existing database left untouched ($appliedCount migrations applied). Pass -ApplyMigrations to update it."
    } else {
        Write-Note 'Existing database left untouched. Migration history could not be read; pass -ApplyMigrations only after reviewing docs/engineering/local-setup.md.'
    }
}

# ---------------------------------------------------------------------------
# 4. Local configuration (copy only if missing)
# ---------------------------------------------------------------------------
Write-Section 'Local configuration'

if ($SkipConfig) {
    Write-Note 'Configuration copy skipped by -SkipConfig.'
} elseif (-not (Test-Path -LiteralPath $exampleConfig)) {
    Stop-Setup 'appsettings.Development.example.json is missing from src/DentalLab.Api.' 'Restore the committed example file or check out the repository again.'
} elseif (Test-Path -LiteralPath $targetConfig) {
    Write-Ok 'appsettings.Development.json already exists. It was not overwritten.'
} else {
    Write-Step 'Creating appsettings.Development.json from the tracked example (development-only values).'
    if ($PSCmdlet.ShouldProcess($targetConfig, 'Copy the development example config')) {
        Copy-Item -LiteralPath $exampleConfig -Destination $targetConfig -ErrorAction Stop
        Write-Ok 'appsettings.Development.json created. The file is git-ignored and will not be committed.'
    }
}

Write-Note 'The example contains public __DEV_ONLY_REPLACE_ME__ sentinels, not secrets. They are fine for this machine only.'
Write-Note 'Never reuse them in staging or production, and never commit appsettings.Development.json.'

# ---------------------------------------------------------------------------
# 5. Summary
# ---------------------------------------------------------------------------
Write-Section 'Next steps'

if ($WhatIfPreference) {
    Write-Host 'Dry run complete. No files, databases, or schema were changed.' -ForegroundColor Yellow
}

Write-Host '  Terminal 1 - API:'
Write-Host '    dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj'
Write-Host ''
Write-Host '  Terminal 2 - web app:'
Write-Host '    cd frontend'
Write-Host '    npm.cmd install'
Write-Host '    npm.cmd run dev'
Write-Host ''
Write-Host '  Open: http://127.0.0.1:5173'
Write-Host '  Health: http://127.0.0.1:5199/health/live and /health/ready'
Write-Host ''
Write-Host '  First-run journey and troubleshooting:'
Write-Host '    docs/engineering/local-setup.md'
Write-Host '    docs/engineering/troubleshooting.md'
Write-Host ''

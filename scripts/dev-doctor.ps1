# Morvariz development doctor.
#
# Read-only diagnosis of the local developer environment. It never creates,
# migrates, resets, drops, or writes anything. It prints one actionable fix per
# problem and exits non-zero only when a real blocker is present.
#
# Checks:
#   - .NET SDK resolution against global.json (rollForward included)
#   - Node/npm versions and the PowerShell npm.ps1 execution-policy trap
#   - SQL Server reachability, database existence, compatibility level
#   - applied vs source EF migrations (pending migrations)
#   - ports 5199 (API) and 5173 (Vite)
#   - frontend node_modules
#   - required configuration keys and startup-validation ranges
#   - E2E guard prerequisites (warning unless -E2E is passed)
#
# Usage (from the repository root):
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1 -E2E
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-doctor.ps1 -ApiOnly
#
# Exit codes: 0 = no blocker, 1 = at least one blocker.
# PowerShell 5.1 compatible. Never prints secret values.

[CmdletBinding()]
param(
    [string]$Server = 'localhost',
    [string]$Database = 'DentalLabOs_Dev',
    [int]$ApiPort = 5199,
    [int]$WebPort = 5173,
    [switch]$ApiOnly,
    [switch]$E2E
)

$ErrorActionPreference = 'Continue'
$repoRoot = Split-Path -Parent $PSScriptRoot
$script:Results = New-Object System.Collections.ArrayList
$script:ConfigFlat = @{}

function Write-Section([string]$Text) {
    Write-Host ''
    Write-Host "== $Text ==" -ForegroundColor Cyan
}

function Add-Result {
    param(
        [ValidateSet('PASS', 'WARN', 'FAIL')][string]$Status,
        [string]$Title,
        [string]$Detail,
        [string]$Fix
    )
    [void]$script:Results.Add([pscustomobject]@{
        Status = $Status
        Title  = $Title
        Detail = $Detail
        Fix    = $Fix
    })
    $color = switch ($Status) {
        'PASS' { 'Green' }
        'WARN' { 'Yellow' }
        'FAIL' { 'Red' }
    }
    Write-Host ("  [{0}] {1} - {2}" -f $Status, $Title, $Detail) -ForegroundColor $color
    if ($Fix) { Write-Host ("         Fix: {0}" -f $Fix) -ForegroundColor DarkGray }
}

function Remove-JsonComments([string]$Text) {
    # ASP.NET Core's JSON configuration provider accepts // comments. Windows
    # PowerShell 5.1's ConvertFrom-Json does not, so strip only comments that
    # are outside JSON strings. This is deliberately small and stateful.
    $builder = New-Object System.Text.StringBuilder
    $inString = $false
    $escaped = $false
    for ($i = 0; $i -lt $Text.Length; $i++) {
        $character = $Text[$i]
        if ($inString) {
            [void]$builder.Append($character)
            if ($escaped) { $escaped = $false }
            elseif ($character -eq '\') { $escaped = $true }
            elseif ($character -eq '"') { $inString = $false }
            continue
        }
        if ($character -eq '"') {
            $inString = $true
            [void]$builder.Append($character)
            continue
        }
        if ($character -eq '/' -and ($i + 1) -lt $Text.Length -and $Text[$i + 1] -eq '/') {
            while ($i -lt $Text.Length -and $Text[$i] -ne "`n") { $i++ }
            if ($i -lt $Text.Length) { [void]$builder.Append("`n") }
            continue
        }
        [void]$builder.Append($character)
    }
    return $builder.ToString()
}

function Add-JsonNode {
    param($Node, [string]$Prefix, [hashtable]$Flat)
    if ($null -eq $Node) { return }
    if ($Node -is [System.Management.Automation.PSCustomObject]) {
        foreach ($property in $Node.PSObject.Properties) {
            $path = if ($Prefix) { "$Prefix`:$($property.Name)" } else { $property.Name }
            Add-JsonNode -Node $property.Value -Prefix $path -Flat $Flat
        }
        return
    }
    if ($Node -is [System.Collections.IEnumerable] -and $Node -isnot [string]) {
        $Flat[$Prefix] = $Node
        return
    }
    $Flat[$Prefix] = $Node
}

function Read-ConfigurationFile {
    param([string]$Path)
    $raw = Get-Content -LiteralPath $Path -Raw
    $clean = Remove-JsonComments $raw
    $object = $clean | ConvertFrom-Json
    $flat = @{}
    Add-JsonNode -Node $object -Prefix '' -Flat $flat
    return $flat
}

function Merge-Configuration {
    param([hashtable]$Target, [hashtable]$Source)
    foreach ($key in $Source.Keys) { $Target[$key] = $Source[$key] }
}

function Get-Setting {
    param([string]$Path)
    $envName = $Path -replace ':', '__'
    $envItem = Get-Item -Path "env:$envName" -ErrorAction SilentlyContinue
    if ($null -ne $envItem) {
        return [pscustomobject]@{ Found = $true; Value = $envItem.Value; Source = "environment ($envName)" }
    }
    if ($script:ConfigFlat.ContainsKey($Path)) {
        return [pscustomobject]@{ Found = $true; Value = $script:ConfigFlat[$Path]; Source = 'configuration file' }
    }
    return [pscustomobject]@{ Found = $false; Value = $null; Source = $null }
}

function Test-DevSentinel {
    param([string]$Value)
    return ($Value -match '__DEV_ONLY|__REPLACE_ME__')
}

function Invoke-Sql {
    param([string]$Query, [string]$TargetDatabase)
    if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
        return [pscustomobject]@{ ExitCode = 127; Lines = @('sqlcmd not found') }
    }
    $arguments = @('-S', $Server, '-E', '-l', '5', '-b', '-h', '-1', '-W')
    if ($TargetDatabase) { $arguments += @('-d', $TargetDatabase) }
    $arguments += @('-Q', "SET NOCOUNT ON; $Query")
    $output = & sqlcmd @arguments 2>&1
    return [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Lines    = @($output | ForEach-Object { "$_".Trim() } | Where-Object { $_ -ne '' })
    }
}

function Get-Scalar {
    param([string]$Query, [string]$TargetDatabase)
    $result = Invoke-Sql -Query $Query -TargetDatabase $TargetDatabase
    if ($result.ExitCode -ne 0) { return $null }
    $value = @($result.Lines | Select-Object -Last 1)
    if ($value.Count -eq 0) { return $null }
    return $value[0]
}

function Test-DatabaseExists {
    $value = Get-Scalar "SELECT DB_ID(N'$Database');"
    if ($null -eq $value) { return $null }
    return ($value -match '^\d+$')
}

function Get-PortOwner {
    param([int]$Port)
    if (Get-Command Get-NetTCPConnection -ErrorAction SilentlyContinue) {
        $connections = @(Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue)
        if ($connections.Count -gt 0) { return [int]$connections[0].OwningProcess }
        return $null
    }
    $lines = & netstat -ano -p tcp 2>$null
    foreach ($line in @($lines)) {
        if ($line -match "^\s*TCP\s+\S+:$Port\s+\S+\s+LISTENING\s+(\d+)\s*$") { return [int]$Matches[1] }
    }
    return $null
}

function Get-ProcessLabel {
    param([int]$ProcessId)
    $process = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
    if ($process) { return "$($process.ProcessName) (PID $ProcessId)" }
    return "PID $ProcessId"
}

function Get-NodeVersion {
    $node = Get-Command node -ErrorAction SilentlyContinue
    if (-not $node) { return $null }
    $rawOutput = & node --version 2>&1
    $nodeExit = $LASTEXITCODE
    $raw = @($rawOutput | Select-Object -First 1)
    if ($nodeExit -ne 0 -or -not $raw -or "$raw" -notmatch '^v(\d+)\.(\d+)\.(\d+)') { return $null }
    return [pscustomobject]@{ Raw = "$raw".Trim(); Major = [int]$Matches[1]; Minor = [int]$Matches[2]; Patch = [int]$Matches[3] }
}

Write-Host ''
Write-Host 'Morvariz dev doctor' -ForegroundColor White
Write-Host "Repository: $repoRoot"
Write-Host "PowerShell: $($PSVersionTable.PSVersion)"
Write-Host "Database:   [$Database] on $Server"
Write-Host "Ports:      API $ApiPort, web $WebPort"

# ---------------------------------------------------------------------------
# Repository shape
# ---------------------------------------------------------------------------
Write-Section 'Repository'

$requiredPaths = @(
    'DentalLab.slnx',
    'global.json',
    'src/DentalLab.Api/DentalLab.Api.csproj',
    'src/DentalLab.Infrastructure/Persistence/Migrations',
    'frontend/package.json',
    'frontend/playwright.config.ts'
)
$missingPaths = @()
foreach ($relative in $requiredPaths) {
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot $relative))) { $missingPaths += $relative }
}
if ($missingPaths.Count -eq 0) {
    Add-Result PASS 'Repository shape' 'required files and folders are present'
} else {
    Add-Result FAIL 'Repository shape' ("missing: " + ($missingPaths -join ', ')) 'Run doctor from the repository root and check out the full tree.'
}

# ---------------------------------------------------------------------------
# .NET SDK / global.json
# ---------------------------------------------------------------------------
Write-Section '.NET SDK'

$globalJsonPath = Join-Path $repoRoot 'global.json'
$requestedSdk = $null
$rollForward = $null
if (Test-Path -LiteralPath $globalJsonPath) {
    try {
        $global = Get-Content -LiteralPath $globalJsonPath -Raw | ConvertFrom-Json
        $requestedSdk = [string]$global.sdk.version
        $rollForward = [string]$global.sdk.rollForward
    } catch {
        Add-Result FAIL 'global.json' "could not be parsed: $($_.Exception.Message)" 'Fix the JSON syntax or restore the committed global.json.'
    }
} else {
    Add-Result FAIL 'global.json' 'missing' 'Restore the committed global.json so every machine resolves the same SDK band.'
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$resolvedSdk = $null
$installedSdks = @()
if (-not $dotnet) {
    Add-Result FAIL '.NET SDK' 'dotnet was not found on PATH' 'Install the .NET 10 SDK from https://dotnet.microsoft.com/download and reopen the terminal.'
} else {
    Push-Location $repoRoot
    try {
        $versionOutput = & dotnet --version 2>&1
        $versionExit = $LASTEXITCODE
        $listOutput = & dotnet --list-sdks 2>&1
    } finally {
        Pop-Location
    }
    $installedSdks = @($listOutput | ForEach-Object { "$_".Trim() } | Where-Object { $_ -match '^\d+\.\d+\.\d+' })
    $resolvedSdk = (@($versionOutput | Where-Object { "$_" -match '^\d+\.\d+\.\d+' }) | Select-Object -First 1)
    if ($resolvedSdk) { $resolvedSdk = "$resolvedSdk".Trim() }

    if ($versionExit -ne 0 -or -not $resolvedSdk) {
        $detail = (@($versionOutput) -join ' ').Trim()
        if (-not $detail) { $detail = 'dotnet --version failed' }
        Add-Result FAIL '.NET SDK resolution' $detail ("Install an SDK that satisfies global.json ($requestedSdk, rollForward=$rollForward). Installed: " + (($installedSdks -join '; ') -replace '\s+\[.*$', '') + '. Run dotnet --list-sdks.')
    } elseif ($requestedSdk) {
        $requestedParts = $requestedSdk.Split('.')
        $resolvedParts = $resolvedSdk.Split('.')
        if ($requestedParts.Length -lt 2 -or $resolvedParts.Length -lt 2 -or
            $requestedParts[0] -ne $resolvedParts[0] -or $requestedParts[1] -ne $resolvedParts[1]) {
            Add-Result FAIL '.NET SDK resolution' "resolved $resolvedSdk but global.json requests $requestedSdk (rollForward=$rollForward)" "Install the .NET 10 SDK band requested by global.json, or update the pin deliberately. Installed: " + (($installedSdks -join '; ') -replace '\s+\[.*$', '')
        } elseif ([version]$resolvedSdk -lt [version]$requestedSdk) {
            Add-Result FAIL '.NET SDK resolution' "resolved $resolvedSdk is older than global.json ($requestedSdk)" 'Install the requested patch or a later 10.0.x feature band.'
        } else {
            Add-Result PASS '.NET SDK resolution' "global.json requests $requestedSdk (rollForward=$rollForward); resolved $resolvedSdk"
        }
    } else {
        Add-Result PASS '.NET SDK resolution' "resolved $resolvedSdk (global.json pin unavailable)"
    }
}

$efOutput = & dotnet ef --version 2>&1
if ($LASTEXITCODE -eq 0) {
    Add-Result PASS 'dotnet-ef tool' "$(@($efOutput | Select-Object -Last 1))"
} else {
    Add-Result WARN 'dotnet-ef tool' 'dotnet ef is not available' 'Install once: dotnet tool install --global dotnet-ef --version 9.0.10. Needed only when applying migrations with scripts/dev-setup.ps1 -ApplyMigrations.'
}

# ---------------------------------------------------------------------------
# Node / npm
# ---------------------------------------------------------------------------
Write-Section 'Node and npm'

$nodeVersion = Get-NodeVersion
if ($null -eq $nodeVersion) {
    $severity = if ($ApiOnly) { 'WARN' } else { 'FAIL' }
    Add-Result $severity 'Node.js' 'node was not found on PATH or did not report a version' 'Install Node.js 20.19+ or 22.12+ from https://nodejs.org, then reopen the terminal. The API can run without it.'
} else {
    $tooOld = ($nodeVersion.Major -lt 20) -or
        ($nodeVersion.Major -eq 20 -and $nodeVersion.Minor -lt 19) -or
        ($nodeVersion.Major -eq 22 -and $nodeVersion.Minor -lt 12)
    if ($tooOld) {
        $severity = if ($ApiOnly) { 'WARN' } else { 'FAIL' }
        Add-Result $severity 'Node.js' "$($nodeVersion.Raw) is too old for Vite 7" 'Install Node.js 20.19+ or 22.12+ (LTS preferred).'
    } elseif ($nodeVersion.Major -eq 21 -or $nodeVersion.Major -eq 23) {
        Add-Result WARN 'Node.js' "$($nodeVersion.Raw) is an odd, end-of-life release" 'Use an even LTS release (20.19+, 22.12+, or newer) for the web toolchain.'
    } else {
        Add-Result PASS 'Node.js' $nodeVersion.Raw
    }
}

$npmCmd = Get-Command npm.cmd -ErrorAction SilentlyContinue
if (-not $npmCmd) {
    $severity = if ($ApiOnly) { 'WARN' } else { 'FAIL' }
    Add-Result $severity 'npm' 'npm.cmd was not found on PATH' 'Install Node.js (which includes npm), then reopen the terminal.'
} else {
    $npmVersion = & npm.cmd --version 2>&1
    $npmExit = $LASTEXITCODE
    $npmVersion = @($npmVersion | Select-Object -First 1)
    if ($npmExit -eq 0 -and "$npmVersion".Trim()) {
        $npmVersion = "$npmVersion".Trim()
        $executionPolicy = Get-ExecutionPolicy
        if ($executionPolicy -eq 'Restricted' -and (Test-Path -LiteralPath (Join-Path (Split-Path (Get-Command node).Source) 'npm.ps1'))) {
            Add-Result WARN 'npm invocation' "npm $npmVersion works as npm.cmd, but npm.ps1 is blocked by ExecutionPolicy=$executionPolicy" 'Use npm.cmd (npm.cmd install, npm.cmd run dev). To allow bare npm in this user scope: Set-ExecutionPolicy -Scope CurrentUser RemoteSigned.'
        } else {
            Add-Result PASS 'npm' "$npmVersion (invoked as npm.cmd)"
        }
    } else {
        Add-Result WARN 'npm' 'npm.cmd exists but did not return a version' 'Run npm.cmd --version manually and check the Node.js installation.'
    }
}

# ---------------------------------------------------------------------------
# SQL Server and database
# ---------------------------------------------------------------------------
Write-Section 'SQL Server and database'

$databaseNameValid = $Database -match '^[A-Za-z0-9_]+$'
if (-not $databaseNameValid) {
    Add-Result FAIL 'Database name' "'$Database' contains characters outside letters, digits, and underscores" 'Pass a real database name. The doctor will not interpolate quotes or punctuation into SQL.'
}

$sqlcmd = Get-Command sqlcmd -ErrorAction SilentlyContinue
$sqlReachable = $false
$dbExists = $null
if (-not $sqlcmd) {
    Add-Result FAIL 'sqlcmd' 'sqlcmd was not found on PATH' 'Install the SQL Server command-line tools (sqlcmd) and reopen the terminal. The setup and doctor scripts need it.'
} else {
    $serverVersion = Get-Scalar "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(64));"
    if ($null -eq $serverVersion) {
        Add-Result FAIL 'SQL Server' "cannot connect to '$Server' with Windows authentication" 'Start SQL Server (Get-Service MSSQL*), confirm the instance name, and test: sqlcmd -S localhost -E -Q "SELECT 1". See docs/engineering/troubleshooting.md.'
    } else {
        $sqlReachable = $true
        Add-Result PASS 'SQL Server' "$serverVersion reachable at '$Server' (Windows authentication)"
    }
}

if ($sqlReachable -and $databaseNameValid) {
    $dbExists = Test-DatabaseExists
    if ($null -eq $dbExists) {
        Add-Result FAIL 'Database query' "could not query database [$Database]" 'Check that the current Windows account can read sys.databases.'
    } elseif (-not $dbExists) {
        Add-Result FAIL "Database [$Database]" 'does not exist' 'Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1. It creates the database only if missing.'
    } else {
        Add-Result PASS "Database [$Database]" 'exists'
        $compat = Get-Scalar "SELECT compatibility_level FROM sys.databases WHERE name = N'$Database';"
        if ($null -eq $compat) {
            Add-Result WARN 'Database compatibility' 'could not read compatibility_level' 'Check permissions on sys.databases.'
        } elseif ($compat -ne '150') {
            Add-Result WARN 'Database compatibility' "compatibility_level=$compat, expected 150 (SQL Server 2019 project standard)" "Run scripts/ensure-database.ps1 -Database $Database to set level 150. It does not drop or reset data."
        } else {
            Add-Result PASS 'Database compatibility' 'compatibility_level=150'
        }

        $migrationDir = Join-Path $repoRoot 'src/DentalLab.Infrastructure/Persistence/Migrations'
        $sourceIds = @()
        if (Test-Path -LiteralPath $migrationDir) {
            $sourceIds = @(Get-ChildItem -LiteralPath $migrationDir -Filter '*.cs' |
                Where-Object { $_.Name -notlike '*.Designer.cs' -and $_.Name -notlike '*Snapshot.cs' } |
                ForEach-Object { $_.BaseName })
        }
        $appliedIds = @()
        $historyResult = Invoke-Sql -Query "SELECT MigrationId FROM [dbo].[__EFMigrationsHistory] ORDER BY MigrationId;" -TargetDatabase $Database
        if ($historyResult.ExitCode -ne 0) {
            Add-Result WARN 'Migration history' '__EFMigrationsHistory is missing or unreadable' 'The database exists but has no migration history. Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1 -ApplyMigrations.'
        } else {
            $appliedIds = @($historyResult.Lines | Where-Object { $_ -match '^\d{14}_' })
        }

        $pending = @($sourceIds | Where-Object { $appliedIds -notcontains $_ })
        $extra = @($appliedIds | Where-Object { $sourceIds -notcontains $_ })
        $migrationDetail = "$($appliedIds.Count) applied / $($sourceIds.Count) in this checkout; $($pending.Count) pending"
        if ($sourceIds.Count -eq 0) {
            Add-Result FAIL 'Migrations' 'no migration source files were found' 'Check out src/DentalLab.Infrastructure/Persistence/Migrations.'
        } elseif ($pending.Count -gt 0) {
            $sample = ($pending | Select-Object -First 3) -join ', '
            if ($pending.Count -gt 3) { $sample += ", ..." }
            Add-Result FAIL 'Migrations' "$migrationDetail ($sample)" "Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1 -ApplyMigrations. Existing data is preserved; migrations are additive in this repository."
        } else {
            Add-Result PASS 'Migrations' $migrationDetail
        }
        if ($extra.Count -gt 0) {
            Add-Result WARN 'Migration history' "$($extra.Count) applied migration(s) are not present in this checkout" 'This usually means the database was migrated from another branch/worktree. Prefer a database dedicated to this worktree, or check out the matching branch.'
        }
    }
}

# ---------------------------------------------------------------------------
# Ports
# ---------------------------------------------------------------------------
Write-Section 'Ports'

function Test-Port {
    param([int]$Port, [string]$Label, [string]$HealthUrl)
    $owner = Get-PortOwner $Port
    if ($null -eq $owner) {
        Add-Result PASS "Port $Port" "free ($Label)"
        return
    }
    $label = Get-ProcessLabel $owner
    if ($HealthUrl) {
        $response = $null
        for ($attempt = 0; $attempt -lt 3 -and $null -eq $response; $attempt++) {
            try {
                $response = Invoke-RestMethod -Uri $HealthUrl -TimeoutSec 2
            } catch {
                if ($attempt -lt 2) { Start-Sleep -Milliseconds 500 }
            }
        }
        if ($response -and $response.service -eq 'DentalLab.Api') {
            $environment = [string]$response.environment
            Add-Result WARN "Port $Port" "in use by a healthy DentalLab.Api ($environment, $label)" 'Reuse that API or stop it before starting another instance. Do not start a second API on the same port.'
            return
        }
    } elseif ($Port -eq $WebPort) {
        $response = $null
        for ($attempt = 0; $attempt -lt 3 -and $null -eq $response; $attempt++) {
            try {
                $response = Invoke-WebRequest -Uri "http://127.0.0.1:$Port/" -TimeoutSec 2 -UseBasicParsing
            } catch {
                if ($attempt -lt 2) { Start-Sleep -Milliseconds 500 }
            }
        }
        if ($response -and $response.StatusCode -eq 200) {
            Add-Result WARN "Port $Port" "in use by a web server ($label)" 'Reuse that dev server or stop it before starting another one. Vite is configured with strictPort, so it will not silently move.'
            return
        }
    }
    Add-Result FAIL "Port $Port" "in use by $label" "Stop the process or start on another port: Get-NetTCPConnection -State Listen -LocalPort $Port | Select OwningProcess; Stop-Process -Id <pid>. Never kill every dotnet process."
}

Test-Port -Port $ApiPort -Label 'API' -HealthUrl "http://127.0.0.1:$ApiPort/api/v1/info"
Test-Port -Port $WebPort -Label 'Vite' -HealthUrl $null

# ---------------------------------------------------------------------------
# Frontend dependencies
# ---------------------------------------------------------------------------
Write-Section 'Frontend dependencies'

if ($ApiOnly) {
    Add-Result PASS 'Frontend dependencies' 'skipped by -ApiOnly'
} else {
    $nodeModules = Join-Path $repoRoot 'frontend/node_modules'
    $vitePackage = Join-Path $nodeModules 'vite/package.json'
    $playwrightPackage = Join-Path $nodeModules '@playwright/test/package.json'
    if (-not (Test-Path -LiteralPath $nodeModules)) {
        Add-Result FAIL 'node_modules' 'missing' 'Run: cd frontend; npm.cmd ci. Use npm.cmd so PowerShell execution policy cannot block npm.ps1.'
    } elseif (-not (Test-Path -LiteralPath $vitePackage)) {
        Add-Result FAIL 'npm packages' 'node_modules exists but vite is missing' 'Run: cd frontend; npm.cmd ci to install the lockfile exactly.'
    } else {
        Add-Result PASS 'node_modules' 'frontend dependencies are installed'
    }
    $script:PlaywrightInstalled = Test-Path -LiteralPath $playwrightPackage
}

# ---------------------------------------------------------------------------
# Configuration
# ---------------------------------------------------------------------------
Write-Section 'Configuration'

$baseConfig = Join-Path $repoRoot 'src/DentalLab.Api/appsettings.json'
$devConfig = Join-Path $repoRoot 'src/DentalLab.Api/appsettings.Development.json'
$configLoaded = $false
if (-not (Test-Path -LiteralPath $baseConfig)) {
    Add-Result FAIL 'appsettings.json' 'missing from src/DentalLab.Api' 'Restore the committed appsettings.json.'
} else {
    try {
        $baseFlat = Read-ConfigurationFile $baseConfig
        Merge-Configuration -Target $script:ConfigFlat -Source $baseFlat
        $configLoaded = $true
    } catch {
        Add-Result FAIL 'appsettings.json' "could not be parsed: $($_.Exception.Message)" 'Fix the JSON syntax. Comments starting with // are supported by ASP.NET Core and by this doctor.'
    }
}

if ($configLoaded) {
    if (Test-Path -LiteralPath $devConfig) {
        try {
            $devFlat = Read-ConfigurationFile $devConfig
            Merge-Configuration -Target $script:ConfigFlat -Source $devFlat
            Add-Result PASS 'appsettings.Development.json' 'present and parsed'
        } catch {
            Add-Result FAIL 'appsettings.Development.json' "could not be parsed: $($_.Exception.Message)" 'Fix the JSON syntax, or delete the file and rerun scripts/dev-setup.ps1 to recreate it from the example. Existing files are never overwritten automatically.'
        }
    } else {
        Add-Result WARN 'appsettings.Development.json' 'missing; relying on environment variables' 'Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts/dev-setup.ps1. It copies the example only when the target is missing.'
    }

    $jwt = Get-Setting 'Jwt:SigningKey'
    if (-not $jwt.Found -or [string]::IsNullOrWhiteSpace([string]$jwt.Value)) {
        Add-Result FAIL 'Jwt:SigningKey' 'missing or empty; the API will refuse to start' 'Run scripts/dev-setup.ps1, or set $env:Jwt__SigningKey to at least 32 characters from a local secret store.'
    } elseif (([string]$jwt.Value).Length -lt 32) {
        Add-Result FAIL 'Jwt:SigningKey' "length $(([string]$jwt.Value).Length), minimum is 32" 'Set a 32+ character key via Jwt__SigningKey. Do not shorten the validation or paste a production key into a tracked file.'
    } elseif (Test-DevSentinel ([string]$jwt.Value)) {
        Add-Result WARN 'Jwt:SigningKey' "development sentinel (length $(([string]$jwt.Value).Length)) - API can boot" 'Expected locally. Replace it from a secret store before staging or production. Rotating it invalidates issued access tokens.'
    } else {
        Add-Result PASS 'Jwt:SigningKey' "configured (length $(([string]$jwt.Value).Length), source: $($jwt.Source))"
    }

    $pepper = Get-Setting 'Otp:NationalCodePepper'
    if (-not $pepper.Found -or [string]::IsNullOrWhiteSpace([string]$pepper.Value)) {
        Add-Result FAIL 'Otp:NationalCodePepper' 'missing or empty; the API will refuse to start' 'Run scripts/dev-setup.ps1, or set $env:Otp__NationalCodePepper to at least 16 characters from a local secret store.'
    } elseif (([string]$pepper.Value).Length -lt 16) {
        Add-Result FAIL 'Otp:NationalCodePepper' "length $(([string]$pepper.Value).Length), minimum is 16" 'Set a 16+ character pepper via Otp__NationalCodePepper.'
    } elseif (Test-DevSentinel ([string]$pepper.Value)) {
        Add-Result WARN 'Otp:NationalCodePepper' "development sentinel (length $(([string]$pepper.Value).Length)) - API can boot" 'Expected locally. Replace it from a secret store before staging or production. Changing it breaks existing national-code lookups.'
    } else {
        Add-Result PASS 'Otp:NationalCodePepper' "configured (length $(([string]$pepper.Value).Length), source: $($pepper.Source))"
    }

    $codePepper = Get-Setting 'Otp:CodePepper'
    if (-not $codePepper.Found -or [string]::IsNullOrWhiteSpace([string]$codePepper.Value)) {
        Add-Result FAIL 'Otp:CodePepper' 'missing or empty; the API will refuse to start' 'Add Otp:CodePepper to appsettings.Development.json (at least 16 characters), or set $env:Otp__CodePepper from a local secret store.'
    } elseif (([string]$codePepper.Value).Length -lt 16) {
        Add-Result FAIL 'Otp:CodePepper' "length $(([string]$codePepper.Value).Length), minimum is 16" 'Set a 16+ character pepper via Otp__CodePepper.'
    } elseif (Test-DevSentinel ([string]$codePepper.Value)) {
        Add-Result WARN 'Otp:CodePepper' "development sentinel (length $(([string]$codePepper.Value).Length)) - API can boot" 'Expected locally. Replace it from a secret store before staging or production. Changing it invalidates pending OTP codes.'
    } else {
        Add-Result PASS 'Otp:CodePepper' "configured (length $(([string]$codePepper.Value).Length), source: $($codePepper.Source))"
    }

    $connection = Get-Setting 'ConnectionStrings:Default'
    if (-not $connection.Found -or [string]::IsNullOrWhiteSpace([string]$connection.Value)) {
        Add-Result FAIL 'ConnectionStrings:Default' 'missing or empty' 'Set it in appsettings.Development.json or $env:ConnectionStrings__Default.'
    } elseif ([string]$connection.Value -notmatch 'Database=') {
        Add-Result WARN 'ConnectionStrings:Default' 'set, but it does not contain Database=' 'Check the connection string format. Server, Database, Trusted_Connection (or credentials), Encrypt, and TrustServerCertificate are expected locally.'
    } else {
        Add-Result PASS 'ConnectionStrings:Default' "configured (source: $($connection.Source))"
    }

    $storage = Get-Setting 'FileStorage:RootPath'
    if (-not $storage.Found -or [string]::IsNullOrWhiteSpace([string]$storage.Value)) {
        Add-Result FAIL 'FileStorage:RootPath' 'missing or empty' 'Set FileStorage:RootPath (default: filestore). The host creates the directory at startup.'
    } else {
        Add-Result PASS 'FileStorage:RootPath' "configured (source: $($storage.Source))"
    }

    $rangeChecks = @(
        @{ Path = 'Jwt:AccessMinutes'; Min = 1; Max = 120 },
        @{ Path = 'Otp:CodeLength'; Min = 4; Max = 10 },
        @{ Path = 'Otp:TtlMinutes'; Min = 1; Max = 30 },
        @{ Path = 'Otp:MaxAttempts'; Min = 1; Max = 10 },
        @{ Path = 'Otp:ResendCooldownSeconds'; Min = 0; Max = 600 },
        @{ Path = 'FileStorage:MaxBytes'; Min = 1; Max = 2147483648 },
        @{ Path = 'Outbox:PollIntervalSeconds'; Min = 1; Max = 60 },
        @{ Path = 'Outbox:BatchSize'; Min = 1; Max = 500 },
        @{ Path = 'Outbox:MaxAttempts'; Min = 1; Max = 50 },
        @{ Path = 'Outbox:MaxDelayMinutes'; Min = 1; Max = 120 },
        @{ Path = 'Jobs:PollIntervalSeconds'; Min = 1; Max = 60 },
        @{ Path = 'Jobs:BatchSize'; Min = 1; Max = 500 },
        @{ Path = 'Jobs:MaxAttempts'; Min = 1; Max = 50 },
        @{ Path = 'Jobs:MaxDelayMinutes'; Min = 1; Max = 120 },
        @{ Path = 'Health:OutboxOverdueMinutes'; Min = 1; Max = 1440 },
        @{ Path = 'Health:MaxOverdueOutboxMessages'; Min = 0; Max = 100000 },
        @{ Path = 'Membership:InvitationTtlDays'; Min = 1; Max = 30 },
        @{ Path = 'DeliveryWebhooks:MaxSkewSeconds'; Min = 30; Max = 3600 },
        @{ Path = 'DeliveryWebhooks:MaxBodyBytes'; Min = 1024; Max = 1048576 },
        @{ Path = 'RateLimit:LoginPerMinute'; Min = 1; Max = 10000 },
        @{ Path = 'RateLimit:RegisterPerMinute'; Min = 1; Max = 10000 },
        @{ Path = 'RateLimit:PartnerPerMinute'; Min = 1; Max = 10000 },
        @{ Path = 'RateLimit:DeliveryWebhookPerMinute'; Min = 1; Max = 100000 }
    )
    $rangeFailures = @()
    foreach ($check in $rangeChecks) {
        $setting = Get-Setting $check.Path
        if (-not $setting.Found -or [string]::IsNullOrWhiteSpace([string]$setting.Value)) { continue }
        $number = 0
        if (-not [int]::TryParse([string]$setting.Value, [ref]$number)) {
            $rangeFailures += "$($check.Path) is not an integer"
        } elseif ($number -lt $check.Min -or $number -gt $check.Max) {
            $rangeFailures += "$($check.Path)=$number is outside $($check.Min)..$($check.Max)"
        }
    }
    if ($rangeFailures.Count -eq 0) {
        Add-Result PASS 'Configuration ranges' 'all startup-validated numeric values are in range'
    } else {
        Add-Result FAIL 'Configuration ranges' ($rangeFailures -join '; ') 'Fix the listed keys in appsettings.Development.json or the matching environment variables. Startup validation would reject them.'
    }

    $allowedHosts = Get-Setting 'AllowedHosts'
    if (-not $allowedHosts.Found -or [string]::IsNullOrWhiteSpace([string]$allowedHosts.Value)) {
        Add-Result WARN 'AllowedHosts' 'not set' 'Local Kestrel still serves loopback, but set AllowedHosts explicitly outside Development.'
    } elseif ([string]$allowedHosts.Value -eq '*') {
        Add-Result WARN 'AllowedHosts' "'*' allows any Host header" 'Fine for local development. Production must list the real host names.'
    } else {
        Add-Result PASS 'AllowedHosts' 'configured'
    }

    $webhookSecret = Get-Setting 'DeliveryWebhooks:Secret'
    if (-not $webhookSecret.Found -or [string]::IsNullOrWhiteSpace([string]$webhookSecret.Value)) {
        Add-Result PASS 'DeliveryWebhooks:Secret' 'empty; provider receipts fail closed (503) until configured'
    } elseif (Test-DevSentinel ([string]$webhookSecret.Value)) {
        Add-Result WARN 'DeliveryWebhooks:Secret' 'still contains a placeholder marker' 'Set the real secret from the deployment secret store before enabling provider receipts.'
    } else {
        Add-Result PASS 'DeliveryWebhooks:Secret' 'configured'
    }

    $smtpProvider = Get-Setting 'Smtp:Provider'
    $smtpProviderValue = if ($smtpProvider.Found) { [string]$smtpProvider.Value } else { '' }
    if ([string]::Equals($smtpProviderValue, 'Smtp', [System.StringComparison]::OrdinalIgnoreCase)) {
        $smtpHost = Get-Setting 'Smtp:Host'
        $smtpFrom = Get-Setting 'Smtp:From'
        if (-not $smtpHost.Found -or [string]::IsNullOrWhiteSpace([string]$smtpHost.Value) -or
            -not $smtpFrom.Found -or [string]::IsNullOrWhiteSpace([string]$smtpFrom.Value)) {
            Add-Result WARN 'Smtp configuration' "Provider=Smtp but Host or From is empty" 'Set Smtp:Host and Smtp:From, or leave Provider empty to use the Development dev-inbox. Delivery fails closed until this is complete.'
        } else {
            Add-Result PASS 'Smtp configuration' 'Provider=Smtp with Host and From set'
        }
    } elseif ([string]::IsNullOrWhiteSpace($smtpProviderValue) -or
        [string]::Equals($smtpProviderValue, 'File', [System.StringComparison]::OrdinalIgnoreCase)) {
        Add-Result PASS 'Smtp configuration' 'file dev-inbox (Development); no real email is sent'
    } else {
        Add-Result WARN 'Smtp configuration' "Provider='$smtpProviderValue' is not Smtp or File" "Use 'Smtp' for real delivery, 'File' for a file inbox, or leave it empty. Other values resolve to the disabled sender."
    }

    $serilogSink = Get-Setting 'Serilog:WriteTo'
    if (-not $serilogSink.Found) {
        Add-Result WARN 'Serilog' 'no WriteTo sinks configured' 'Add Console/File sinks or configure the deployment logger. Without sinks, startup logs may be invisible.'
    } else {
        Add-Result PASS 'Serilog' 'sink configuration present'
    }
}

# ---------------------------------------------------------------------------
# E2E guard prerequisites
# ---------------------------------------------------------------------------
Write-Section 'E2E guard prerequisites'

$e2eSeverity = if ($E2E) { 'FAIL' } else { 'WARN' }
$e2eName = Get-Item -Path 'env:E2E_DB_NAME' -ErrorAction SilentlyContinue
$e2ePattern = '^DentalLabOs_Test_E2E(_[A-Za-z0-9_-]{1,64})?$'
if ($null -eq $e2eName -or [string]::IsNullOrWhiteSpace($e2eName.Value)) {
    Add-Result $e2eSeverity 'E2E_DB_NAME' 'not set (normal for a day-to-day Development run)' 'Only needed for Playwright. Run scripts/setup-e2e-db.ps1, start scripts/start-e2e-stack.ps1 -Db E2E, then set $env:E2E_DB_NAME = ''DentalLabOs_Test_E2E''. Never point E2E at DentalLabOs_Dev.'
} elseif ($e2eName.Value -notmatch $e2ePattern) {
    Add-Result $e2eSeverity 'E2E_DB_NAME' "does not match $e2ePattern" 'Use DentalLabOs_Test_E2E or DentalLabOs_Test_E2E_<tag>. The Playwright guard refuses any other name, including DentalLabOs_Dev and DentalLabOs_Test.'
} else {
    Add-Result PASS 'E2E_DB_NAME' "$($e2eName.Value) matches the isolated-database convention"
    if ($sqlReachable) {
        $e2eExists = Get-Scalar "SELECT DB_ID(N'$($e2eName.Value)');"
        if ($null -eq $e2eExists) {
            Add-Result $e2eSeverity 'E2E database' "could not query [$($e2eName.Value)]" 'Check SQL permissions and the database name.'
        } elseif ($e2eExists -notmatch '^\d+$') {
            Add-Result $e2eSeverity 'E2E database' "[$($e2eName.Value)] does not exist" 'Run: powershell -NoProfile -ExecutionPolicy Bypass -File scripts/setup-e2e-db.ps1'
        } else {
            Add-Result PASS 'E2E database' "[$($e2eName.Value)] exists"
        }
    }
}

$playwrightPackagePath = Join-Path $repoRoot 'frontend/node_modules/@playwright/test/package.json'
if (Test-Path -LiteralPath $playwrightPackagePath) {
    Add-Result PASS 'Playwright package' 'installed'
} else {
    Add-Result $e2eSeverity 'Playwright package' 'not installed under frontend/node_modules' 'Run: cd frontend; npm.cmd ci. E2E cannot start without it.'
}

$chromeCandidates = @(
    (Join-Path $env:ProgramFiles 'Google/Chrome/Application/chrome.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Google/Chrome/Application/chrome.exe'),
    (Join-Path $env:LOCALAPPDATA 'Google/Chrome/Application/chrome.exe')
)
$chromeFound = @($chromeCandidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) }) | Select-Object -First 1
if ($chromeFound) {
    Add-Result PASS 'System Chrome' "found at $chromeFound (playwright.config.ts uses channel 'chrome')"
} else {
    Add-Result $e2eSeverity 'System Chrome' "not found; playwright.config.ts launches channel 'chrome'" 'Install Google Chrome, or run npx playwright install chrome. The bundled Chromium download is not used by this config.'
}

# ---------------------------------------------------------------------------
# Summary
# ---------------------------------------------------------------------------
Write-Section 'Summary'

$passCount = @($script:Results | Where-Object { $_.Status -eq 'PASS' }).Count
$warnCount = @($script:Results | Where-Object { $_.Status -eq 'WARN' }).Count
$failCount = @($script:Results | Where-Object { $_.Status -eq 'FAIL' }).Count

Write-Host ("  {0} passed, {1} warning(s), {2} blocker(s)" -f $passCount, $warnCount, $failCount)
if ($failCount -gt 0) {
    Write-Host ''
    Write-Host '  Blockers to clear before continuing:' -ForegroundColor Red
    foreach ($failure in @($script:Results | Where-Object { $_.Status -eq 'FAIL' })) {
        Write-Host ("    - {0}: {1}" -f $failure.Title, $failure.Detail) -ForegroundColor Red
        if ($failure.Fix) { Write-Host ("      Fix: {0}" -f $failure.Fix) -ForegroundColor DarkGray }
    }
    Write-Host ''
    Write-Host '  Doctor exit code: 1 (blockers present)' -ForegroundColor Red
    exit 1
}

Write-Host ''
Write-Host '  Doctor exit code: 0 (no blockers)' -ForegroundColor Green
if ($warnCount -gt 0) {
    Write-Host '  Warnings are expected for a day-to-day Development run (for example, E2E is not configured).' -ForegroundColor Yellow
}
Write-Host ''
exit 0

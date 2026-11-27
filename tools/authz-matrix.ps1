<#
.SYNOPSIS
    Regenerates the Morvariz API authorization matrix from the running host
    (EndpointDataSource), not from source grep. Emits CSV + Markdown and splices
    the generated inventory into docs/security/authorization-matrix.md.

.DESCRIPTION
    The single source of truth is AuthorizationMatrixTests.BuildMatrix(): a
    WebApplicationFactory boots Program exactly like Kestrel and enumerates every
    route endpoint with its authorization metadata. This script only drives that
    test and formats what it produced, so the document can never drift from code.

    Outputs (gitignored):
      artifacts/authz/authorization-matrix.csv          full matrix (module,name,method,route,posture,authorization,permissions)
      artifacts/authz/authorization-matrix-table.md     Markdown table of the same
      artifacts/authz/authorization-matrix-summary.md   counts + anonymous list + coverage + scope usage

    The block between <!-- BEGIN GENERATED MATRIX --> and
    <!-- END GENERATED MATRIX --> in docs/security/authorization-matrix.md is
    replaced in place; the hand-written findings above/below it are preserved.

.PARAMETER Database
    SQL Server database the real host under test uses. Created via
    scripts/ensure-database.ps1 and migrated with `dotnet run --project
    src/DentalLab.Api -- --migrate`.

.PARAMETER CheckOnly
    Regenerate into the artifact directory and fail if the committed document is
    stale, without writing it. Use in CI.

.EXAMPLE
    ./tools/authz-matrix.ps1
.EXAMPLE
    ./tools/authz-matrix.ps1 -CheckOnly
#>
[CmdletBinding()]
param(
    [string]$Database = 'Morvariz_W1_3_Authz',
    [string]$Server = 'localhost',
    [string]$Configuration = 'Debug',
    [string]$DocPath,
    [string]$ArtifactDir,
    [switch]$SkipBuild,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $DocPath) { $DocPath = Join-Path $repo 'docs/security/authorization-matrix.md' }
if (-not $ArtifactDir) { $ArtifactDir = Join-Path $repo 'artifacts/authz' }
$ArtifactDir = [System.IO.Path]::GetFullPath($ArtifactDir)

$beginMarker = '<!-- BEGIN GENERATED MATRIX -->'
$endMarker = '<!-- END GENERATED MATRIX -->'

function Invoke-Checked {
    param([string]$Label, [scriptblock]$Command)
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$Label failed with exit code $LASTEXITCODE." }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet SDK not found on PATH.'
}
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw 'sqlcmd not found on PATH; it is required to verify the test database.'
}
$dbExists = sqlcmd -S $Server -E -h -1 -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = N'$Database';"
if ("$dbExists".Trim() -ne '1') {
    throw "Database [$Database] does not exist. Run: powershell -NoProfile -File scripts/ensure-database.ps1 -Database $Database" +
          " then: `$env:ConnectionStrings__Default='Server=$Server;Database=$Database;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True' ; dotnet run --project src/DentalLab.Api -- --migrate"
}

Write-Host "Repository : $repo"
Write-Host "Database   : $Database on $Server"
Write-Host "Artifacts  : $ArtifactDir"
Write-Host "Document   : $DocPath"

New-Item -ItemType Directory -Force -Path $ArtifactDir | Out-Null
$env:DentalLab_TestConnection = "Server=$Server;Database=$Database;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
$env:AUTHZ_MATRIX_OUT = $ArtifactDir

$testProject = Join-Path $repo 'tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj'

if (-not $SkipBuild) {
    Write-Host 'Building the integration test project (real host + matrix)...'
    Invoke-Checked 'dotnet build' { dotnet build $testProject -m:1 -c $Configuration -nologo -v minimal }
}

Write-Host 'Enumerating EndpointDataSource through the real host...'
Invoke-Checked 'matrix generation test' {
    dotnet test $testProject --no-build -c $Configuration `
        --filter 'FullyQualifiedName~AuthorizationMatrixTests.GenerateMatrixArtifacts' `
        --logger 'console;verbosity=minimal'
}

$csvPath = Join-Path $ArtifactDir 'authorization-matrix.csv'
$tablePath = Join-Path $ArtifactDir 'authorization-matrix-table.md'
$summaryPath = Join-Path $ArtifactDir 'authorization-matrix-summary.md'
foreach ($path in @($csvPath, $tablePath, $summaryPath)) {
    if (-not (Test-Path $path)) { throw "Expected artifact missing: $path" }
}

$rows = @(Import-Csv $csvPath)
$protected = @($rows | Where-Object { $_.posture -eq 'protected' }).Count
$anonymous = @($rows | Where-Object { $_.posture -ne 'protected' }).Count
$scoped = @($rows | Where-Object { $_.permissions }).Count
$distinctScopes = @($rows | ForEach-Object { if ($_.permissions) { $_.permissions.Split(';') } } | Sort-Object -Unique).Count

Write-Host ("Matrix: {0} method-route pairs, {1} protected, {2} permission-scoped, {3} allowlisted anonymous, {4} distinct scopes." -f `
    $rows.Count, $protected, $scoped, $anonymous, $distinctScopes)

$summary = (Get-Content $summaryPath -Raw).TrimEnd()
$table = (Get-Content $tablePath -Raw).TrimEnd()
$block = @"
$beginMarker
_Generated by the authz-matrix tool from the live EndpointDataSource; do not edit by hand._

$summary

## Full endpoint matrix

$table
$endMarker
"@

if ($CheckOnly) {
    if (-not (Test-Path $DocPath)) { throw "Document not found: $DocPath" }
    $doc = [System.IO.File]::ReadAllText($DocPath)
    $match = [regex]::Match($doc, "(?s)$([regex]::Escape($beginMarker)).*?$([regex]::Escape($endMarker))")
    if (-not $match.Success) { throw "Generated markers not found in $DocPath" }
    $normalize = { param($text) ($text -replace "`r`n", "`n").TrimEnd() }
    if ((& $normalize $match.Value) -ne (& $normalize $block)) {
        throw 'docs/security/authorization-matrix.md is stale. Run tools/authz-matrix.ps1 and commit the result.'
    }
    Write-Host 'Document is up to date.'
    exit 0
}

if (-not (Test-Path $DocPath)) { throw "Document not found: $DocPath" }
$doc = [System.IO.File]::ReadAllText($DocPath)
if (($doc -notmatch [regex]::Escape($beginMarker)) -or ($doc -notmatch [regex]::Escape($endMarker))) {
    throw "Generated markers not found in $DocPath; add $beginMarker ... $endMarker first."
}
$updated = [regex]::Replace(
    $doc,
    "(?s)$([regex]::Escape($beginMarker)).*?$([regex]::Escape($endMarker))",
    [System.Text.RegularExpressions.MatchEvaluator] { param($m) $block })

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($DocPath, $updated, $utf8NoBom)

Write-Host "Wrote $DocPath"
Write-Host "CSV: $csvPath"

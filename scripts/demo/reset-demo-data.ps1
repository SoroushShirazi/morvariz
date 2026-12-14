# Batch108: safe Demo reset. Deletes ONLY the Demo organization and its owned
# synthetic records inside DentalLabOs_Demo. Guards (all enforced):
#  -Database must be exactly 'DentalLabOs_Demo' (any other value throws).
#  - The org must be the seeded 'Demo Dental Lab' (legalName match).
#  - Preview counts print first; without -Force the script prompts for DEMO.
#  - Single transaction: any failure rolls everything back.
# Never touches Dev/Test/Test_E2E/Production. Never truncates blindly.
#
# Usage: powershell -ExecutionPolicy Bypass -File scripts/demo/reset-demo-data.ps1
#        (add -Force for non-interactive runs)

param(
    [string]$Database = 'DentalLabOs_Demo',
    [string]$Server = 'localhost',
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if ($Database -ne 'DentalLabOs_Demo') {
    throw "Refusing: reset target must be DentalLabOs_Demo (got '$Database')."
}

function Invoke-Sql([string]$Query) {
    # -b is load-bearing: without it sqlcmd exits 0 even when the batch
    # raises (silent "success" with a rolled-back transaction).
    # -I enables QUOTED_IDENTIFIER (parse-time requirement for tables with
    # filtered indexes/computed columns; a mid-batch SET cannot satisfy it).
    $out = sqlcmd -b -I -S $Server -E -d $Database -h -1 -Q "SET NOCOUNT ON; $Query" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "SQL failed: $($out -join "`n")" }
    return $out
}

function QN([string]$Schema, [string]$Table) { return "[$Schema].[$Table]" }

# Schema-qualified lookups (domain schemas, never dbo-assumed).
$orgTable = 'org.Organizations'
$orgId = (Invoke-Sql "SELECT CAST(OrgId AS NVARCHAR(50)) FROM [org].[Organizations] WHERE LegalName = 'Demo Dental Lab';" |
    Where-Object { $_ -match '^[0-9a-fA-F-]{36}\s*$' } | Select-Object -First 1)
if (-not $orgId) { throw 'Demo organization not found. Nothing to reset (seed first).' }
$orgId = $orgId.Trim()
Write-Host "Demo org: $orgId"

$preview = Invoke-Sql @"
SELECT 'Cases=' + CAST(COUNT(*) AS NVARCHAR) FROM [cases].[Cases] WHERE OrgId = '$orgId';
SELECT 'Tasks=' + CAST(COUNT(*) AS NVARCHAR) FROM [cases].[ProductionTasks] WHERE OrgId = '$orgId';
SELECT 'Members=' + CAST(COUNT(*) AS NVARCHAR) FROM [identity].[Memberships] WHERE OrgId = '$orgId';
"@
Write-Host ('About to delete (preview): ' + (($preview | Where-Object { $_ -match '=' }) -join ', '))
if (-not $Force) {
    $answer = Read-Host "Type DEMO to delete ONLY this demo org's data"
    if ($answer -ne 'DEMO') { Write-Host 'Aborted.'; exit 0 }
}

$orgTables = Invoke-Sql @"
SELECT QUOTENAME(s.name) + '.' + QUOTENAME(t.name) FROM sys.tables t
INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE t.is_ms_shipped = 0 AND (s.name + '.' + t.name) <> 'org.Organizations'
  AND EXISTS (SELECT 1 FROM sys.columns c WHERE c.object_id = t.object_id AND c.name = 'OrgId');
"@ | Where-Object { $_ -match '\]\.\[' } | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne '' }

$sql = @"
SET QUOTED_IDENTIFIER ON;
BEGIN TRY
BEGIN TRAN;
DECLARE @passes INT = 0, @hit INT = 1;
WHILE @hit > 0 AND @passes < 12
BEGIN
  SET @passes += 1; SET @hit = 0;
"@
foreach ($t in $orgTables) {
    $sql += "  DELETE FROM $t WHERE OrgId = '$orgId'; SET @hit += @@ROWCOUNT;`n"
}
$sql += @"
END;
DELETE FROM [catalog].[PriceListItems] WHERE ListId IN (SELECT ListId FROM [catalog].[PriceLists] WHERE OrgId = '$orgId');
DELETE FROM [identity].[MembershipRoleGrants] WHERE MembershipId IN (SELECT MembershipId FROM [identity].[Memberships] WHERE OrgId = '$orgId');
DELETE FROM [audit].[AuditEvents] WHERE TenantId = '$orgId';
DELETE FROM [org].[Organizations] WHERE OrgId = '$orgId';
COMMIT;
END TRY
BEGIN CATCH
IF @@TRANCOUNT > 0 ROLLBACK;
THROW;
END CATCH;
"@
Invoke-Sql $sql | Out-Null
Write-Host 'Demo org data deleted (transaction committed).'

# Demo-only users: remove iff they hold no memberships anywhere after the wipe.
$wipeUsers = Invoke-Sql @"
SELECT u.UserName FROM [identity].[Users] u
WHERE u.UserName IN ('demo-owner', 'demo-tech')
  AND NOT EXISTS (SELECT 1 FROM [identity].[Memberships] m WHERE m.UserId = u.Id);
"@ | Where-Object { $_ -match '^\s*demo-' } | ForEach-Object { $_.Trim() }
foreach ($u in $wipeUsers) {
    Invoke-Sql "DELETE FROM [identity].[RefreshTokens] WHERE UserId IN (SELECT Id FROM [identity].[Users] WHERE UserName = '$u'); DELETE FROM [identity].[Users] WHERE UserName = '$u';" | Out-Null
    Write-Host "Removed demo user $u."
}
Remove-Item (Join-Path $env:TEMP 'demo-credentials.json') -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:TEMP 'demo-seed-manifest.json') -Force -ErrorAction SilentlyContinue
Write-Host 'RESET DONE: DentalLabOs_Demo holds no Demo-org records. Re-seed with scripts/demo/seed-demo-data.ps1.'


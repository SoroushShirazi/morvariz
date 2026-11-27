<#
.SYNOPSIS
    Static EF query audit for the Morvariz monolith (INITIATIVE 6, Engineer #12).

.DESCRIPTION
    Read-only static analysis over src/. Produces evidence tables (no refactors,
    no speculative fixes):
      1. DbSet inventory (distinct sets in OperationsDbContext).
      2. Eager-load chains: every EF .Include( / .ThenInclude( site + depth.
      3. Every IgnoreQueryFilters site with an OrgId-guard verdict.
      4. Every ToListAsync without Take/Skip/pagination in the request path.
      5. Every raw-SQL site (FromSql / ExecuteSql / SqlQuery).
      6. Loop-await (foreach + awaited query) N+1 candidates.
      7. Store reads materializing without AsNoTracking.

    Verdicts are heuristics over a fixed line window and are labelled as such;
    the runtime suite (QueryAuditTests) is the evidence of record for counts.

    Outputs (gitignored):
      artifacts/query-audit/ignore-query-filters.csv
      artifacts/query-audit/unbounded-lists.csv
      artifacts/query-audit/loop-await.csv
      artifacts/query-audit/raw-sql.csv
      artifacts/query-audit/summary.md

.EXAMPLE
    ./tools/query-audit.ps1
.EXAMPLE
    ./tools/query-audit.ps1 -SrcRoot src -OutDir artifacts/query-audit
#>
[CmdletBinding()]
param(
    [string]$SrcRoot = 'src',
    [string]$OutDir = 'artifacts/query-audit'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$src = Join-Path $repo $SrcRoot
if (-not (Test-Path $src)) { throw "Source root not found: $src" }
$out = Join-Path $repo $OutDir
New-Item -ItemType Directory -Force -Path $out | Out-Null

$files = Get-ChildItem -Recurse -Filter *.cs -Path $src | Where-Object {
    $_.FullName -notmatch '[\\/]Migrations[\\/]' -and
    $_.FullName -notmatch '[\\/]obj[\\/]' -and
    $_.FullName -notmatch '[\\/]bin[\\/]'
}
Write-Host "Scanning $($files.Count) source files under $src"

function Get-Relative([string]$full) {
    return $full.Substring($repo.Length + 1)
}

# ---------- 1. DbSet inventory ----------
$ctxPath = Join-Path $src 'DentalLab.Infrastructure/Persistence/OperationsDbContext.cs'
$dbSets = @()
if (Test-Path $ctxPath) {
    $dbSets = Select-String -Path $ctxPath -Pattern 'public DbSet<([^>]+)>\s+(\w+)' -AllMatches |
        ForEach-Object { $_.Matches } |
        ForEach-Object { "$($_.Groups[2].Value):$($_.Groups[1].Value)" } |
        Sort-Object -Unique
}
Write-Host "DbSets (distinct, excl. Identity base): $($dbSets.Count)"

# ---------- 2. Eager-load chains ----------
# EF Include calls look like .Include(x => ...) / .ThenInclude(x => ...).
# Depth = longest run of .ThenInclude continuations after a single .Include
# (a proxy for cartesian-explosion risk; depth 1 = no ThenInclude).
$includeHits = @($files | Select-String -Pattern '\.Include\s*\(' | Where-Object {
    $_.Line -match '=>|\blambda\b'
})
$thenHits = @($files | Select-String -Pattern '\.ThenInclude\s*\(')
$maxDepth = 0
$depthDist = @{}
foreach ($m in $includeHits) {
    $content = [System.IO.File]::ReadAllLines($m.Path)
    $i = $m.LineNumber - 1
    $depth = 1
    for ($j = $i + 1; $j -lt $content.Count; $j++) {
        if ($content[$j] -match '\.ThenInclude\s*\(') { $depth++; continue }
        if ($content[$j] -match '\.[A-Za-z]+Async\s*\(|;') { break }
    }
    if ($depth -gt $maxDepth) { $maxDepth = $depth }
    $key = "depth-$depth"
    $depthDist[$key] = 1 + $(if ($depthDist.ContainsKey($key)) { $depthDist[$key] } else { 0 })
}
Write-Host "EF .Include( sites: $($includeHits.Count); .ThenInclude( sites: $($thenHits.Count); max chain depth: $maxDepth"
if ($maxDepth -eq 0) {
    Write-Host "  (no eager-load Include chains: read model is projection/DTO-based, not navigation-based)"
}
$wordHits = ($files | Select-String -Pattern 'Include' | Measure-Object).Count
Write-Host "Note: 'Include' word hits (DTO query params like IncludeClosed/IncludeInactive/HSTS): $wordHits"

# ---------- 3. IgnoreQueryFilters with OrgId-guard verdict ----------
# Tenant isolation is "explicit guard": stores call IgnoreQueryFilters() and
# must re-apply the OrgId predicate themselves (or be caller-checked by id).
# The verdict inspects the fluent CHAIN (same line + continuation lines up to
# the statement terminator), never neighbouring methods. Known cross-tenant
# readers (outbox relay, job runner, saas billing, delivery, health) are
# classified as system reads and excluded from the REVIEW triage.
$systemReaders = 'Outbox|JobRunner|JobQueue|OutboxRelay|SaasBilling|SaasStores|TenantRegistr|Delivery|HealthChecks|AuditReader|PartnerStores|Webhook'
$ignoreRows = @()
$ignoreMatches = @($files | Select-String -Pattern 'IgnoreQueryFilters\(\)')
foreach ($m in $ignoreMatches) {
    $content = [System.IO.File]::ReadAllLines($m.Path)
    $i = $m.LineNumber - 1
    $rel = Get-Relative $m.Path
    $chain = $m.Line
    for ($j = $i + 1; $j -lt $content.Count -and $j -le $i + 6; $j++) {
        $line = $content[$j]
        $chain += "`n" + $line
        if ($line.TrimEnd() -match ';\s*$') { break }
    }
    $verdict =
        if ($chain -match 'OrgId\s*==') { 'GUARDED(chained-predicate)' }
        elseif ($chain -match 'NextRunAtUtc|NextRunUtc|PruneOlderThan|LegalName\s*==|CreatedAtUtc\s*<') { 'SYSTEM-WIDE(allowed-reader)' }
        elseif ($rel -match $systemReaders) { 'SYSTEM-WIDE(allowed-reader)' }
        elseif ($chain -match 'FirstOrDefaultAsync|SingleOrDefaultAsync|FindAsync|ExecuteDeleteAsync|ExecuteUpdateAsync') { 'CALLER-CHECKED(by-id-read)' }
        elseif ($chain -match '\b(caseId|CaseId|reportId|invoiceId|taskId|assetId|clinicId|movementId|reservationId|scheduleId|lotId|countId|itemId|locationId|issueId|credentialId|requestId|runId|disposalId|changeId|messageId|deliveryId|subscriptionId|tenantId|membershipId|contractId|userId)\b') { 'CALLER-CHECKED(narrowed-by-id)' }
        else { 'REVIEW(no-OrgId-guard)' }
    $ignoreRows += [pscustomobject]@{
        File    = $rel
        Line    = $m.LineNumber
        Verdict = $verdict
        Code    = ($m.Line.Trim())
    }
}
$ignoreRows | Export-Csv (Join-Path $out 'ignore-query-filters.csv') -NoTypeInformation
$guarded = @($ignoreRows | Where-Object { $_.Verdict -like 'GUARDED*' }).Count
$system  = @($ignoreRows | Where-Object { $_.Verdict -like 'SYSTEM-WIDE*' }).Count
$caller = @($ignoreRows | Where-Object { $_.Verdict -like 'CALLER-CHECKED*' }).Count
$review = @($ignoreRows | Where-Object { $_.Verdict -eq 'REVIEW(no-OrgId-guard)' }).Count
Write-Host "IgnoreQueryFilters sites: $($ignoreRows.Count) (guarded=$guarded system-wide=$system caller-checked=$caller review=$review)"

# ---------- 4. ToListAsync without pagination ----------
$listRows = @()
$listMatches = @($files | Select-String -Pattern 'ToListAsync\s*\(')
foreach ($m in $listMatches) {
    # request path = Application services + Infrastructure stores (skip Api DTOs/tests infra)
    $rel = Get-Relative $m.Path
    $content = [System.IO.File]::ReadAllLines($m.Path)
    $i = $m.LineNumber - 1
    $lo = [Math]::Max(0, $i - 15)
    $window = ($content[$lo..$i] -join "`n")
    $bounded = $window -match '\.Take\s*\(|\.Skip\s*\(|pageSize|PageSize|Take\s*\(|cap\b|MaxResults|TOP\b|LIMIT\b|BatchSize|windowDays|days\b'
    if (-not $bounded) {
        $listRows += [pscustomobject]@{
            File = $rel
            Line = $m.LineNumber
            Area = if ($rel -match 'Infrastructure[\\/]\w+[\\/]Stores') { 'store' } else { 'service/other' }
            Code = ($m.Line.Trim())
        }
    }
}
$listRows | Export-Csv (Join-Path $out 'unbounded-lists.csv') -NoTypeInformation
Write-Host "ToListAsync total: $($listMatches.Count); without Take/Skip/page window: $($listRows.Count)"

# ---------- 5. Raw SQL ----------
$rawRows = @($files | Select-String -Pattern 'FromSqlRaw|FromSqlInterpolated|ExecuteSqlRaw|ExecuteSqlInterpolated|SqlQueryRaw|SqlQuery\(' |
    ForEach-Object {
        [pscustomobject]@{ File = (Get-Relative $_.Path); Line = $_.LineNumber; Code = ($_.Line.Trim()) }
    })
$rawRows | Export-Csv (Join-Path $out 'raw-sql.csv') -NoTypeInformation
Write-Host "Raw SQL sites: $($rawRows.Count)"

# ---------- 6. Loop-await N+1 candidates ----------
$loopRows = @()
foreach ($f in $files) {
    # N+1 risk lives in Application services + Infrastructure stores.
    if ($f.FullName -notmatch 'DentalLab\.(Application|Infrastructure)') { continue }
    $content = [System.IO.File]::ReadAllLines($f.FullName)
    for ($i = 0; $i -lt $content.Count; $i++) {
        if ($content[$i] -match '^\s*foreach\s*\(') {
            $hi = [Math]::Min($i + 14, $content.Count - 1)
            $body = ($content[($i + 1)..$hi] -join "`n")
            if ($body -match 'await\s+[\w\.]+\.(GetAsync|List\w*Async|SearchAsync|Count\w*Async|First\w*Async|Single\w*Async|AnyAsync|ToListAsync|ToDetailsAsync|ToSummaryAsync|OnHandAsync|ReservedTotalAsync|PaidTotalAsync|FindActiveByCaseAsync|GetOverrideAsync|GetItemAsync|ListByCaseAsync|ListByOrgAsync|ListByInvoiceAsync)\s*\(') {
                $loopRows += [pscustomobject]@{
                    File    = (Get-Relative $f.FullName)
                    Line    = ($i + 1)
                    Foreach = ($content[$i].Trim())
                    Awaited = (($Matches[0] -replace '\s+', ' ').Trim())
                }
            }
        }
    }
}
$loopRows | Export-Csv (Join-Path $out 'loop-await.csv') -NoTypeInformation
Write-Host "Loop-await (foreach+awaited-query) candidates: $($loopRows.Count)"

# ---------- 7. Store reads without AsNoTracking ----------
$noTrackRows = @()
$storeMatches = @($files | Where-Object { $_.FullName -match 'Stores\.cs$' -or $_.FullName -match '[\\/]Stores[\\/]' } |
    Select-String -Pattern 'ToListAsync\s*\(')
foreach ($m in $storeMatches) {
    $content = [System.IO.File]::ReadAllLines($m.Path)
    $i = $m.LineNumber - 1
    $lo = [Math]::Max(0, $i - 12)
    $window = ($content[$lo..$i] -join "`n")
    if ($window -notmatch 'AsNoTracking\s*\(') {
        $noTrackRows += [pscustomobject]@{
            File = (Get-Relative $m.Path)
            Line = $m.LineNumber
            Code = ($m.Line.Trim())
        }
    }
}
Write-Host "Store ToListAsync w/o AsNoTracking in window: $($noTrackRows.Count) of $($storeMatches.Count)"

# ---------- summary.md ----------
$topLoop = $loopRows | Group-Object File | Sort-Object Count -Descending | Select-Object -First 15
$topIgnore = $ignoreRows | Group-Object File | Sort-Object Count -Descending | Select-Object -First 15
$topList = $listRows | Group-Object File | Sort-Object Count -Descending | Select-Object -First 15
$reviewRows = @($ignoreRows | Where-Object { $_.Verdict -eq 'REVIEW(no-OrgId-guard)' })
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# Query audit -- static summary (evidence, not fixes)')
[void]$sb.AppendLine('')
[void]$sb.AppendLine("_Generated by tools/query-audit.ps1 on $(Get-Date -Format 'yyyy-MM-dd HH:mm') (local time). Heuristic windows documented per section._")
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## Totals')
[void]$sb.AppendLine('')
[void]$sb.AppendLine("| Signal | Count |")
[void]$sb.AppendLine('|---|---|')
[void]$sb.AppendLine("| Distinct DbSets (OperationsDbContext) | $($dbSets.Count) |")
[void]$sb.AppendLine("| EF `.Include(` sites (lambda-shaped) | $($includeHits.Count) |")
[void]$sb.AppendLine("| `.ThenInclude(` sites | $($thenHits.Count) |")
[void]$sb.AppendLine("| Max eager-load chain depth | $maxDepth |")
[void]$sb.AppendLine("| `IgnoreQueryFilters()` sites | $($ignoreRows.Count) |")
[void]$sb.AppendLine("| -- guarded (OrgId predicate same/chained line) | $guarded |")
[void]$sb.AppendLine("| -- system-wide (allowed cross-tenant reader) | $system |")
[void]$sb.AppendLine("| -- caller-checked (by-id read) | $caller |")
[void]$sb.AppendLine("| -- REVIEW (no OrgId guard in window) | $review |")
[void]$sb.AppendLine("| `ToListAsync` total / unbounded-in-window | $($listMatches.Count) / $($listRows.Count) |")
[void]$sb.AppendLine("| Raw SQL sites | $($rawRows.Count) |")
[void]$sb.AppendLine("| Loop-await N+1 candidates | $($loopRows.Count) |")
[void]$sb.AppendLine("| Store `ToListAsync` w/o `AsNoTracking` | $($noTrackRows.Count) |")
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## IgnoreQueryFilters by file (top 15)')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| File | Sites |')
[void]$sb.AppendLine('|---|---|')
foreach ($g in $topIgnore) { [void]$sb.AppendLine("| $($g.Name) | $($g.Count) |") }
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## IgnoreQueryFilters REVIEW sites (no OrgId guard in window)')
[void]$sb.AppendLine('')
if ($reviewRows.Count -eq 0) { [void]$sb.AppendLine('(none)') }
else {
    [void]$sb.AppendLine('| File | Line | Code |')
    [void]$sb.AppendLine('|---|---|---|')
    foreach ($r in $reviewRows) { [void]$sb.AppendLine("| $($r.File) | $($r.Line) | ``$($r.Code)`` |") }
}
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## Loop-await candidates by file (top 15)')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| File | Sites |')
[void]$sb.AppendLine('|---|---|')
foreach ($g in $topLoop) { [void]$sb.AppendLine("| $($g.Name) | $($g.Count) |") }
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## Unbounded ToListAsync by file (top 15)')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| File | Sites |')
[void]$sb.AppendLine('|---|---|')
foreach ($g in $topList) { [void]$sb.AppendLine("| $($g.Name) | $($g.Count) |") }
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## Raw SQL sites')
[void]$sb.AppendLine('')
if ($rawRows.Count -eq 0) { [void]$sb.AppendLine('(none)') }
else {
    [void]$sb.AppendLine('| File | Line | Code |')
    [void]$sb.AppendLine('|---|---|---|')
    foreach ($r in $rawRows) { [void]$sb.AppendLine("| $($r.File) | $($r.Line) | ``$($r.Code)`` |") }
}
[void]$sb.AppendLine('')
[void]$sb.AppendLine('> Full evidence: ignore-query-filters.csv, unbounded-lists.csv, loop-await.csv, raw-sql.csv in this folder.')
[System.IO.File]::WriteAllText((Join-Path $out 'summary.md'), $sb.ToString())
Write-Host "Wrote $out/summary.md + 4 CSVs"

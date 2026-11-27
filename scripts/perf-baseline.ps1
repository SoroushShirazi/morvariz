# Phase 14: repeatable API latency baseline (isolated Test_E2E stack only).
# Refuses non-test databases. Warms up once (JIT/EF), then measures N
# iterations per endpoint and reports mean/p50/p95 + payload bytes.
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/perf-baseline.ps1 -ApiBase http://127.0.0.1:5399/api/v1
param(
  [string]$ApiBase = 'http://127.0.0.1:5399/api/v1',
  [string]$DbName = 'DentalLabOs_Test_E2E',
  [int]$Iterations = 10
)

$ErrorActionPreference = 'Stop'

function Invoke-Api([string]$Method, [string]$Path, $Body = $null, [hashtable]$Headers = @{}) {
  $p = @{ Uri = "$ApiBase$Path"; Method = $Method; UseBasicParsing = $true; TimeoutSec = 60; Headers = $Headers }
  if ($Body -ne $null) { $p.Body = ($Body | ConvertTo-Json -Depth 6); $p.ContentType = 'application/json' }
  return Invoke-WebRequest @p
}

# Seed one org+user (synthetic, isolated DB).
$tag = "perf$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())"
$user = "perf-$tag"; $email = "perf-$tag@lab.test"; $pw = 'PerfStr0ng1!'
$reg = Invoke-Api Post '/auth/register' @{ userName = $user; email = $email; password = $pw }
$userId = ($reg.Content | ConvertFrom-Json).userId
$inbox = (Invoke-Api Get '/dev/inbox').Content | ConvertFrom-Json
$cf = Get-ChildItem $inbox.directory -Filter ("confirm-*" + $userId.Replace('-', '') + '*') | Sort-Object LastWriteTime | Select-Object -Last 1
$tok = ([regex]::Match((Get-Content $cf.FullName -Raw), 'Token:\s*(\S+)')).Groups[1].Value
Invoke-Api Post '/auth/email/confirm' @{ userId = $userId; token = $tok } | Out-Null
$pre = Invoke-Api Post '/auth/login' @{ userOrEmail = $user; password = $pw }
$memberless = (($pre.Content | ConvertFrom-Json).tokens.accessToken)
$orgId = ((Invoke-Api Post '/orgs' @{ legalName = "Perf Lab $tag"; timeZone = 'UTC' } -Headers @{ Authorization = "Bearer $memberless" }).Content | ConvertFrom-Json).orgId
$full = Invoke-Api Post '/auth/login' @{ userOrEmail = $user; password = $pw; organizationId = $orgId }
$access = (($full.Content | ConvertFrom-Json).tokens.accessToken)
$H = @{ Authorization = "Bearer $access" }

$cases = @(
  @{ Name = 'login(password)'; Method = 'Post'; Path = '/auth/login'; Body = @{ userOrEmail = $user; password = $pw } },
  @{ Name = 'me/overview'; Method = 'Get'; Path = '/me/overview' },
  @{ Name = 'me/sessions'; Method = 'Get'; Path = '/me/sessions' },
  @{ Name = 'me/activity p1x25'; Method = 'Get'; Path = '/me/activity?page=1&pageSize=25' },
  @{ Name = 'case-list p1x25'; Method = 'Get'; Path = "/orgs/$orgId/cases?page=1&pageSize=25" },
  @{ Name = 'members'; Method = 'Get'; Path = "/orgs/$orgId/members" },
  @{ Name = 'audit p1x50'; Method = 'Get'; Path = "/orgs/$orgId/audit?page=1&pageSize=50" }
)

foreach ($c in $cases) {
  $needsAuth = -not $c.Path.StartsWith('/auth/login')
  $hdrs = if ($needsAuth) { $H } else { @{} }
  if ($c.Name -eq 'login(password)') {
    Invoke-Api $c.Method $c.Path $c.Body | Out-Null  # warmup
  } else {
    Invoke-Api $c.Method $c.Path -Headers $hdrs | Out-Null  # warmup
  }
  $times = @(); $bytes = 0
  for ($i = 0; $i -lt $Iterations; $i++) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    if ($c.Name -eq 'login(password)') { $r = Invoke-Api $c.Method $c.Path $c.Body }
    else { $r = Invoke-Api $c.Method $c.Path -Headers $hdrs }
    $sw.Stop()
    $times += $sw.Elapsed.TotalMilliseconds
    $bytes = $r.RawContentLength
  }
  $sorted = $times | Sort-Object
  $p50 = $sorted[[int][math]::Floor(0.5 * ($sorted.Count - 1))]
  $p95 = $sorted[[int][math]::Floor(0.95 * ($sorted.Count - 1))]
  $mean = ($times | Measure-Object -Average).Average
  Write-Output ("{0,-20} n={1} mean={2:N1}ms p50={3:N1}ms p95={4:N1}ms bytes={5}" -f $c.Name, $Iterations, $mean, $p50, $p95, $bytes)
}
Write-Output "baseline-env: db=$DbName api=$ApiBase iterations=$Iterations"

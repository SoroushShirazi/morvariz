#Requires -Version 5.1
<#
.SYNOPSIS
  Verifies a Morvariz directory against a version-manifest.json (G50-510).

.DESCRIPTION
  Recomputes SHA256 + byte counts for every file listed in the manifest and
  reports missing / changed / extra files. The target must preserve the
  manifest's relative layout (e.g. the Publish.ps1 stage directory or a
  faithful copy of it). Prints a bounded list (at most 50 paths per class)
  plus exact totals; exits 0 only when everything matches.
  ASCII-only (installer rule). Read-only: never writes to the target.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Verify-Installation.ps1 `
    -TargetDir deploy/windows/stage
#>
[CmdletBinding()]
param(
  [string]$TargetDir = '',
  [string]$ManifestFile = ''
)

$ErrorActionPreference = 'Stop'
$MaxListed = 50

if ([string]::IsNullOrWhiteSpace($TargetDir)) {
  if ([string]::IsNullOrWhiteSpace($PSScriptRoot)) { throw 'Cannot determine script directory ($PSScriptRoot is empty). Pass -TargetDir explicitly.' }
  $TargetDir = Join-Path $PSScriptRoot 'stage'
}
$TargetDir = (Resolve-Path $TargetDir).Path
if ([string]::IsNullOrWhiteSpace($ManifestFile)) { $ManifestFile = Join-Path $TargetDir 'version-manifest.json' }
if (-not (Test-Path $ManifestFile)) { throw "Manifest not found: $ManifestFile" }

$manifest = Get-Content $ManifestFile -Raw -Encoding UTF8 | ConvertFrom-Json
if ($manifest.schemaVersion -ne 1) { throw "Unsupported manifest schema: $($manifest.schemaVersion)." }

$missing = @(); $changed = @(); $seen = @{}
foreach ($entry in $manifest.files) {
  $rel = $entry.path.ToString().Replace('/', '\')
  $seen[$rel] = $true
  $full = Join-Path $TargetDir $rel
  if (-not (Test-Path $full -PathType Leaf)) { $missing += $entry.path; continue }
  $actual = Get-Item $full
  if ($actual.Length -ne [long]$entry.bytes) { $changed += $entry.path; continue }
  $hash = (Get-FileHash $full -Algorithm SHA256).Hash.ToLowerInvariant()
  if ($hash -ne $entry.sha256.ToString().ToLowerInvariant()) { $changed += $entry.path }
}

$extras = @()
foreach ($file in Get-ChildItem $TargetDir -Recurse -File | Sort-Object FullName) {
  $rel = $file.FullName.Substring($TargetDir.Length).TrimStart('\', '/').Replace('\', '\')
  if ($rel -eq 'version-manifest.json') { continue }
  $fwd = $rel.Replace('\', '/')
  if (-not $seen.ContainsKey($rel) -and -not $seen.ContainsKey($fwd)) { $extras += $fwd }
}

Write-Host "manifest: product=$($manifest.product) builtAtUtc=$($manifest.builtAtUtc) git=$($manifest.gitShort) files=$($manifest.fileCount)"
Write-Host "missing: $($missing.Count) changed: $($changed.Count) extra: $($extras.Count)"
foreach ($p in $missing | Select-Object -First $MaxListed) { Write-Host "MISSING $p" }
foreach ($p in $changed | Select-Object -First $MaxListed) { Write-Host "CHANGED $p" }
foreach ($p in $extras | Select-Object -First $MaxListed) { Write-Host "EXTRA $p" }

if ($missing.Count -eq 0 -and $changed.Count -eq 0 -and $extras.Count -eq 0) {
  Write-Host 'VERIFY-OK'
  exit 0
}
Write-Host 'VERIFY-MISMATCH'
exit 1

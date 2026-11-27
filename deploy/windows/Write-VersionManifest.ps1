#Requires -Version 5.1
<#
.SYNOPSIS
  Writes version-manifest.json for a Morvariz stage directory (G50-510).

.DESCRIPTION
  Records the exact build identity (UTC time, git HEAD, configuration) plus a
  SHA256 + byte count for every staged file, so an installation can be
  verified against what Publish.ps1 produced. ASCII-only (installer rule).
  No system changes are made here.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File deploy/windows/Write-VersionManifest.ps1 -StageDir deploy/windows/stage
#>
[CmdletBinding()]
param(
  [string]$RepoRoot = '',
  [string]$StageDir = '',
  [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($StageDir)) {
  if ([string]::IsNullOrWhiteSpace($PSScriptRoot)) { throw 'Cannot determine script directory ($PSScriptRoot is empty). Pass -StageDir explicitly.' }
  $StageDir = Join-Path $PSScriptRoot 'stage'
}
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
  $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
}
Set-Location $RepoRoot
# Absolute stage path: relative prefixes corrupt the manifest's relative names.
$StageDir = (Resolve-Path $StageDir).Path

$gitHead = ''
try { $gitHead = (git log -1 --format=%H 2>$null | Out-String).Trim() } catch { $gitHead = '' }
if ([string]::IsNullOrWhiteSpace($gitHead)) { $gitHead = 'unknown' }
$gitShort = ''
try { $gitShort = (git log -1 --format=%h 2>$null | Out-String).Trim() } catch { $gitShort = '' }

$files = @()
foreach ($file in Get-ChildItem $StageDir -Recurse -File | Sort-Object FullName) {
  $rel = $file.FullName.Substring($StageDir.Length).TrimStart('\', '/').Replace('\', '/')
  if ($rel -eq 'version-manifest.json') { continue }
  $hash = (Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
  $files += [pscustomobject]@{
    path = $rel
    sha256 = $hash
    bytes = $file.Length
  }
}

$manifest = [pscustomobject]@{
  schemaVersion = 1
  product = 'Morvariz'
  builtAtUtc = [DateTime]::UtcNow.ToString('o')
  gitHead = $gitHead
  gitShort = $gitShort
  configuration = $Configuration
  fileCount = $files.Count
  files = $files
}

$outPath = Join-Path $StageDir 'version-manifest.json'
$json = $manifest | ConvertTo-Json -Depth 6
# utf8NoBOM does not exist on PowerShell 5.1: write BOM-less UTF-8 via .NET.
[System.IO.File]::WriteAllText($outPath, $json, (New-Object System.Text.UTF8Encoding $false))
Write-Host "version-manifest.json written: $($files.Count) files -> $outPath"

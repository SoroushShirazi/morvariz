<#
.SYNOPSIS
  Register the Google Stitch MCP server with OpenCode (global, once).

.DESCRIPTION
  The Stitch design skills in .agents/skills/stitch-* are already vendored and
  discovered in every session. Live Stitch calls additionally need the official
  Stitch MCP endpoint and a Google sign-in.

  This script registers the official endpoint globally so it survives new
  sessions and works in other projects. Sign-in itself uses OAuth in the desktop
  app (/mcps) and is not stored in this repository.

.EXAMPLE
  ./scripts/setup-stitch-mcp.ps1

.EXAMPLE
  ./scripts/setup-stitch-mcp.ps1 -Url "https://your-enterprise-proxy.example/mcp"
#>
param(
  [string]$Url = "https://stitch.googleapis.com/mcp"
)

$ErrorActionPreference = "Stop"

if (-not $Url) {
  throw "A Stitch MCP URL is required. Nothing was changed."
}

$openCodeCli = (Get-Command opencode -ErrorAction SilentlyContinue).Source
if (-not $openCodeCli) {
  $cliRoot = Join-Path $env:APPDATA "ai.opencode.desktop\cli"
  $openCodeCli = Get-ChildItem $cliRoot -Recurse -Filter "opencode-cli.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $openCodeCli) {
  throw "The OpenCode CLI was not found. Open OpenCode, run /mcps, add a remote server named 'stitch', and paste the URL."
}

Write-Host "Registering the Stitch MCP server globally..." -ForegroundColor Cyan
Write-Host "  $Url"
& $openCodeCli mcp add stitch --global --url $Url
if ($LASTEXITCODE -ne 0) {
  throw "opencode mcp add failed with exit code $LASTEXITCODE."
}

Write-Host ""
Write-Host "Connection status:" -ForegroundColor Cyan
& $openCodeCli mcp list

Write-Host ""
Write-Host "Final step: open /mcps in OpenCode, select 'stitch', and sign in with Google." -ForegroundColor Yellow
Write-Host "Then ask: 'Use stitch-dental-lab-os to design ...'." -ForegroundColor Green

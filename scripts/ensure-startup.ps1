#Requires -Version 5.1
<#
.SYNOPSIS
  Ensures Morvariz + local Ollama start automatically at Windows logon.

.DESCRIPTION
  Creates two shortcuts in the CURRENT USER's Startup folder (no admin rights):
    Morvariz (Local).lnk - the installed launcher (port-aware: reuses the
                                running app and opens the browser if present).
    DentalLab Ollama.lnk      - loopback Ollama daemon, minimized (local LLM).

  Re-running is idempotent. Pass -StartNow to also launch both right away.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts/ensure-startup.ps1 -StartNow
#>
[CmdletBinding()]
param([switch]$StartNow)

$ErrorActionPreference = 'Stop'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\DentalLabOS'
$launcher = Join-Path $installDir 'Start-DentalLab.ps1'
$ollamaExe = Join-Path $env:TEMP 'ollama-portable\ollama.exe'
$startup = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Startup'

if (-not (Test-Path $launcher)) { throw "installed launcher not found: $launcher (run deploy/local/Install-Local.ps1 first)" }
if (-not (Test-Path $startup)) { New-Item -ItemType Directory -Path $startup -Force | Out-Null }

$wsh = New-Object -ComObject WScript.Shell

$appLnk = Join-Path $startup 'Morvariz (Local).lnk'
$s = $wsh.CreateShortcut($appLnk)
$s.TargetPath = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$s.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$launcher`""
$s.WorkingDirectory = $installDir
$s.Description = 'Morvariz local application (autostart)'
$s.Save()
Write-Output "startup: $appLnk"

if (Test-Path $ollamaExe) {
  $olLnk = Join-Path $startup 'DentalLab Ollama.lnk'
  $o = $wsh.CreateShortcut($olLnk)
  $o.TargetPath = $ollamaExe
  $o.Arguments = 'serve'
  $o.WorkingDirectory = (Split-Path $ollamaExe -Parent)
  $o.WindowStyle = 7
  $o.Description = 'Ollama loopback daemon for the DentalLab copilot (autostart)'
  $o.Save()
  Write-Output "startup: $olLnk"
}
else {
  Write-Output 'ollama not installed yet; skipping daemon shortcut (run scripts/install-ollama.ps1 first).'
}

if ($StartNow) {
  Start-Process -FilePath $appLnk -ErrorAction SilentlyContinue
  if (Test-Path $ollamaExe) { Start-Process -FilePath $ollamaExe -ArgumentList 'serve' -WindowStyle Hidden -ErrorAction SilentlyContinue }
  Write-Output 'start requested for both.'
}

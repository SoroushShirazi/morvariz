# Start the dev API from the Release publish. Provider is chosen by env:
#   Ai__Provider=ollama  -> local LLM (needs Ollama daemon + model)
#   anything else/unset   -> local deterministic templates (default, safe)
$ErrorActionPreference = 'Stop'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5199'
if ($env:AI_PROVIDER -eq 'ollama') { $env:Ai__Provider = 'ollama' }
$exe = Join-Path $env:TEMP 'opencode/api-dev/DentalLab.Api.exe'
$prov = $env:Ai__Provider
if ([string]::IsNullOrEmpty($prov)) { $prov = '(default deterministic)' }
Write-Output ("Starting API (Ai:Provider=" + $prov + ")...")
# Run from the publish dir so content-root (appsettings.*.json) resolves there.
Set-Location (Split-Path $exe -Parent)
& $exe

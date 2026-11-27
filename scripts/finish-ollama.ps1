# Finish Ollama setup: extract portable build, start daemon, pull model.
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:TEMP 'ollama-portable'
$zip = Join-Path $env:TEMP 'ollama-win.zip'
$exe = Join-Path $dest 'ollama.exe'
if (!(Test-Path $exe)) {
  if (!(Test-Path $zip)) { throw "zip not found: $zip" }
  Write-Output 'Extracting...'
  New-Item -ItemType Directory -Force -Path $dest | Out-Null
  Expand-Archive -Path $zip -DestinationPath $dest -Force
  Remove-Item $zip -Force -ErrorAction SilentlyContinue
}
Write-Output 'Starting ollama serve...'
$p = Start-Process -FilePath $exe -ArgumentList 'serve' -PassThru -WindowStyle Hidden
Write-Output ("serve pid=" + $p.Id)
Start-Sleep -Seconds 8
Write-Output 'Pulling model qwen2.5:7b...'
& $exe pull qwen2.5:7b
Write-Output 'DONE'
& $exe list

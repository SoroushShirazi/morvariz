# Portable Ollama via curl (PowerShell IWR stalls on this network).
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:TEMP 'ollama-portable'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$exe = Join-Path $dest 'ollama.exe'
$zip = Join-Path $env:TEMP 'ollama-win.zip'
if (!(Test-Path $exe)) {
  Write-Output 'Resolving latest Ollama release...'
  $rel = Invoke-RestMethod -UseBasicParsing 'https://api.github.com/repos/ollama/ollama/releases/latest'
  $ver = $rel.tag_name
  Write-Output "Latest: $ver"
  $url = "https://github.com/ollama/ollama/releases/download/$ver/ollama-windows-amd64.zip"
  Write-Output "Downloading with curl..."
  & curl.exe -fSL --retry 3 -o $zip $url
  Write-Output 'Extracting...'
  Expand-Archive -Path $zip -DestinationPath $dest -Force
  Remove-Item $zip -Force -ErrorAction SilentlyContinue
}
Write-Output 'Starting ollama serve...'
$p = Start-Process -FilePath $exe -ArgumentList 'serve' -PassThru -WindowStyle Hidden
Write-Output ("serve pid=" + $p.Id)
Start-Sleep -Seconds 6
Write-Output 'Pulling model qwen2.5:7b (several GB)...'
& $exe pull qwen2.5:7b
Write-Output 'DONE'
& $exe list

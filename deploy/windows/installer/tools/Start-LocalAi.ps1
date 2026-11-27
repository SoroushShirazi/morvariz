#Requires -Version 5.1
# Starts the optional local model server (Ollama) when the portable runtime is
# installed for this user. Dot-source and call Start-LocalAi.
#
# Rules:
# - No runtime installed -> return silently. The copilot then answers with a
#   typed "provider unavailable" error; it never fabricates an answer.
# - Already listening -> do nothing (the model server keeps its loaded model).
# - Never block startup: the server loads the model in the background.

function Start-LocalAi {
  $launcher = Join-Path $env:LOCALAPPDATA 'DentalLabOS\ollama\start-ollama.cmd'
  if (-not (Test-Path $launcher)) { return }
  try {
    $null = Invoke-WebRequest -Uri 'http://127.0.0.1:11434/api/tags' -UseBasicParsing -TimeoutSec 2
    return
  } catch { }
  try { Start-Process -FilePath $launcher -WindowStyle Hidden } catch { }
}

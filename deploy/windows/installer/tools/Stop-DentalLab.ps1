#Requires -Version 5.1
# Stops only the DentalLab.Api process installed in the supplied install directory.
# Never targets another copy (for example a developer or demo instance).
param(
    [Parameter(Mandatory = $true)][string]$InstallDir
)

$ErrorActionPreference = 'Stop'
$targetExe = [IO.Path]::GetFullPath((Join-Path $InstallDir 'app\DentalLab.Api.exe'))

$stopped = @()
$processes = Get-CimInstance Win32_Process -Filter "Name = 'DentalLab.Api.exe'" -ErrorAction SilentlyContinue
foreach ($proc in $processes) {
    $exe = $proc.ExecutablePath
    if ($exe -and ([IO.Path]::GetFullPath($exe) -ieq $targetExe)) {
        try {
            Stop-Process -Id $proc.ProcessId -Force -ErrorAction Stop
            $stopped += $proc.ProcessId
        } catch {
            # The process may exit between enumeration and stop.
        }
    }
}

if ($stopped.Count -eq 0) {
    Write-Host "No running DentalLab.Api process found at $targetExe"
} else {
    Write-Host "Stopped DentalLab.Api process(es): $($stopped -join ', ')"
}

# Give SQL connections and file handles a short, bounded drain window.
for ($i = 0; $i -lt 20; $i++) {
    $still = Get-CimInstance Win32_Process -Filter "Name = 'DentalLab.Api.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.ExecutablePath -and ([IO.Path]::GetFullPath($_.ExecutablePath) -ieq $targetExe) }
    if (-not $still) { break }
    Start-Sleep -Milliseconds 500
}

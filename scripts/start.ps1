$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$Exe = Join-Path $Root "dist\AntigravityFairyLights.exe"
if (-not (Test-Path $Exe)) {
    throw "Executable not found at $Exe. Run scripts\build.ps1 first."
}
Start-Process -FilePath $Exe
Write-Host "Antigravity Fairy Lights started." -ForegroundColor Green

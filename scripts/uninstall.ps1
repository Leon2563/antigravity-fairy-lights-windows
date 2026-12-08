param(
    [switch]$RemoveInstallDir
)
$ErrorActionPreference = "Stop"

# 1. Stop running process
Get-Process -Name "AntigravityFairyLights" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

# 2. Remove HKCU Run auto-start entry if present
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (Test-Path $runKey) {
    Remove-ItemProperty -Path $runKey -Name "AntigravityFairyLights" -ErrorAction SilentlyContinue
}

# 3. Remove optional state file, Desktop shortcut & Start Menu shortcut
$stateFile = Join-Path $env:USERPROFILE ".antigravity-fairy-state"
if (Test-Path $stateFile) { Remove-Item $stateFile -Force -ErrorAction SilentlyContinue }

$desktopLink = Join-Path ([Environment]::GetFolderPath("DesktopDirectory")) "Antigravity Fairy Lights.lnk"
if (Test-Path $desktopLink) { Remove-Item $desktopLink -Force -ErrorAction SilentlyContinue }

$startMenuLink = Join-Path ([Environment]::GetFolderPath("Programs")) "Antigravity Fairy Lights.lnk"
if (Test-Path $startMenuLink) { Remove-Item $startMenuLink -Force -ErrorAction SilentlyContinue }

Write-Host "Uninstalled: stopped process, removed auto-start entry, state file, Desktop & Start Menu shortcuts." -ForegroundColor Green
Write-Host "Antigravity core files were never modified." -ForegroundColor Cyan

if ($RemoveInstallDir) {
    $installDir = Join-Path $env:LOCALAPPDATA "Programs\AntigravityFairyLights"
    if (Test-Path $installDir) {
        Start-Sleep -Milliseconds 400
        Remove-Item $installDir -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "Removed runtime directory: $installDir" -ForegroundColor Yellow
    }
}

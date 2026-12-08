param(
    [switch]$Lite
)
$ErrorActionPreference = "Stop"

$Repo = "Leon2563/antigravity-fairy-lights-windows"
$InstallDir = Join-Path $env:LOCALAPPDATA "Programs\AntigravityFairyLights"
$AssetName = if ($Lite) { "AntigravityFairyLights-win-x64-lite.zip" } else { "AntigravityFairyLights-win-x64-standalone.zip" }
$DownloadUrl = "https://github.com/$Repo/releases/latest/download/$AssetName"

Write-Host "Installing Antigravity Fairy Lights for Windows..." -ForegroundColor Cyan
Write-Host "Package: $AssetName" -ForegroundColor Gray

# Stop existing instance if running
Get-Process -Name "AntigravityFairyLights" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

$tmpZip = Join-Path $env:TEMP $AssetName
Write-Host "[1/3] Downloading from GitHub Releases..." -ForegroundColor Cyan
Invoke-WebRequest -Uri $DownloadUrl -OutFile $tmpZip -UseBasicParsing

Write-Host "[2/3] Extracting to $InstallDir ..." -ForegroundColor Cyan
if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
Expand-Archive -Path $tmpZip -DestinationPath $InstallDir -Force
Remove-Item $tmpZip -Force -ErrorAction SilentlyContinue

Write-Host "[3/3] Creating Desktop shortcut and launching..." -ForegroundColor Cyan
$exePath = Join-Path $InstallDir "AntigravityFairyLights.exe"
$desktopLnk = Join-Path ([Environment]::GetFolderPath("DesktopDirectory")) "Antigravity Fairy Lights.lnk"
$wsh = New-Object -ComObject WScript.Shell
$sc = $wsh.CreateShortcut($desktopLnk)
$sc.TargetPath = $exePath
$sc.WorkingDirectory = $InstallDir
$sc.IconLocation = "$exePath,0"
$sc.Description = "Antigravity Fairy Lights - Transparent Festive Overlay"
$sc.Save()

Start-Process -FilePath $exePath
Write-Host "Done! Look for the Christmas tree icon in your system tray." -ForegroundColor Green

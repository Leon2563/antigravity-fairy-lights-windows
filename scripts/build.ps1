param(
    [switch]$SelfContained
)
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$Proj = Join-Path $Root "src\AntigravityFairyLights\AntigravityFairyLights.csproj"
$Dist = Join-Path $Root "dist"

# Stop any running instance before replacing dist\AntigravityFairyLights.exe
Get-Process -Name "AntigravityFairyLights" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

Write-Host "[1/2] Running unit tests..." -ForegroundColor Cyan
dotnet run --project (Join-Path $Root "tests\AntigravityFairyLights.Tests\AntigravityFairyLights.Tests.csproj") -c Release
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed." }

$scFlag = if ($SelfContained) { "true" } else { "false" }
Write-Host "[2/2] Publishing Windows EXE (SelfContained=$scFlag) to $Dist ..." -ForegroundColor Cyan
if (Test-Path $Dist) { Remove-Item $Dist -Recurse -Force }
dotnet publish $Proj -c Release -r win-x64 --self-contained $scFlag -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false -o $Dist
if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

Write-Host "Done! Executable: $(Join-Path $Dist 'AntigravityFairyLights.exe')" -ForegroundColor Green

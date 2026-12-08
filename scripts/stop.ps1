$procs = Get-Process -Name "AntigravityFairyLights" -ErrorAction SilentlyContinue
if ($procs) {
    $procs | Stop-Process -Force
    Write-Host "Stopped Antigravity Fairy Lights." -ForegroundColor Yellow
} else {
    Write-Host "Antigravity Fairy Lights is not running." -ForegroundColor Gray
}

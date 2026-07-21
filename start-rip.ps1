# RIP Launch Script - Starts both API and Web Frontend
Write-Host ""
Write-Host "=========================================" -ForegroundColor Cyan
Write-Host "  RIP - Registry Intelligence Platform" -ForegroundColor Cyan
Write-Host "  Forensic Web Platform Launcher" -ForegroundColor Cyan
Write-Host "=========================================" -ForegroundColor Cyan
Write-Host ""

# Start the C# API server
Write-Host "[*] Starting C# API server on http://localhost:5000..." -ForegroundColor Yellow
$apiJob = Start-Job -ScriptBlock {
    Set-Location $using:PSScriptRoot
    dotnet run --project src/Registry.API --no-build -- --no-browser
}

# Start the Next.js dev server
Write-Host "[*] Starting Next.js frontend on http://localhost:3001..." -ForegroundColor Yellow
$webJob = Start-Job -ScriptBlock {
    Set-Location "$using:PSScriptRoot\rip-web"
    npm run dev -- -p 3001
}

Start-Sleep -Seconds 3
Write-Host ""
Write-Host "[+] RIP is running!" -ForegroundColor Green
Write-Host "    API:      http://localhost:5000/swagger" -ForegroundColor White
Write-Host "    Frontend: http://localhost:3001" -ForegroundColor White
Write-Host ""
Write-Host "Press Ctrl+C to stop both servers." -ForegroundColor Gray
Write-Host ""

# Open browser
Start-Process "http://localhost:3001"

try {
    while ($true) {
        Start-Sleep -Seconds 2
        Receive-Job $apiJob -ErrorAction SilentlyContinue
        Receive-Job $webJob -ErrorAction SilentlyContinue
    }
} finally {
    Write-Host "`n[*] Shutting down..." -ForegroundColor Yellow
    Stop-Job $apiJob -ErrorAction SilentlyContinue
    Stop-Job $webJob -ErrorAction SilentlyContinue
    Remove-Job $apiJob -Force -ErrorAction SilentlyContinue
    Remove-Job $webJob -Force -ErrorAction SilentlyContinue
    Write-Host "[+] Stopped." -ForegroundColor Green
}

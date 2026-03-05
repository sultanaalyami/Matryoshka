# 🚀 تشغيل تلقائي للنظام الكامل
# Usage: .\start-all.ps1

Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  🚀 Starting Matryoshka Complete System" -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

$ErrorActionPreference = "Stop"

# Paths
$GatewayPath = "X:\source\repos\Matryoshka\WasmMvcRuntime.Data\Gateway.API"
$EdgeWorkersPath = "X:\source\repos\Matryoshka\EdgeWorkers"

# ==================== 1️⃣ Start Gateway.API ====================

Write-Host "1️⃣  Starting Gateway.API..." -ForegroundColor Yellow
Write-Host "   Path: $GatewayPath" -ForegroundColor Gray

if (!(Test-Path $GatewayPath)) {
    Write-Host "   ❌ Gateway.API path not found!" -ForegroundColor Red
    exit 1
}

# Start Gateway.API in new window (using http profile on port 5001)
$gatewayProcess = Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-Command",
    "Write-Host '═══════════════════════════════════════════════════════════════' -ForegroundColor Cyan; " +
    "Write-Host '  🔧 Gateway.API (Backend Layer)' -ForegroundColor Cyan; " +
    "Write-Host '═══════════════════════════════════════════════════════════════' -ForegroundColor Cyan; " +
    "cd '$GatewayPath'; " +
    "dotnet run --launch-profile http"
) -PassThru

Write-Host "   ✅ Gateway.API starting on port 5001 (HTTP)..." -ForegroundColor Green
Write-Host "   ⏳ Waiting 10 seconds for Gateway to initialize..." -ForegroundColor Gray
Start-Sleep -Seconds 10

# Check if Gateway is running
try {
    $response = Invoke-WebRequest -Uri "http://localhost:5001/api/gateway/health" `
        -UseBasicParsing `
        -TimeoutSec 5 `
        -ErrorAction Stop
    
    Write-Host "   ✅ Gateway.API is running (HTTP $($response.StatusCode))" -ForegroundColor Green
} catch {
    Write-Host "   ⚠️  Gateway.API might still be starting..." -ForegroundColor Yellow
    Write-Host "   ⏳ Waiting additional 5 seconds..." -ForegroundColor Gray
    Start-Sleep -Seconds 5
    
    # Try again
    try {
        $response = Invoke-WebRequest -Uri "http://localhost:5001/api/gateway/health" `
            -UseBasicParsing `
            -TimeoutSec 5 `
            -ErrorAction Stop
        
        Write-Host "   ✅ Gateway.API is now running (HTTP $($response.StatusCode))" -ForegroundColor Green
    } catch {
        Write-Host "   ❌ Gateway.API failed to start!" -ForegroundColor Red
        Write-Host "   ℹ️  Check the Gateway.API window for errors" -ForegroundColor Yellow
    }
}

Write-Host ""

# ==================== 2️⃣ Start EdgeWorkers ====================

Write-Host "2️⃣  Starting EdgeWorkers..." -ForegroundColor Yellow
Write-Host "   Path: $EdgeWorkersPath" -ForegroundColor Gray

if (!(Test-Path $EdgeWorkersPath)) {
    Write-Host "   ❌ EdgeWorkers path not found!" -ForegroundColor Red
    exit 1
}

# Start EdgeWorkers in new window
$edgeProcess = Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-Command",
    "Write-Host '═══════════════════════════════════════════════════════════════' -ForegroundColor Cyan; " +
    "Write-Host '  🌍 EdgeWorkers (Edge Computing Layer)' -ForegroundColor Cyan; " +
    "Write-Host '═══════════════════════════════════════════════════════════════' -ForegroundColor Cyan; " +
    "cd '$EdgeWorkersPath'; " +
    "npm run dev"
) -PassThru

Write-Host "   ✅ EdgeWorkers starting in new window..." -ForegroundColor Green
Write-Host "   ⏳ Waiting 8 seconds for Edge Worker to initialize..." -ForegroundColor Gray
Start-Sleep -Seconds 8

# Check if Edge Worker is running
try {
    $response = Invoke-WebRequest -Uri "http://localhost:8787/api/edge/health" `
        -UseBasicParsing `
        -TimeoutSec 5 `
        -ErrorAction Stop
    
    Write-Host "   ✅ EdgeWorkers is running (HTTP $($response.StatusCode))" -ForegroundColor Green
} catch {
    Write-Host "   ⚠️  EdgeWorkers might still be starting..." -ForegroundColor Yellow
}

Write-Host ""

# ==================== 3️⃣ System Status ====================

Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  📊 System Status" -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

# Test Gateway.API
Write-Host -NoNewline "  Gateway.API (http://localhost:5001)... "
try {
    $response = Invoke-WebRequest -Uri "http://localhost:5001/api/gateway/health" `
        -UseBasicParsing -TimeoutSec 3 -ErrorAction Stop
    Write-Host "✅ RUNNING" -ForegroundColor Green
} catch {
    Write-Host "❌ NOT RESPONDING" -ForegroundColor Red
}

# Test EdgeWorkers
Write-Host -NoNewline "  EdgeWorkers (http://localhost:8787)... "
try {
    $response = Invoke-WebRequest -Uri "http://localhost:8787/api/edge/health" `
        -UseBasicParsing -TimeoutSec 3 -ErrorAction Stop
    Write-Host "✅ RUNNING" -ForegroundColor Green
} catch {
    Write-Host "❌ NOT RESPONDING" -ForegroundColor Red
}

# Test Edge → Gateway Proxy
Write-Host -NoNewline "  Edge → Gateway Proxy... "
try {
    $response = Invoke-WebRequest -Uri "http://localhost:8787/api/gateway/health" `
        -UseBasicParsing -TimeoutSec 3 -ErrorAction Stop
    Write-Host "✅ WORKING" -ForegroundColor Green
} catch {
    Write-Host "❌ NOT WORKING" -ForegroundColor Red
}

Write-Host ""

# ==================== 4️⃣ Next Steps ====================

Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  🎯 Next Steps" -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""
Write-Host "  ✅ Gateway.API is running in separate window" -ForegroundColor Green
Write-Host "  ✅ EdgeWorkers is running in separate window" -ForegroundColor Green
Write-Host ""
Write-Host "  📝 Available Endpoints:" -ForegroundColor Yellow
Write-Host "     • Gateway Health: http://localhost:5001/api/gateway/health" -ForegroundColor Gray
Write-Host "     • Gateway Metrics: http://localhost:5001/api/gateway/metrics" -ForegroundColor Gray
Write-Host "     • Edge Health: http://localhost:8787/api/edge/health" -ForegroundColor Gray
Write-Host "     • Edge Cache: http://localhost:8787/api/edge/cache" -ForegroundColor Gray
Write-Host "     • Edge SSE: http://localhost:8787/api/edge/sse/connect" -ForegroundColor Gray
Write-Host ""
Write-Host "  🧪 Run Integration Tests:" -ForegroundColor Yellow
Write-Host "     cd EdgeWorkers" -ForegroundColor Gray
Write-Host "     .\test-integration.ps1" -ForegroundColor Gray
Write-Host ""
Write-Host "  🛑 To Stop All Services:" -ForegroundColor Yellow
Write-Host "     Close the PowerShell windows or press Ctrl+C in each" -ForegroundColor Gray
Write-Host ""
Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

# Ask if user wants to run tests
$runTests = Read-Host "Do you want to run integration tests now? (Y/N)"

if ($runTests -eq "Y" -or $runTests -eq "y") {
    Write-Host ""
    Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
    Write-Host "  🧪 Running Integration Tests" -ForegroundColor Cyan
    Write-Host "═══════════════════════════════════════════════════════════════" -ForegroundColor Cyan
    Write-Host ""
    
    Set-Location $EdgeWorkersPath
    .\test-integration.ps1
} else {
    Write-Host "  ℹ️  Integration tests skipped." -ForegroundColor Gray
    Write-Host "  ℹ️  Run them manually with: .\test-integration.ps1" -ForegroundColor Gray
}

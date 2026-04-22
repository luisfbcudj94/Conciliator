<#
.SYNOPSIS
    Start Conciliator locally WITHOUT Docker. Uses native Azurite (npm) + Cosmos DB Emulator (Windows).
.NOTES
    Requirements: Node.js 18+, .NET 8 SDK, Azure Functions Core Tools v4, Cosmos DB Emulator installed.
    Run: .\start-no-docker.ps1
#>

$ErrorActionPreference = "Continue"
$Root = $PSScriptRoot
if (-not $Root) { $Root = Get-Location }

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Conciliator - Local Startup (No Docker)" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# ── 1. Kill previous instances ──────────────────────────────────────────
Write-Host "[1/5] Cleaning up previous processes..." -ForegroundColor Yellow

# Kill old func host
Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -like "*func*host*start*" -or $_.CommandLine -like "*Conciliator.Functions*" } | ForEach-Object {
    if ($_.ProcessId -ne $PID) { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}

# Kill old Azurite
Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -like "*azurite*" } | ForEach-Object {
    if ($_.ProcessId -ne $PID) { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}

# Kill old ng serve
Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -like "*ng serve*" -or $_.CommandLine -like "*angular*dev-server*" } | ForEach-Object {
    if ($_.ProcessId -ne $PID) { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}

# Free ports if occupied
foreach ($port in @(4200, 7071, 10000, 10001, 10002)) {
    Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty OwningProcess -Unique | ForEach-Object {
            if ($_ -ne $PID -and $_ -ne 0) {
                Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue
                Write-Host "  Freed port $port (PID $_)" -ForegroundColor DarkGray
            }
        }
}

Start-Sleep -Seconds 2
Write-Host "  Done." -ForegroundColor Green

# ── 2. Start Azurite (Blob + Queue + Table storage) ────────────────────
Write-Host "[2/5] Starting Azurite (storage emulator)..." -ForegroundColor Yellow

$azuriteData = Join-Path $Root ".azurite-data"
if (-not (Test-Path $azuriteData)) { New-Item -ItemType Directory -Path $azuriteData -Force | Out-Null }

# Try starting azurite - use cmd to avoid PowerShell parsing issues
Start-Process -FilePath "cmd.exe" `
    -ArgumentList "/c azurite --loose --skipApiVersionCheck --blobHost 0.0.0.0 --queueHost 0.0.0.0 --tableHost 0.0.0.0 --location `"$azuriteData`"" `
    -WindowStyle Minimized

# Wait for Azurite to be ready
$azTimeout = 20; $azElapsed = 0
while ($azElapsed -lt $azTimeout) {
    $listening = Get-NetTCPConnection -LocalPort 10000 -State Listen -ErrorAction SilentlyContinue
    if ($listening) { break }
    Start-Sleep -Seconds 1; $azElapsed++
}
if ($azElapsed -ge $azTimeout) {
    Write-Host "  ERROR: Azurite did not start!" -ForegroundColor Red; exit 1
}
Write-Host "  Azurite running on ports 10000, 10001, 10002" -ForegroundColor Green

# ── 3. Check Cosmos DB Emulator ─────────────────────────────────────────
Write-Host "[3/5] Checking Cosmos DB Emulator..." -ForegroundColor Yellow

$cosmosExe = "C:\Program Files\Azure Cosmos DB Emulator\CosmosDB.Emulator.exe"
if (-not (Test-Path $cosmosExe)) {
    Write-Host "  Cosmos DB Emulator not found. Installing via winget..." -ForegroundColor DarkYellow
    winget install --id Microsoft.Azure.CosmosEmulator --accept-package-agreements --accept-source-agreements --silent 2>&1 | Out-Null
}

$cosmosListening = Get-NetTCPConnection -LocalPort 8081 -State Listen -ErrorAction SilentlyContinue
if (-not $cosmosListening) {
    Write-Host "  Starting Cosmos DB Emulator (this may take 30-60s on first run)..." -ForegroundColor DarkYellow
    Start-Process $cosmosExe -ArgumentList "/NoExplorer /NoFirewall /PartitionCount=4"

    $cTimeout = 120; $cElapsed = 0
    while ($cElapsed -lt $cTimeout) {
        $cosmosListening = Get-NetTCPConnection -LocalPort 8081 -State Listen -ErrorAction SilentlyContinue
        if ($cosmosListening) { break }
        Start-Sleep -Seconds 3; $cElapsed += 3
        if ($cElapsed % 15 -eq 0) { Write-Host "  Waiting for Cosmos... ($cElapsed s)" -ForegroundColor DarkGray }
    }
    if ($cElapsed -ge $cTimeout) {
        Write-Host "  WARNING: Cosmos DB Emulator not responding on port 8081 after ${cTimeout}s." -ForegroundColor Red
        Write-Host "  Try launching it manually from Start Menu and re-run this script." -ForegroundColor Red
        exit 1
    }
}
Write-Host "  Cosmos DB Emulator running on https://localhost:8081" -ForegroundColor Green

# ── 4. Start Azure Functions backend ────────────────────────────────────
Write-Host "[4/5] Starting Azure Functions backend..." -ForegroundColor Yellow

$funcDir = Join-Path $Root "backend\src\Conciliator.Functions"
$funcProcess = Start-Process -FilePath "func" `
    -ArgumentList "start" `
    -WorkingDirectory $funcDir `
    -WindowStyle Minimized -PassThru

# Wait for Functions host to be ready
$fTimeout = 150; $fElapsed = 0
while ($fElapsed -lt $fTimeout) {
    $funcListening = Get-NetTCPConnection -LocalPort 7071 -State Listen -ErrorAction SilentlyContinue
    if ($funcListening) { break }
    Start-Sleep -Seconds 3; $fElapsed += 3
    if ($fElapsed % 15 -eq 0) { Write-Host "  Building & starting Functions... ($fElapsed s)" -ForegroundColor DarkGray }
}
if ($fElapsed -ge $fTimeout) {
    Write-Host "  ERROR: Azure Functions did not start on port 7071!" -ForegroundColor Red; exit 1
}
Write-Host "  Azure Functions running on http://localhost:7071" -ForegroundColor Green

# ── 5. Start Angular frontend ──────────────────────────────────────────
Write-Host "[5/5] Starting Angular frontend..." -ForegroundColor Yellow

$frontendDir = Join-Path $Root "frontend"
$ngProcess = Start-Process -FilePath "npx" `
    -ArgumentList "ng serve --open" `
    -WorkingDirectory $frontendDir `
    -WindowStyle Minimized -PassThru

# Wait for Angular to be ready
$ngTimeout = 60; $ngElapsed = 0
while ($ngElapsed -lt $ngTimeout) {
    $ngListening = Get-NetTCPConnection -LocalPort 4200 -State Listen -ErrorAction SilentlyContinue
    if ($ngListening) { break }
    Start-Sleep -Seconds 3; $ngElapsed += 3
    if ($ngElapsed % 15 -eq 0) { Write-Host "  Building Angular... ($ngElapsed s)" -ForegroundColor DarkGray }
}
if ($ngElapsed -ge $ngTimeout) {
    Write-Host "  ERROR: Angular dev server did not start on port 4200!" -ForegroundColor Red; exit 1
}
Write-Host "  Angular running on http://localhost:4200" -ForegroundColor Green

# ── Summary ─────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  All services are running!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "  Frontend:   http://localhost:4200      (Angular)" -ForegroundColor White
Write-Host "  Backend:    http://localhost:7071/api   (Azure Functions)" -ForegroundColor White
Write-Host "  Cosmos DB:  https://localhost:8081      (Emulator)" -ForegroundColor White
Write-Host "  Azurite:    http://localhost:10000      (Blob/Queue/Table)" -ForegroundColor White
Write-Host ""
Write-Host "  Press Ctrl+C or close this window to stop monitoring." -ForegroundColor DarkGray
Write-Host "  (Services run in separate windows and will keep running.)" -ForegroundColor DarkGray
Write-Host ""

# Keep script alive to show status
while ($true) {
    Start-Sleep -Seconds 30
    $ports = @(4200, 7071, 8081, 10000)
    $allOk = $true
    foreach ($p in $ports) {
        $l = Get-NetTCPConnection -LocalPort $p -State Listen -ErrorAction SilentlyContinue
        if (-not $l) { Write-Host "  [!] Port $p is DOWN" -ForegroundColor Red; $allOk = $false }
    }
    if (-not $allOk) { Write-Host "  Some services stopped. Re-run .\start-no-docker.ps1" -ForegroundColor Yellow }
}

<#
.SYNOPSIS
    Levanta todo el entorno local de Conciliator: Docker (Cosmos DB + Azurite), Backend (.NET Azure Functions) y Frontend (Angular).

.DESCRIPTION
    - Inicia los contenedores Docker (Cosmos DB Emulator + Azurite)
    - Restaura paquetes NuGet y compila el backend
    - Restaura paquetes npm del frontend
    - Levanta Azure Functions en el puerto 7071
    - Levanta Angular dev server en el puerto 4200

.NOTES
    Requisitos: Docker Desktop, .NET 8 SDK, Node.js 18+, Azure Functions Core Tools v4, Angular CLI 19
    Uso: .\start-local.ps1
#>

$ErrorActionPreference = "Continue"
$Root = $PSScriptRoot
if (-not $Root) { $Root = Get-Location }

Write-Host ""
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "  CONCILIATOR - Local Environment Startup   " -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""

# -------------------------------------------------------
# 1. Docker Compose — Cosmos DB Emulator + Azurite
# -------------------------------------------------------
Write-Host "[1/5] Starting Docker containers (Cosmos DB + Azurite)..." -ForegroundColor Yellow

$dockerCompose = Join-Path $Root "docker-compose.yml"
if (-not (Test-Path $dockerCompose)) {
    Write-Host "  ERROR: docker-compose.yml not found at $Root" -ForegroundColor Red
    exit 1
}

docker-compose -f $dockerCompose up -d 2>&1 | ForEach-Object { Write-Host "  $_" -ForegroundColor DarkGray }

if ($LASTEXITCODE -ne 0) {
    Write-Host "  WARNING: Docker compose failed. Make sure Docker Desktop is running." -ForegroundColor Red
    Write-Host "  Continuing without Docker — backend will fail to connect to Cosmos DB." -ForegroundColor Red
} else {
    Write-Host "  Docker containers started." -ForegroundColor Green
}

# -------------------------------------------------------
# 2. Backend — Restore + Build
# -------------------------------------------------------
Write-Host ""
Write-Host "[2/5] Restoring and building .NET backend..." -ForegroundColor Yellow

$backendDir = Join-Path $Root "backend"
$slnFile = Join-Path $backendDir "Conciliator.sln"

if (-not (Test-Path $slnFile)) {
    Write-Host "  ERROR: Conciliator.sln not found at $backendDir" -ForegroundColor Red
    exit 1
}

Push-Location $backendDir
dotnet restore Conciliator.sln --verbosity quiet 2>&1 | ForEach-Object { Write-Host "  $_" -ForegroundColor DarkGray }
dotnet build Conciliator.sln --no-restore --verbosity quiet 2>&1 | ForEach-Object { Write-Host "  $_" -ForegroundColor DarkGray }
Pop-Location

if ($LASTEXITCODE -ne 0) {
    Write-Host "  ERROR: Backend build failed." -ForegroundColor Red
    exit 1
}
Write-Host "  Backend build succeeded." -ForegroundColor Green

# -------------------------------------------------------
# 3. Frontend — npm install
# -------------------------------------------------------
Write-Host ""
Write-Host "[3/5] Installing frontend dependencies..." -ForegroundColor Yellow

$frontendDir = Join-Path $Root "frontend"

if (-not (Test-Path (Join-Path $frontendDir "package.json"))) {
    Write-Host "  ERROR: package.json not found at $frontendDir" -ForegroundColor Red
    exit 1
}

Push-Location $frontendDir
if (-not (Test-Path "node_modules")) {
    npm install --silent 2>&1 | ForEach-Object { Write-Host "  $_" -ForegroundColor DarkGray }
} else {
    Write-Host "  node_modules already exists, skipping npm install." -ForegroundColor DarkGray
}
Pop-Location

Write-Host "  Frontend dependencies ready." -ForegroundColor Green

# -------------------------------------------------------
# 4. Start Backend — Azure Functions (background)
# -------------------------------------------------------
Write-Host ""
Write-Host "[4/5] Starting Azure Functions backend on port 7071..." -ForegroundColor Yellow

$functionsDir = Join-Path $backendDir "src" "Conciliator.Functions"

$backendProcess = Start-Process -FilePath "func" -ArgumentList "start", "--port", "7071" `
    -WorkingDirectory $functionsDir `
    -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $Root "backend.log") -RedirectStandardError (Join-Path $Root "backend-error.log")

Write-Host "  Azure Functions starting (PID: $($backendProcess.Id))..." -ForegroundColor Green
Write-Host "  Logs: backend.log / backend-error.log" -ForegroundColor DarkGray

# -------------------------------------------------------
# 5. Start Frontend — Angular dev server (background)
# -------------------------------------------------------
Write-Host ""
Write-Host "[5/5] Starting Angular dev server on port 4200..." -ForegroundColor Yellow

$frontendProcess = Start-Process -FilePath "npx" -ArgumentList "ng", "serve", "--port", "4200", "--open" `
    -WorkingDirectory $frontendDir `
    -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $Root "frontend.log") -RedirectStandardError (Join-Path $Root "frontend-error.log")

Write-Host "  Angular dev server starting (PID: $($frontendProcess.Id))..." -ForegroundColor Green
Write-Host "  Logs: frontend.log / frontend-error.log" -ForegroundColor DarkGray

# -------------------------------------------------------
# Done
# -------------------------------------------------------
Write-Host ""
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "  All services starting!                    " -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "  Frontend:  http://localhost:4200" -ForegroundColor White
Write-Host "  Backend:   http://localhost:7071/api" -ForegroundColor White
Write-Host "  Cosmos DB: https://localhost:8081/_explorer/" -ForegroundColor White
Write-Host "  Azurite:   http://localhost:10000 (Blob) / :10001 (Queue)" -ForegroundColor White
Write-Host ""
Write-Host "  To stop everything:" -ForegroundColor DarkGray
Write-Host "    Stop-Process -Id $($backendProcess.Id) -ErrorAction SilentlyContinue" -ForegroundColor DarkGray
Write-Host "    Stop-Process -Id $($frontendProcess.Id) -ErrorAction SilentlyContinue" -ForegroundColor DarkGray
Write-Host "    docker-compose down" -ForegroundColor DarkGray
Write-Host ""

# Wait for user to press a key to stop
Write-Host "Press Ctrl+C or Enter to stop all services..." -ForegroundColor Yellow
Read-Host

# Cleanup
Write-Host "Stopping services..." -ForegroundColor Yellow
Stop-Process -Id $backendProcess.Id -ErrorAction SilentlyContinue
Stop-Process -Id $frontendProcess.Id -ErrorAction SilentlyContinue
Write-Host "Services stopped. Docker containers are still running (run 'docker-compose down' to stop)." -ForegroundColor Green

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

param(
    [switch]$Interactive
)

$ErrorActionPreference = "Continue"
$Root = $PSScriptRoot
if (-not $Root) { $Root = Get-Location }

function Stop-ProcessesByPatterns {
    param(
        [Parameter(Mandatory = $true)][string[]]$Patterns,
        [Parameter(Mandatory = $true)][string]$Name
    )

    $stopped = 0
    $targetProcesses = Get-CimInstance Win32_Process | Where-Object {
        $commandLine = $_.CommandLine
        if (-not $commandLine) { return $false }

        foreach ($pattern in $Patterns) {
            if ($commandLine -like "*$pattern*") {
                return $true
            }
        }

        return $false
    }

    foreach ($process in $targetProcesses) {
        if ($process.ProcessId -eq $PID) { continue }

        Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue
        if (-not $?) { continue }

        $stopped++
        Write-Host "  Stopped $Name process PID $($process.ProcessId)" -ForegroundColor DarkGray
    }

    return $stopped
}

function Stop-PortListeners {
    param(
        [Parameter(Mandatory = $true)][int[]]$Ports,
        [Parameter(Mandatory = $true)][string]$Name
    )

    $stopped = 0

    foreach ($port in $Ports) {
        $listeners = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
            Select-Object -ExpandProperty OwningProcess -Unique

        foreach ($listenerPid in $listeners) {
            if ($listenerPid -eq $PID) { continue }

            Stop-Process -Id $listenerPid -Force -ErrorAction SilentlyContinue
            if (-not $?) { continue }

            $stopped++
            Write-Host "  Freed port $port by stopping PID $listenerPid ($Name)" -ForegroundColor DarkGray
        }
    }

    return $stopped
}

Write-Host ""
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "  CONCILIATOR - Local Environment Startup   " -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""

function Wait-TcpPort {
    param(
        [Parameter(Mandatory = $true)][string]$HostName,
        [Parameter(Mandatory = $true)][int]$Port,
        [Parameter(Mandatory = $true)][string]$Name,
        [int]$TimeoutSec = 240
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $deadline) {
        $probe = Test-NetConnection -ComputerName $HostName -Port $Port -WarningAction SilentlyContinue
        if ($probe.TcpTestSucceeded) {
            Write-Host "  $Name is reachable on ${HostName}:$Port" -ForegroundColor Green
            return $true
        }
        Start-Sleep -Seconds 2
    }

    Write-Host "  WARNING: $Name did not become reachable on ${HostName}:$Port within $TimeoutSec seconds." -ForegroundColor Red
    return $false
}

function Wait-ContainerHealthy {
    param(
        [Parameter(Mandatory = $true)][string]$ContainerName,
        [int]$TimeoutSec = 240
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $deadline) {
        $status = docker inspect --format "{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}" $ContainerName 2>$null
        if ($LASTEXITCODE -eq 0) {
            $normalized = ($status | Out-String).Trim().ToLowerInvariant()
            if ($normalized -eq "healthy" -or $normalized -eq "running") {
                Write-Host "  Container $ContainerName is $normalized" -ForegroundColor Green
                return $true
            }
        }

        Start-Sleep -Seconds 2
    }

    Write-Host "  WARNING: Container $ContainerName did not become healthy within $TimeoutSec seconds." -ForegroundColor Red
    return $false
}

# -------------------------------------------------------
# 0. Stop stale local processes
# -------------------------------------------------------
Write-Host "[0/5] Cleaning stale local processes..." -ForegroundColor Yellow

$functionsDirPattern = Join-Path (Join-Path $Root "backend") "src\Conciliator.Functions"
$functionsDllPattern = Join-Path $functionsDirPattern "bin\output\Conciliator.Functions.dll"
$frontendDirPattern = Join-Path $Root "frontend"

$stoppedFunctionsByPath = Stop-ProcessesByPatterns -Patterns @(
    $functionsDirPattern,
    $functionsDllPattern,
    "azure-functions-core-tools\\lib\\main.js start --port 7071",
    "func start --port 7071"
) -Name "Functions"

$stoppedFrontendByPath = Stop-ProcessesByPatterns -Patterns @(
    $frontendDirPattern,
    "ng serve --port 4200"
) -Name "Frontend"

$stoppedFunctionsByPort = Stop-PortListeners -Ports @(7071) -Name "Functions"
$stoppedFrontendByPort = Stop-PortListeners -Ports @(4200) -Name "Frontend"

$totalStopped = $stoppedFunctionsByPath + $stoppedFrontendByPath + $stoppedFunctionsByPort + $stoppedFrontendByPort
if ($totalStopped -gt 0) {
    Write-Host "  Stopped $totalStopped stale processes." -ForegroundColor Green
} else {
    Write-Host "  No stale processes detected." -ForegroundColor DarkGray
}

# -------------------------------------------------------
# 1. Docker Compose - Cosmos DB Emulator + Azurite
# -------------------------------------------------------
Write-Host "[1/5] Starting Docker containers (Cosmos DB + Azurite)..." -ForegroundColor Yellow

$dockerCompose = Join-Path $Root "docker-compose.yml"
if (-not (Test-Path $dockerCompose)) {
    Write-Host "  ERROR: docker-compose.yml not found at $Root" -ForegroundColor Red
    exit 1
}

docker compose -f $dockerCompose up -d 2>&1 | ForEach-Object { Write-Host "  $_" -ForegroundColor DarkGray }

if ($LASTEXITCODE -ne 0) {
    Write-Host "  WARNING: Docker compose failed. Make sure Docker Desktop is running." -ForegroundColor Red
    Write-Host "  Continuing without Docker - backend will fail to connect to Cosmos DB." -ForegroundColor Red
} else {
    Write-Host "  Docker containers started." -ForegroundColor Green

    Write-Host "  Waiting for Cosmos DB and Azurite readiness..." -ForegroundColor DarkGray
    $null = Wait-ContainerHealthy -ContainerName "conciliator-cosmos" -TimeoutSec 360
    $null = Wait-ContainerHealthy -ContainerName "conciliator-azurite" -TimeoutSec 180
    $null = Wait-TcpPort -HostName "localhost" -Port 8081 -Name "Cosmos DB Emulator" -TimeoutSec 360
    $null = Wait-TcpPort -HostName "localhost" -Port 10000 -Name "Azurite Blob" -TimeoutSec 180
    $null = Wait-TcpPort -HostName "localhost" -Port 10001 -Name "Azurite Queue" -TimeoutSec 180
}

# -------------------------------------------------------
# 2. Backend - Restore + Build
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
# 3. Frontend - npm install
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
# 4. Start Backend - Azure Functions (background)
# -------------------------------------------------------
Write-Host ""
Write-Host "[4/5] Starting Azure Functions backend on port 7071..." -ForegroundColor Yellow

$functionsDir = Join-Path (Join-Path $backendDir "src") "Conciliator.Functions"
$backendLog = Join-Path $Root "backend.log"
$backendErrorLog = Join-Path $Root "backend-error.log"

Set-Content -Path $backendLog -Value ""
Set-Content -Path $backendErrorLog -Value ""

$backendCommand = 'Set-Location "{0}"; func start --port 7071' -f $functionsDir
$backendProcess = Start-Process -FilePath "powershell" -ArgumentList "-NoProfile", "-Command", $backendCommand `
    -PassThru -NoNewWindow -RedirectStandardOutput $backendLog -RedirectStandardError $backendErrorLog

Write-Host "  Azure Functions starting (PID: $($backendProcess.Id))..." -ForegroundColor Green
Write-Host "  Logs: backend.log / backend-error.log" -ForegroundColor DarkGray

# -------------------------------------------------------
# 5. Start Frontend - Angular dev server (background)
# -------------------------------------------------------
Write-Host ""
Write-Host "[5/5] Starting Angular dev server on port 4200..." -ForegroundColor Yellow

$frontendLog = Join-Path $Root "frontend.log"
$frontendErrorLog = Join-Path $Root "frontend-error.log"

Set-Content -Path $frontendLog -Value ""
Set-Content -Path $frontendErrorLog -Value ""

$frontendProcess = Start-Process -FilePath "npx" -ArgumentList "ng", "serve", "--port", "4200", "--open" `
    -WorkingDirectory $frontendDir `
    -PassThru -NoNewWindow -RedirectStandardOutput $frontendLog -RedirectStandardError $frontendErrorLog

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
Write-Host "    docker compose down" -ForegroundColor DarkGray
Write-Host ""

if ($Interactive) {
    Write-Host "Press Ctrl+C or Enter to stop all services..." -ForegroundColor Yellow
    Read-Host

    Write-Host "Stopping services..." -ForegroundColor Yellow
    Stop-Process -Id $backendProcess.Id -ErrorAction SilentlyContinue
    Stop-Process -Id $frontendProcess.Id -ErrorAction SilentlyContinue
    Write-Host "Services stopped. Docker containers are still running (run 'docker compose down' to stop)." -ForegroundColor Green
} else {
    Write-Host "Startup script completed. Services continue running in background." -ForegroundColor Green
}


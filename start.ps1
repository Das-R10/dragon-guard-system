# DragonGuard - One-command launcher
# Starts backend, dashboard, and agent in a single terminal with colored output
# Usage: .\start.ps1 [--no-agent] [--setup]

param(
    [switch]$NoAgent,
    [switch]$Setup
)

$ROOT    = $PSScriptRoot
$BACKEND = Join-Path $ROOT "DragonGuard.Backend"
$DASH    = Join-Path $ROOT "DragonGuard.Dashboard"
$AGENT   = Join-Path $ROOT "DragonGuard"

# Colors
function Write-Header($msg) { Write-Host "`n  $msg" -ForegroundColor Cyan }
function Write-Ok($msg)     { Write-Host "  [OK]  $msg" -ForegroundColor Green }
function Write-Warn($msg)   { Write-Host "  [!!]  $msg" -ForegroundColor Yellow }
function Write-Err($msg)    { Write-Host "  [ERR] $msg" -ForegroundColor Red }
function Write-Info($msg)   { Write-Host "  [--]  $msg" -ForegroundColor Gray }

# Banner
Clear-Host
Write-Host ""
Write-Host "  ██████╗ ██████╗  █████╗  ██████╗  ██████╗ ███╗  ██╗" -ForegroundColor DarkCyan
Write-Host "  ██╔══██╗██╔══██╗██╔══██╗██╔════╝ ██╔═══██╗████╗ ██║" -ForegroundColor DarkCyan
Write-Host "  ██║  ██║██████╔╝███████║██║  ███╗██║   ██║██╔██╗██║" -ForegroundColor DarkCyan
Write-Host "  ██║  ██║██╔══██╗██╔══██║██║   ██║██║   ██║██║╚████║" -ForegroundColor DarkCyan
Write-Host "  ██████╔╝██║  ██║██║  ██║╚██████╔╝╚██████╔╝██║ ╚███║" -ForegroundColor DarkCyan
Write-Host "  ╚═════╝ ╚═╝  ╚═╝╚═╝  ╚═╝ ╚═════╝  ╚═════╝ ╚═╝  ╚══╝" -ForegroundColor DarkCyan
Write-Host "  GUARD" -ForegroundColor Cyan
Write-Host ""

# Prerequisite checks
Write-Header "Checking prerequisites..."

$missing = @()

if (-not (Get-Command python -ErrorAction SilentlyContinue)) { $missing += "Python 3 (https://python.org)" }
if (-not (Get-Command node   -ErrorAction SilentlyContinue)) { $missing += "Node.js (https://nodejs.org)" }
if (-not $NoAgent -and -not (Get-Command dotnet -ErrorAction SilentlyContinue)) { $missing += ".NET 6 SDK (https://dotnet.microsoft.com)" }

if ($missing.Count -gt 0) {
    Write-Err "Missing prerequisites:"
    $missing | ForEach-Object { Write-Host "      - $_" -ForegroundColor Red }
    exit 1
}

Write-Ok "Python: $(python --version 2>&1)"
Write-Ok "Node:   $(node --version)"
if (-not $NoAgent) { Write-Ok ".NET:   $(dotnet --version)" }

# First-time setup
if ($Setup) {
    Write-Header "Running first-time setup..."

    # Backend .env
    $env_file = Join-Path $BACKEND ".env"
    if (-not (Test-Path $env_file)) {
        $secret = -join ((65..90) + (97..122) + (48..57) | Get-Random -Count 40 | ForEach-Object { [char]$_ })
        $master = -join ((65..90) + (97..122) + (48..57) | Get-Random -Count 24 | ForEach-Object { [char]$_ })
@"
DATABASE_URL=sqlite:///./dragonguard.db
SECRET_KEY=$secret
MASTER_KEY=$master
"@ | Set-Content $env_file
        Write-Ok "Created .env with random secrets"
        Write-Warn "Master key: $master  (save this - needed for /provision/company)"
    } else {
        Write-Info ".env already exists, skipping"
    }

    # Python venv
    $venv = Join-Path $BACKEND "venv"
    if (-not (Test-Path $venv)) {
        Write-Info "Creating Python virtualenv..."
        python -m venv $venv
        & "$venv\Scripts\pip" install -r (Join-Path $BACKEND "requirements.txt") -q
        Write-Ok "Python dependencies installed"
    } else {
        Write-Info "venv exists, skipping pip install"
    }

    # Node modules
    $nm = Join-Path $DASH "node_modules"
    if (-not (Test-Path $nm)) {
        Write-Info "Installing npm packages..."
        Push-Location $DASH
        npm install --silent
        Pop-Location
        Write-Ok "npm packages installed"
    } else {
        Write-Info "node_modules exists, skipping npm install"
    }

    Write-Ok "Setup complete. Run .\start.ps1 to launch."
    Write-Host ""
    Write-Info "Next: provision your company account:"
    Write-Host "  Invoke-RestMethod -Method POST http://localhost:8000/provision/company \" -ForegroundColor Gray
    Write-Host "    -Headers @{'x-master-key'='<MASTER_KEY>'} \" -ForegroundColor Gray
    Write-Host "    -Body (@{company_name='Acme';admin_email='admin@acme.com';admin_password='pass'} | ConvertTo-Json) \" -ForegroundColor Gray
    Write-Host "    -ContentType 'application/json'" -ForegroundColor Gray
    exit 0
}

# Check setup has been done
$venv = Join-Path $BACKEND "venv"
if (-not (Test-Path $venv)) {
    Write-Warn "Virtualenv not found. Run .\start.ps1 --setup first."
    exit 1
}
if (-not (Test-Path (Join-Path $DASH "node_modules"))) {
    Write-Warn "node_modules not found. Run .\start.ps1 --setup first."
    exit 1
}

# Launch
Write-Header "Starting services..."

$jobs = @()

# Backend
$jobs += Start-Job -Name "backend" -ScriptBlock {
    param($dir, $venv)
    Set-Location $dir
    & "$venv\Scripts\uvicorn" app.main:app --port 8000 2>&1
} -ArgumentList $BACKEND, $venv

Write-Ok "Backend   -> http://localhost:8000  (docs: http://localhost:8000/docs)"

# Dashboard (short delay so backend is up first)
Start-Sleep -Milliseconds 800
$jobs += Start-Job -Name "dashboard" -ScriptBlock {
    param($dir)
    Set-Location $dir
    npm run dev 2>&1
} -ArgumentList $DASH

Write-Ok "Dashboard -> http://localhost:5173"

# Agent (optional, Windows only, needs dotnet)
if (-not $NoAgent) {
    $agentKey = (Get-ItemProperty "HKLM:\SOFTWARE\DragonGuard" -ErrorAction SilentlyContinue).CompanyToken
    if (-not $agentKey) {
        Write-Warn "Agent: No CompanyToken in registry - skipping agent start."
        Write-Info "To set it:  reg add `"HKLM\SOFTWARE\DragonGuard`" /v CompanyToken /t REG_SZ /d `"<token>`" /f"
        Write-Info "Then rerun: .\start.ps1"
    } else {
        $jobs += Start-Job -Name "agent" -ScriptBlock {
            param($dir)
            Set-Location $dir
            dotnet run -- --console 2>&1
        } -ArgumentList $AGENT
        Write-Ok "Agent     -> running (console mode)"
    }
} else {
    Write-Info "Agent skipped (--no-agent flag)"
}

# Log tailing
Write-Host ""
Write-Host "  ---------------------------------------------" -ForegroundColor DarkGray
Write-Host "  Ctrl+C to stop all services" -ForegroundColor DarkGray
Write-Host "  ---------------------------------------------" -ForegroundColor DarkGray
Write-Host ""

$colors = @{
    backend   = "Cyan"
    dashboard = "Magenta"
    agent     = "Yellow"
}

try {
    while ($true) {
        foreach ($job in $jobs) {
            $lines = Receive-Job -Job $job -ErrorAction SilentlyContinue
            foreach ($line in $lines) {
                if ($line) {
                    $color = if ($colors[$job.Name]) { $colors[$job.Name] } else { "Gray" }
                    Write-Host "  [$($job.Name.PadRight(9))] $line" -ForegroundColor $color
                }
            }
        }
        # Check for crashed jobs
        foreach ($job in $jobs) {
            if ($job.State -eq "Failed") {
                Write-Err "$($job.Name) crashed. Check output above."
            }
        }
        Start-Sleep -Milliseconds 300
    }
} finally {
    Write-Host ""
    Write-Header "Shutting down..."
    $jobs | ForEach-Object {
        Stop-Job -Job $_
        Remove-Job -Job $_
        Write-Ok "Stopped $($_.Name)"
    }
    Write-Host ""
}

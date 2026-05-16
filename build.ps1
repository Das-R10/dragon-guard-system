<#
.SYNOPSIS
    DragonGuard Complete Build Script

.DESCRIPTION
    Builds all components of DragonGuard and creates a unified MSI installer.
    Requires: Python 3, Node.js, .NET 6 SDK, WiX Toolset

.PARAMETER Clean
    Clean build outputs before building.

.PARAMETER SkipTests
    Skip running tests (if any exist).

.PARAMETER Configuration
    Build configuration (Debug or Release). Default: Release
#&gt;

[CmdletBinding()]
param(
    [switch]$Clean,
    [switch]$SkipTests,
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "Continue"

# Colors
function Write-Header($msg) { Write-Host "`n  === $msg ===" -ForegroundColor Cyan }
function Write-Ok($msg) { Write-Host "  [OK] $msg" -ForegroundColor Green }
function Write-Warn($msg) { Write-Host "  [WARN] $msg" -ForegroundColor Yellow }
function Write-Err($msg) { Write-Host "  [ERR] $msg" -ForegroundColor Red }
function Write-Info($msg) { Write-Host "  [INFO] $msg" -ForegroundColor Gray }

# Paths
$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$DashboardDir = Join-Path $RootDir "DragonGuard.Dashboard"
$BackendDir = Join-Path $RootDir "DragonGuard.Backend"
$AgentDir = Join-Path $RootDir "DragonGuard"
$LauncherDir = Join-Path $RootDir "DragonGuard.Launcher"
$InstallerDir = Join-Path $RootDir "DragonGuard.Installer"
$OutputDir = Join-Path $RootDir "output"

# Ensure output directory exists
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

# Banner
Write-Host ""
Write-Host "  ██████╗ ██████╗  █████╗  ██████╗  ██████╗ ███╗  ██╗" -ForegroundColor DarkCyan
Write-Host "  ██╔══██╗██╔══██╗██╔══██╗██╔════╝ ██╔═══██╗████╗ ██║" -ForegroundColor DarkCyan
Write-Host "  ██║  ██║██████╔╝███████║██║  ███╗██║   ██║██╔██╗██║" -ForegroundColor DarkCyan
Write-Host "  ██║  ██║██╔══██╗██╔══██║██║   ██║██║   ██║██║╚████║" -ForegroundColor DarkCyan
Write-Host "  ██████╔╝██║  ██║██║  ██║╚██████╔╝╚██████╔╝██║ ╚███║" -ForegroundColor DarkCyan
Write-Host "  ╚═════╝ ╚═╝  ╚═╝╚═╝  ╚═╝ ╚═════╝  ╚═════╝ ╚═╝  ╚══╝" -ForegroundColor DarkCyan
Write-Host "  BUILD SYSTEM" -ForegroundColor Cyan
Write-Host ""

# Prerequisites check
Write-Header "Checking Prerequisites"

$prereqs = @{
    "python" = "Python"
    "node" = "Node.js"
    "dotnet" = ".NET SDK"
    "candle" = "WiX Toolset"
}

$missing = @()
foreach ($cmd in $prereqs.Keys) {
    $found = Get-Command $cmd -ErrorAction SilentlyContinue
    if (-not $found) {
        $missing += $prereqs[$cmd]
    } else {
        $version = switch ($cmd) {
            "python" { python --version 2>&1 }
            "node" { node --version }
            "dotnet" { dotnet --version }
            "candle" { "WiX installed" }
        }
        Write-Ok "$($prereqs[$cmd]): $version"
    }
}

if ($missing.Count -gt 0) {
    Write-Err "Missing prerequisites: $($missing -join ', ')"
    exit 1
}

# Clean build
if ($Clean) {
    Write-Header "Cleaning Build Outputs"

    $cleanPaths = @(
        (Join-Path $DashboardDir "dist"),
        (Join-Path $DashboardDir "dist"),
        (Join-Path $AgentDir "bin"),
        (Join-Path $AgentDir "obj"),
        (Join-Path $AgentDir "publish"),
        (Join-Path $LauncherDir "bin"),
        (Join-Path $LauncherDir "obj"),
        (Join-Path $LauncherDir "publish"),
        (Join-Path $BackendDir "dist"),
        (Join-Path $BackendDir "__pycache__"),
        (Join-Path $BackendDir "build"),
        (Join-Path $BackendDir "*.spec"),
        $OutputDir
    )

    foreach ($path in $cleanPaths) {
        if (Test-Path $path) {
            Remove-Item -Recurse -Force $path
            Write-Info "Removed: $path"
        }
    }

    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
}

# Phase 1: Build Dashboard
Write-Header "Phase 1: Building Dashboard"

Push-Location $DashboardDir

try {
    Write-Info "Installing npm dependencies..."
    npm ci --silent 2>&1
    if ($LASTEXITCODE -ne 0) {
        npm install --silent 2>&1
    }

    Write-Info "Building production bundle..."
    npm run build 2>&1 | Out-Null

    if (-not (Test-Path (Join-Path $DashboardDir "dist" "index.html"))) {
        Write-Err "Dashboard build failed - index.html not found"
        exit 1
    }

    Write-Ok "Dashboard built successfully"
}
finally {
    Pop-Location
}

# Phase 2: Build Backend (PyInstaller)
Write-Header "Phase 2: Building Backend (PyInstaller)"

Push-Location $BackendDir

try {
    Write-Info "Setting up Python virtual environment..."

    if (-not (Test-Path "venv")) {
        python -m venv venv
    }

    $pip = Join-Path $BackendDir "venv\Scripts\pip.exe"
    & $pip install -r requirements.txt -q 2>&1
    & $pip install pyinstaller -q 2>&1

    Write-Info "Running PyInstaller..."
    $pyinstaller = Join-Path $BackendDir "venv\Scripts\pyinstaller.exe"
    & $pyinstaller DragonGuardBackend.spec --clean --noconfirm 2>&1 | Out-Null

    $backendExe = Join-Path $BackendDir "dist\DragonGuardBackend.exe"
    if (-not (Test-Path $backendExe)) {
        Write-Err "PyInstaller failed - output not found"
        exit 1
    }

    # Verify it runs
    Write-Info "Verifying backend executable..."
    $testOutput = & $backendExe --help 2>&1
    if ($LASTEXITCODE -eq 0 -or $testOutput -like "*DragonGuard*") {
        Write-Ok "Backend executable built and verified"
    } else {
        Write-Warn "Backend built but verification inconclusive"
    }
}
finally {
    Pop-Location
}

# Phase 3: Publish Agent Service
Write-Header "Phase 3: Publishing Agent Service"

Push-Location $AgentDir

try {
    Write-Info "Publishing DragonGuard Agent..."
    dotnet publish -c $Configuration --self-contained false -o "publish" /p:PublishSingleFile=true 2>&1 | Out-Null

    $agentExe = Join-Path $AgentDir "publish\DragonGuard.exe"
    if (-not (Test-Path $agentExe)) {
        Write-Err "Agent publish failed"
        exit 1
    }

    Write-Ok "Agent published successfully"
}
finally {
    Pop-Location
}

# Phase 4: Build Launcher
Write-Header "Phase 4: Building Launcher"

Push-Location $LauncherDir

try {
    Write-Info "Building DragonGuard Launcher..."
    dotnet publish -c $Configuration --self-contained false -o "publish" /p:PublishSingleFile=true 2>&1 | Out-Null

    $launcherExe = Join-Path $LauncherDir "publish\DragonGuardLauncher.exe"
    if (-not (Test-Path $launcherExe)) {
        Write-Err "Launcher build failed"
        exit 1
    }

    Write-Ok "Launcher built successfully"
}
finally {
    Pop-Location
}

# Phase 5: Build MSI Installer
Write-Header "Phase 5: Building MSI Installer"

Push-Location $InstallerDir

try {
    # Check if we have candle.exe (WiX 3.x) or wix.exe (WiX 4.x)
    $wix4 = Get-Command "wix" -ErrorAction SilentlyContinue
    $wix3 = Get-Command "candle" -ErrorAction SilentlyContinue

    if ($wix4) {
        Write-Info "Using WiX 4.x (wix build)..."
        wix build Package.wxs -o "$OutputDir\DragonGuard-Setup.msi" 2>&1 | Out-Null
    }
    elseif ($wix3) {
        Write-Info "Using WiX 3.x (candle + light)..."
        candle Package.wxs -out "$OutputDir\Package.wixobj" 2>&1 | Out-Null
        light "$OutputDir\Package.wixobj" -out "$OutputDir\DragonGuard-Setup.msi" 2>&1 | Out-Null
    }
    else {
        Write-Warn "WiX Toolset not found - skipping MSI creation"
        Write-Info "You can manually create the installer using the published files:"
        Write-Info "  - Agent: $AgentDir\publish\DragonGuard.exe"
        Write-Info "  - Backend: $BackendDir\dist\DragonGuardBackend.exe"
        Write-Info "  - Launcher: $LauncherDir\publish\DragonGuardLauncher.exe"
    }

    $msiPath = Join-Path $OutputDir "DragonGuard-Setup.msi"
    if (Test-Path $msiPath) {
        $msiSize = (Get-Item $msiPath).Length / 1MB
        Write-Ok "MSI created: $msiPath ($([math]::Round($msiSize, 2)) MB)"
    } else {
        Write-Warn "MSI not created - see warnings above"
    }
}
finally {
    Pop-Location
}

# Summary
Write-Header "Build Complete"

Write-Host ""
Write-Host "  Output Directory: $OutputDir" -ForegroundColor White
Write-Host ""

$artifacts = @{
    "Dashboard" = Join-Path $DashboardDir "dist\index.html"
    "Backend" = Join-Path $BackendDir "dist\DragonGuardBackend.exe"
    "Agent" = Join-Path $AgentDir "publish\DragonGuard.exe"
    "Launcher" = Join-Path $LauncherDir "publish\DragonGuardLauncher.exe"
    "Installer" = Join-Path $OutputDir "DragonGuard-Setup.msi"
}

foreach ($name in $artifacts.Keys) {
    $path = $artifacts[$name]
    $exists = Test-Path $path
    $status = if ($exists) { "✓" } else { "✗" }
    $color = if ($exists) { "Green" } else { "Red" }
    Write-Host "  $status $name" -ForegroundColor $color
}

Write-Host ""
Write-Host "  Install command:" -ForegroundColor Cyan
Write-Host "    msiexec /i `"$OutputDir\DragonGuard-Setup.msi`" COMPANY_TOKEN=`"your_token_here`" /quiet" -ForegroundColor Gray
Write-Host ""

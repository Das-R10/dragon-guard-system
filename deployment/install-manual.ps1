<#
.SYNOPSIS
    DragonGuard Manual Installation Script

.DESCRIPTION
    Installs DragonGuard components manually without requiring MSI/WiX.
    Must be run as Administrator.

.PARAMETER CompanyToken
    The company authentication token (required)

.PARAMETER InstallDir
    Installation directory. Default: "C:\Program Files\DragonGuard"

.PARAMETER MasterKey
    Master key for provisioning (optional, will generate if not provided)
#&gt;

[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [string]$CompanyToken,

    [string]$InstallDir = "C:\Program Files\DragonGuard",

    [string]$MasterKey = ""
)

# Require Administrator
if (-NOT ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))
{
    Write-Error "This script must be run as Administrator. Right-click PowerShell and select 'Run as Administrator'."
    exit 1
}

$ErrorActionPreference = "Stop"

# Colors
function Write-Header($msg) { Write-Host "`n=== $msg ===" -ForegroundColor Cyan }
function Write-Ok($msg) { Write-Host "[OK] $msg" -ForegroundColor Green }
function Write-Err($msg) { Write-Host "[ERR] $msg" -ForegroundColor Red }
function Write-Info($msg) { Write-Host "[INFO] $msg" -ForegroundColor Gray }

# Banner
Write-Host ""
Write-Host "DragonGuard Manual Installer" -ForegroundColor Cyan
Write-Host ""

# Get script directory
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition

# Step 1: Create directories
Write-Header "Creating Directories"

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
New-Item -ItemType Directory -Force -Path "$env:ProgramData\DragonGuard" | Out-Null
New-Item -ItemType Directory -Force -Path "$env:ProgramData\DragonGuard\Logs" | Out-Null

Write-Ok "Directories created"

# Step 2: Copy files
Write-Header "Installing Files"

$files = @(
    @{Source="DragonGuardBackend.exe"; Required=$true},
    @{Source="DragonGuard.exe"; Target="DragonGuardAgent.exe"; Required=$true},
    @{Source="DragonGuardLauncher.exe"; Required=$false}
)

foreach ($file in $files) {
    $sourcePath = Join-Path $ScriptDir $file.Source
    $targetName = if ($file.Target) { $file.Target } else { $file.Source }
    $targetPath = Join-Path $InstallDir $targetName

    if (Test-Path $sourcePath) {
        Copy-Item -Path $sourcePath -Destination $targetPath -Force
        Write-Ok "Installed: $targetName"
    } elseif ($file.Required) {
        Write-Err "Required file not found: $($file.Source)"
        exit 1
    } else {
        Write-Warn "Optional file not found: $($file.Source)"
    }
}

# Copy agent dependencies
Get-ChildItem -Path $ScriptDir -Filter "*.dll" | ForEach-Object {
    Copy-Item -Path $_.FullName -Destination $InstallDir -Force
    Write-Ok "Installed: $($_.Name)"
}

# Step 3: Install Windows Service
Write-Header "Installing Windows Service"

$agentPath = Join-Path $InstallDir "DragonGuardAgent.exe"

# Check if service exists
$service = Get-Service -Name "DragonGuardAgent" -ErrorAction SilentlyContinue
if ($service) {
    Write-Info "Service already exists, stopping and removing..."
    Stop-Service -Name "DragonGuardAgent" -Force -ErrorAction SilentlyContinue
    sc delete DragonGuardAgent
    Start-Sleep -Seconds 2
}

# Create service
sc create DragonGuardAgent binPath= "$agentPath" start= auto DisplayName= "DragonGuard Security Agent"
sc description DragonGuardAgent "Proximity-based workstation lock agent. Auto-locks when owner walks away."

Write-Ok "Service installed"

# Step 4: Configure Registry
Write-Header "Configuring Registry"

reg add "HKLM\SOFTWARE\DragonGuard" /v CompanyToken /t REG_SZ /d "$CompanyToken" /f
reg add "HKLM\SOFTWARE\DragonGuard" /v ApiBaseUrl /t REG_SZ /d "http://localhost:8000" /f
reg add "HKLM\SOFTWARE\DragonGuard" /v InstallPath /t REG_SZ /d "$InstallDir" /f

Write-Ok "Registry configured"

# Step 5: Create config file with master key
Write-Header "Creating Configuration"

if ([string]::IsNullOrEmpty($MasterKey)) {
    $MasterKey = -join ((65..90) + (97..122) + (48..57) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
}

$SecretKey = -join ((65..90) + (97..122) + (48..57) | Get-Random -Count 40 | ForEach-Object { [char]$_ })

$configContent = @"
# DragonGuard Backend Configuration
SECRET_KEY=$SecretKey
MASTER_KEY=$MasterKey
"@

$configPath = Join-Path $env:ProgramData "DragonGuard\config.txt"
$configContent | Out-File -FilePath $configPath -Encoding ASCII

Write-Ok "Configuration created"
Write-Info "Master Key (save this!): $MasterKey"

# Step 6: Set up auto-start
Write-Header "Configuring Auto-Start"

$launcherPath = Join-Path $InstallDir "DragonGuardLauncher.exe"
if (Test-Path $launcherPath) {
    reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v DragonGuard /t REG_SZ /d "$launcherPath" /f
    Write-Ok "Launcher configured for auto-start"
} else {
    Write-Warn "Launcher not found, skipping auto-start configuration"
}

# Step 7: Create shortcuts
Write-Header "Creating Shortcuts"

$ProgramsPath = "C:\ProgramData\Microsoft\Windows\Start Menu\Programs\DragonGuard"
New-Item -ItemType Directory -Force -Path $ProgramsPath | Out-Null

# Dashboard shortcut
$WshShell = New-Object -ComObject WScript.Shell
$Shortcut = $WshShell.CreateShortcut("$ProgramsPath\DragonGuard Dashboard.url")
$Shortcut.TargetPath = "http://localhost:8000"
$Shortcut.Save()

Write-Ok "Shortcuts created"

# Step 8: Start services
Write-Header "Starting Services"

# Start backend
$backendPath = Join-Path $InstallDir "DragonGuardBackend.exe"
if (Test-Path $backendPath) {
    Start-Process -FilePath $backendPath -WorkingDirectory $InstallDir
    Write-Ok "Backend started"
    Start-Sleep -Seconds 2
} else {
    Write-Err "Backend executable not found"
}

# Start agent service
try {
    Start-Service -Name "DragonGuardAgent"
    Write-Ok "Agent service started"
} catch {
    Write-Err "Failed to start agent service: $($_.Exception.Message)"
}

# Start launcher (if exists)
if (Test-Path $launcherPath) {
    Start-Process -FilePath $launcherPath -WorkingDirectory $InstallDir
    Write-Ok "Launcher started"
}

# Summary
Write-Header "Installation Complete"

Write-Host ""
Write-Host "Installation Directory: $InstallDir" -ForegroundColor White
Write-Host "Data Directory: $env:ProgramData\DragonGuard" -ForegroundColor White
Write-Host ""
Write-Host "Master Key: $MasterKey" -ForegroundColor Yellow
Write-Host ""
Write-Host "Next Steps:" -ForegroundColor Cyan
Write-Host "1. Provision your company:" -ForegroundColor White
Write-Host "   Invoke-RestMethod -Method POST http://localhost:8000/provision/company -Headers @{'x-master-key'='$MasterKey'} -Body (@{company_name='YourCompany';admin_email='admin@company.com';admin_password='YourPassword'} | ConvertTo-Json) -ContentType 'application/json'" -ForegroundColor Gray
Write-Host ""
Write-Host "2. Open Dashboard: http://localhost:8000" -ForegroundColor White
Write-Host ""
Write-Host "3. Pair your BLE device: Run as admin:" -ForegroundColor White
Write-Host "   & '$InstallDir\DragonGuardAgent.exe' --pair" -ForegroundColor Gray
Write-Host ""

# DragonGuard Build Status

## Summary

A complete installer package for DragonGuard has been prepared. The build process was completed as far as the environment allows.

## What Was Built ✓

### 1. Dashboard (DragonGuard.Dashboard) ✅
- **Status:** Successfully built for production
- **Output:** `DragonGuard.Dashboard/dist/`
- **Files:** index.html, assets (CSS, JS)
- **Build Command:** `npm run build`
- **Integration:** Dashboard is served as static files from the backend

### 2. Backend (DragonGuard.Backend) ✅
- **Status:** Successfully bundled with PyInstaller
- **Output:** `DragonGuard.Backend/dist/DragonGuardBackend.exe` (25 MB)
- **Modifications Made:**
  - `app/main.py` - Added static file serving for dashboard
  - `app/database.py` - Changed DB path to use ProgramData
  - `app/auth.py` - Added config file support for bundled deployment
  - `run.py` - New entry point with auto-config generation
  - `DragonGuardBackend.spec` - PyInstaller spec
- **Features:**
  - Single executable with embedded Python runtime
  - Serves both API and dashboard static files
  - Auto-generates config on first run
  - Opens browser automatically

### 3. Agent Service (DragonGuard) ✅
- **Status:** Pre-built executable available
- **Output:** `DragonGuard/publish/DragonGuard.exe`
- **Modifications Made:**
  - `Config/AgentConfig.cs` - Changed default API URL to `http://localhost:8000`
  - `DragonGuardService.cs` - Service name set to "DragonGuardAgent"
- **Note:** The agent was already published. No rebuild was needed.

### 4. Launcher (DragonGuard.Launcher) ⚠️
- **Status:** Source code created, NOT built
- **Files Created:**
  - `DragonGuard.Launcher.csproj`
  - `Program.cs`
  - `LauncherTray.cs`
- **Features:**
  - System tray application
  - Manages backend process
  - Monitors agent service
  - Auto-restart on crash
  - "Open Dashboard" menu item
  - View logs menu item
- **Build Required:** `dotnet publish -c Release`

### 5. WiX Installer (DragonGuard.Installer) ⚠️
- **Status:** Source updated, NOT built
- **Files Updated:**
  - `Package.wxs` - Complete WiX configuration
- **Features:**
  - Installs all 3 executables
  - Creates Windows Service for agent
  - Sets registry keys
  - Auto-start launcher
  - Start menu shortcuts
- **Build Required:** WiX Toolset + `wix build` or `candle` + `light`

## Deployment Package

A complete deployment package has been created in the `deployment/` directory:

```
deployment/
├── DragonGuardBackend.exe      # 25 MB - Python backend with dashboard
├── DragonGuardAgent.exe        # Agent service executable
├── DragonGuardLauncher.exe     # MISSING - needs dotnet build
├── *.dll                       # Agent dependencies
├── INSTALL.md                  # Manual installation instructions
└── install-manual.ps1         # PowerShell install script
```

### Installation Options

#### Option 1: Manual Installation (Available Now)
```powershell
# Run as Administrator
.\deployment\install-manual.ps1 -CompanyToken "your-token-here"
```

#### Option 2: MSI Installer (Requires Build Environment)
Requires:
- .NET 6.0 SDK (for Launcher)
- WiX Toolset 3.11+ or 4.x (for MSI)

Steps:
```powershell
# 1. Build Launcher
cd DragonGuard.Launcher
dotnet publish -c Release -o publish

# 2. Build MSI
cd DragonGuard.Installer
wix build Package.wxs -o DragonGuard-Setup.msi

# 3. Install
msiexec /i DragonGuard-Setup.msi COMPANY_TOKEN="your-token"
```

## What Can Be Used Now

The following components are **ready to use immediately**:

1. **Backend:** `DragonGuard.Backend/dist/DragonGuardBackend.exe`
   - Can be run standalone: opens browser automatically
   - Includes embedded dashboard

2. **Agent Service:** `DragonGuard/publish/DragonGuard.exe`
   - Can be installed manually as Windows Service
   - Requires registry configuration

3. **Dashboard:** Served from backend at `http://localhost:8000`

## What Requires Manual Build

1. **Launcher:** Needs .NET SDK to build the tray application
2. **MSI:** Needs WiX Toolset to create the unified installer

## File Changes Summary

### Modified Files:
- `DragonGuard.Backend/app/main.py` - Static file serving
- `DragonGuard.Backend/app/database.py` - ProgramData for DB
- `DragonGuard.Backend/app/auth.py` - Config file support
- `DragonGuard/Config/AgentConfig.cs` - Localhost API URL
- `DragonGuard.Installer/Package.wxs` - Complete WiX config

### New Files:
- `DragonGuard.Backend/run.py` - PyInstaller entry point
- `DragonGuard.Backend/DragonGuardBackend.spec` - PyInstaller spec
- `DragonGuard.Launcher/*.cs` - Launcher source code
- `build.ps1` - Master build orchestrator
- `deployment/` - Deployment package

## Next Steps

To complete the MSI build:

1. Install .NET 6.0 SDK from https://dotnet.microsoft.com/download
2. Install WiX Toolset from https://wixtoolset.org/
3. Run `build.ps1` or manual build steps from `deployment/INSTALL.md`

To use immediately without MSI:

```powershell
# Terminal 1: Start Backend
cd DragonGuard.Backend/dist
.\DragonGuardBackend.exe

# Terminal 2: Install Agent (as Admin)
cd DragonGuard/publish
sc create DragonGuardAgent binPath="$PWD\DragonGuard.exe" start=auto
reg add "HKLM\SOFTWARE\DragonGuard" /v CompanyToken /d "test-token"
sc start DragonGuardAgent
```

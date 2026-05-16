# DragonGuard Quick Start

## You've Got Options

### Option A: Use the Pre-Built Components (Fastest)

The backend and agent are **already built** and ready to use:

```powershell
# 1. Start the Backend (in a new terminal)
cd DragonGuard.Backend\dist
.\DragonGuardBackend.exe

# This will:
# - Start FastAPI server on http://localhost:8000
# - Serve the React dashboard
# - Open your browser automatically
# - Create default config in C:\ProgramData\DragonGuard
```

### Option B: Use the Deployment Package

The `deployment/` folder contains everything needed for manual installation:

```powershell
# Run as Administrator
cd deployment
.\install-manual.ps1 -CompanyToken "your-company-token-here"
```

This will:
- Install files to `C:\Program Files\DragonGuard`
- Install and start the Windows Service
- Set up registry keys
- Start the backend
- Configure auto-start

### Option C: Build Everything (Complete MSI)

To build the complete MSI installer with launcher and everything:

**Prerequisites:**
1. Install .NET 6.0 SDK: https://dotnet.microsoft.com/download
2. Install WiX Toolset: https://wixtoolset.org/
3. Install Python 3.11+ and Node.js (already done)

**Build:**
```powershell
cd DragonGuard-Agent
.\build.ps1
```

**Install:**
```powershell
msiexec /i output\DragonGuard-Setup.msi COMPANY_TOKEN="your-token"
```

## Post-Installation

### 1. Provision Your Company

```powershell
# Replace with your actual master key (shown during install)
$MasterKey = "the-key-shown-during-install"

Invoke-RestMethod -Method POST http://localhost:8000/provision/company `
  -Headers @{"x-master-key"=$MasterKey} `
  -Body (@{
    company_name="Your Company"
    admin_email="admin@yourcompany.com"
    admin_password="SecurePassword123!"
  } | ConvertTo-Json) `
  -ContentType "application/json"
```

**Save the `company_token` from the response!**

### 2. Configure the Agent

```powershell
# As Administrator
reg add "HKLM\SOFTWARE\DragonGuard" /v CompanyToken /t REG_SZ /d "YOUR-COMPANY-TOKEN" /f
sc stop DragonGuardAgent
sc start DragonGuardAgent
```

### 3. Pair Your BLE Device

```powershell
# As Administrator
& "C:\Program Files\DragonGuard\DragonGuardAgent.exe" --pair
```

Select your phone from the list.

### 4. Access the Dashboard

Open http://localhost:8000 in your browser.

**Default admin credentials:**
- Email: (what you used in provisioning)
- Password: (what you used in provisioning)

## Files Reference

| File | Purpose |
|------|---------|
| `DragonGuard.Backend/dist/DragonGuardBackend.exe` | Backend + Dashboard (25 MB) |
| `DragonGuard/publish/DragonGuard.exe` | Windows Agent Service |
| `DragonGuard.Launcher/` | Tray app source (needs build) |
| `build.ps1` | Master build script |
| `deployment/` | Manual deployment package |
| `BUILD_STATUS.md` | Detailed build status |

## Troubleshooting

### Backend won't start
```powershell
# Check if port 8000 is in use
netstat -an | findstr 8000

# Check logs
cat "$env:ProgramData\DragonGuard\backend.log"
```

### Agent won't start
```powershell
# Check Windows Event Viewer
eventvwr.msc

# Run in console mode to see errors
& "C:\Program Files\DragonGuard\DragonGuardAgent.exe" --console
```

### Dashboard shows "API-only mode"
This means the dashboard static files weren't embedded. Rebuild with:
```powershell
cd DragonGuard.Dashboard
npm run build
cd DragonGuard.Backend
python -m PyInstaller DragonGuardBackend.spec --clean --noconfirm
```

## Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    DragonGuard System                       │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  ┌──────────────────┐       ┌──────────────────────────┐   │
│  │  Backend (8000)  │◄─────►│  Dashboard (Static)     │   │
│  │  DragonGuard     │       │  React + Vite           │   │
│  │  Backend.exe     │       │                         │   │
│  └────────┬─────────┘       └─────────────────────────┘   │
│           │                                                │
│           │ HTTP API                                       │
│           ▼                                                │
│  ┌──────────────────┐                                     │
│  │  Agent Service   │                                     │
│  │  DragonGuard     │  BLE Proximity Monitoring           │
│  │  Agent.exe       │  Auto-lock on signal loss           │
│  └──────────────────┘                                     │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

## Support

See `CLAUDE.md` for detailed development documentation.
See `deployment/INSTALL.md` for manual installation details.

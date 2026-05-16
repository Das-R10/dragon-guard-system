# DragonGuard Manual Installation Guide

Since the automated MSI build requires .NET SDK and WiX Toolset which are not available in this environment, here are the manual installation steps:

## Prerequisites for Building MSI

1. **.NET 6.0 SDK or later** - Download from https://dotnet.microsoft.com/download
2. **WiX Toolset v3.11 or v4.x** - Download from https://wixtoolset.org/
3. **Python 3.11+** - For running the backend build
4. **Node.js 18+** - For building the dashboard

## Build Steps

### Step 1: Build Dashboard (Completed ✓)
```powershell
cd DragonGuard.Dashboard
npm install
npm run build
```
Output: `DragonGuard.Dashboard/dist/`

### Step 2: Build Backend with PyInstaller (Completed ✓)
```powershell
cd DragonGuard.Backend
python -m pip install -r requirements.txt
python -m pip install pyinstaller
python -m PyInstaller DragonGuardBackend.spec --clean --noconfirm
```
Output: `DragonGuard.Backend/dist/DragonGuardBackend.exe`

### Step 3: Publish Agent Service
```powershell
cd DragonGuard
dotnet publish -c Release --self-contained false -o "publish" /p:PublishSingleFile=true
```
Output: `DragonGuard/publish/DragonGuard.exe`

### Step 4: Build Launcher (PENDING - Requires .NET SDK)
```powershell
cd DragonGuard.Launcher
dotnet publish -c Release --self-contained false -o "publish" /p:PublishSingleFile=true
```
Output: `DragonGuard.Launcher/publish/DragonGuardLauncher.exe`

### Step 5: Build MSI Installer (PENDING - Requires WiX)
```powershell
cd DragonGuard.Installer

# WiX 3.x
candle Package.wxs
light Package.wixobj -out DragonGuard-Setup.msi

# WiX 4.x
wix build Package.wxs -o DragonGuard-Setup.msi
```

## Manual Installation (Without MSI)

If you cannot build the MSI, you can manually install:

### 1. Create Installation Directory
```powershell
New-Item -ItemType Directory -Force -Path "C:\Program Files\DragonGuard"
```

### 2. Copy Files
```powershell
# Backend
copy DragonGuardBackend.exe "C:\Program Files\DragonGuard\"

# Agent (with all DLLs)
copy DragonGuard.exe "C:\Program Files\DragonGuard\DragonGuardAgent.exe"
copy *.dll "C:\Program Files\DragonGuard\"

# Launcher (after building)
copy DragonGuardLauncher.exe "C:\Program Files\DragonGuard\"
```

### 3. Install Windows Service
```powershell
# Run as Administrator
sc create DragonGuardAgent binPath= "C:\Program Files\DragonGuard\DragonGuardAgent.exe" start= auto DisplayName= "DragonGuard Security Agent"
sc description DragonGuardAgent "Proximity-based workstation lock agent"
sc start DragonGuardAgent
```

### 4. Set Registry Keys
```powershell
# Company token (required)
reg add "HKLM\SOFTWARE\DragonGuard" /v CompanyToken /t REG_SZ /d "your-company-token-here" /f
reg add "HKLM\SOFTWARE\DragonGuard" /v ApiBaseUrl /t REG_SZ /d "http://localhost:8000" /f
```

### 5. Create ProgramData Directory
```powershell
New-Item -ItemType Directory -Force -Path "$env:ProgramData\DragonGuard"
```

### 6. Auto-start Launcher
```powershell
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v DragonGuard /t REG_SZ /d "C:\Program Files\DragonGuard\DragonGuardLauncher.exe" /f
```

### 7. Start Services
```powershell
# Start backend (runs as user process)
Start-Process "C:\Program Files\DragonGuard\DragonGuardBackend.exe"

# Start agent service
sc start DragonGuardAgent

# Start launcher
Start-Process "C:\Program Files\DragonGuard\DragonGuardLauncher.exe"
```

## Files in This Deployment Package

| File | Purpose |
|------|---------|
| `DragonGuardBackend.exe` | FastAPI backend with embedded dashboard |
| `DragonGuardAgent.exe` | Windows service for BLE proximity monitoring |
| `*.dll` | Agent service dependencies |
| `DragonGuardLauncher.exe` | System tray launcher (PENDING - needs build) |

## Post-Installation

1. Open browser to `http://localhost:8000`
2. Provision company account:
   ```powershell
   Invoke-RestMethod -Method POST http://localhost:8000/provision/company `
     -Headers @{"x-master-key"="your-master-key"} `
     -Body (@{company_name="Acme";admin_email="admin@acme.com";admin_password="password"} | ConvertTo-Json) `
     -ContentType "application/json"
   ```
3. Login with admin credentials

## Troubleshooting

### Backend won't start
- Check if port 8000 is available: `netstat -an | findstr 8000`
- Check ProgramData permissions
- View logs: `%ProgramData%\DragonGuard\backend.log`

### Agent won't start
- Check Windows Event Viewer > Application
- Verify CompanyToken registry key exists
- Run `DragonGuardAgent.exe --console` to see errors

### Dashboard not loading
- Ensure backend is running on port 8000
- Check browser console for CORS errors
- Static files are embedded in the backend executable

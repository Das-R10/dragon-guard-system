# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

DragonGuard is an enterprise proximity-based laptop security platform with five main components:

1. **DragonGuard** (Windows Agent) - .NET 6 Windows service that monitors BLE proximity and locks workstation
2. **DragonGuard.Backend** - FastAPI Python backend with SQLite database
3. **DragonGuard.Dashboard** - React + Vite + TypeScript admin dashboard
4. **DragonGuard.Launcher** - .NET 6 WPF tray application for user-facing status and QR pairing
5. **DragonGuard.Installer** - WiX Toolset MSI installer that bundles all components

## Development Commands

### Initial Setup
```powershell
# Windows (recommended)
.\start.ps1 --setup

# Manual setup
# Backend
cd DragonGuard.Backend
python -m venv venv
venv\Scripts\pip install -r requirements.txt
# Dashboard
cd DragonGuard.Dashboard
npm install
```

### Running Services

**All services (PowerShell):**
```powershell
.\start.ps1              # Start backend + dashboard + agent
.\start.ps1 --no-agent   # Skip agent (useful for dashboard/backend dev)
```

### Build Commands

**Full production build (all components + MSI):**
```powershell
.\build.ps1              # Release build
.\build.ps1 -Clean       # Clean build
```

**Individual components:**
```bash
# Agent (Windows service)
cd DragonGuard
dotnet build -c Release
dotnet publish -c Release --self-contained false -o publish /p:PublishSingleFile=true

# Launcher (WPF tray app)
cd DragonGuard.Launcher
dotnet build -c Release

# Dashboard
cd DragonGuard.Dashboard
npm run build    # Production bundle to dist/

# Backend (PyInstaller bundle)
cd DragonGuard.Backend
python -m venv venv
venv\Scripts\pip install -r requirements.txt pyinstaller
venv\Scripts\pyinstaller DragonGuardBackend.spec --clean
```

**Backend only:**
```bash
cd DragonGuard.Backend
venv\Scripts\activate     # Windows
source venv/bin/activate  # macOS/Linux
uvicorn app.main:app --reload --port 8000
# API docs: http://localhost:8000/docs
```

**Dashboard only:**
```bash
cd DragonGuard.Dashboard
npm run dev    # http://localhost:5173
npm run build  # Production build
```

**Agent only:**
```bash
cd DragonGuard
dotnet run -- --console    # Foreground mode
dotnet run -- --pair       # BLE device pairing tool
dotnet build -c Release    # Build MSI-ready binary
```

### Provisioning (First-Time Setup)

```bash
# Create company + admin (requires MASTER_KEY from .env)
curl -X POST http://localhost:8000/provision/company \
  -H "x-master-key: <MASTER_KEY>" \
  -H "Content-Type: application/json" \
  -d '{"company_name": "Acme", "admin_email": "admin@acme.com", "admin_password": "pass"}'

# Set agent token (Windows registry)
reg add "HKLM\SOFTWARE\DragonGuard" /v CompanyToken /t REG_SZ /d "<token>" /f
reg add "HKLM\SOFTWARE\DragonGuard" /v ApiBaseUrl /t REG_SZ /d "http://localhost:8000" /f
```

## Architecture

### Agent (C# / .NET 6)

Windows service that runs as LocalSystem:

- **Program.cs** - Entry point, handles `--console` debug mode and `--pair` CLI
- **DragonGuardService.cs** - Windows Service lifecycle management
- **BLE/BleProximityMonitor.cs** - BLE RSSI monitoring with confidence model (weighted rolling average, dynamic calibration, lock hysteresis)
- **BLE/BlePairingTool.cs** - Interactive CLI for registering owner phone BLE MAC
- **Lock/WorkstationLock.cs** - Win32 LockWorkStation() wrapper
- **Telemetry/** - Device registration and heartbeat reporting (60s intervals)
- **Config/AgentConfig.cs** - Registry-based configuration

Registry config location: `HKLM\SOFTWARE\DragonGuard`

Key proximity detection logic:
- Calibration phase: collects 10 readings to establish median RSSI baseline
- Lock threshold: median - 15 dBm (auto-tuned per environment)
- Confidence model: 0.0-1.0 score with time-based decay (not raw RSSI)
- Lock trigger: confidence < 0.20 sustained for 6 seconds after 8s grace period
- Resilient to BLE throttling: uses last-seen timeout, not missed-scan count

### Backend (Python / FastAPI)

Modular FastAPI app with router-based organization:

- **main.py** - App factory, CORS middleware, router registration
- **database.py** - SQLAlchemy engine/session setup
- **models.py** - SQLAlchemy ORM models (Company, User, Device, Event)
- **auth.py** - JWT token generation/validation, password hashing
- **routers/**
  - **provision.py** - Company creation (requires MASTER_KEY header)
  - **auth.py** - Login, TOTP MFA setup/verify
  - **agent.py** - Device registration, heartbeat, event submission (Bearer token auth)
  - **dashboard.py** - Fleet view, device actions, event queries (JWT auth)

Auth types:
- **Master Key** - Provisioning only (x-master-key header)
- **Company Token** - Agent authentication (Bearer token)
- **JWT + TOTP** - Dashboard user authentication

### Dashboard (React / TypeScript / Vite)

Single-page app with client-side routing:

- **App.tsx** - Route definitions with PrivateRoute wrapper
- **api/client.ts** - Axios instance with JWT interceptor, auto-redirect on 401
- **pages/**
  - **Login.tsx** - Admin login with optional TOTP
  - **Fleet.tsx** - Device cards with online/offline status, freeze/unfreeze actions
  - **Events.tsx** - Paginated event log with filters
  - **Alerts.tsx** - Real-time security alert feed (15s auto-refresh)
- **components/Layout.tsx** - Navigation sidebar with active state

Vite dev server proxies `/api` to `http://localhost:8000` (see vite.config.ts).

## Key Integration Points

1. **Agent Registration** - Agent generates DeviceId on first run, registers with backend using CompanyToken
2. **Heartbeat Protocol** - Agent sends POST /agent/heartbeat every 60s; dashboard uses this for online status
3. **Event Flow** - Agent sends lock/unlock events to backend; dashboard polls for alerts
4. **Freeze Action** - Dashboard POSTs to freeze endpoint with TOTP code; agent receives this on next heartbeat (future: websocket)
5. **Database** - SQLite file (dragonguard.db) in backend directory; auto-created on first run

## Environment Configuration

Backend `.env`:
```
DATABASE_URL=sqlite:///./dragonguard.db
SECRET_KEY=<random-string>
MASTER_KEY=<random-string>
```

Dashboard auth stored in `localStorage` key: `dg_token`

## Additional Architecture Details

### Launcher (C# / .NET 6 / WPF)

User-facing tray application bundled with the MSI:

- **App.xaml / MainWindow.xaml** - WPF application entry point
- **Pages/** - Wizard-style onboarding flow:
  - **WelcomePage.xaml** - Initial welcome screen
  - **AccountSetupPage.xaml** - Company token / email setup
  - **QrPairingPage.xaml** - QR code display for BLE pairing
  - **StatusPage.xaml** - System tray status indicator
- **Services/**
  - **AgentService.cs** - Communicates with Windows service
  - **BleScanner.cs** - BLE advertisement scanner for pairing
  - **RegistryConfig.cs** - Reads/writes HKLM\SOFTWARE\DragonGuard

### Backend Database Schema (SQLite)

**Tables:**
- `companies` - Multi-tenant isolation (id, name, token_hash)
- `devices` - Registered agent devices (id, company_id, last_heartbeat, is_frozen)
- `events` - Audit log (device_id, event_type, timestamp)
- `admin_users` - Dashboard admins (email, password_hash, totp_secret)
- `pairing_tokens` - Temporary tokens for BLE pairing workflow (token, device_id, phone_mac_address, status, expires_at)

### Authentication Flow

1. **Provisioning** - POST /provision/company with `x-master-key` header creates company + first admin
2. **Admin Login** - POST /auth/login returns JWT + TOTP secret (if enabled)
3. **Agent Auth** - Company token (plain text) sent as Bearer header for /agent/* endpoints
4. **Dashboard Auth** - JWT + optional TOTP stored in localStorage as `dg_token`

### Build Pipeline (build.ps1)

5-phase sequential build:
1. Dashboard → npm build → `dist/`
2. Backend → PyInstaller → `dist/DragonGuardBackend.exe`
3. Agent → dotnet publish → `publish/DragonGuard.exe`
4. Launcher → dotnet publish → `publish/DragonGuardLauncher.exe`
5. Installer → WiX (candle/light or wix build) → `output/DragonGuard-Setup.msi`

MSI install command:
```powershell
msiexec /i "output\DragonGuard-Setup.msi" COMPANY_TOKEN="your_token" /quiet
```

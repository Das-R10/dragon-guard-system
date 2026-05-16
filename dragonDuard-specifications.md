# DragonGuard Specifications

## Executive Summary

DragonGuard is an enterprise proximity-based laptop security platform that automatically locks Windows workstations when the authorized user (owner) walks away. The system comprises a Windows agent service, FastAPI backend, React dashboard, and WiX-based installer.

**Version:** 1.0.0
**Last Updated:** 2026-03-27

---

## Table of Contents

1. [System Architecture](#system-architecture)
2. [Components Overview](#components-overview)
3. [Agent (Windows Service)](#agent-windows-service)
4. [Backend (FastAPI)](#backend-fastapi)
5. [Dashboard (React)](#dashboard-react)
6. [Installer (WiX)](#installer-wix)
7. [Security Model](#security-model)
8. [API Reference](#api-reference)
9. [Deployment Guide](#deployment-guide)
10. [Configuration Reference](#configuration-reference)

---

## System Architecture

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                              DragonGuard Platform                            │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                             │
│  ┌──────────────┐     BLE Signal      ┌──────────────┐                      │
│  │ Owner Phone  │────────────────────▶│   Agent      │                      │
│  │ (Beacon)     │    RSSI Broadcast   │   (Windows)  │                      │
│  └──────────────┘                     └──────┬───────┘                      │
│                                              │                              │
│                                              ▼                              │
│                              ┌──────────────────────────┐                   │
│                              │  Win32 LockWorkStation() │                   │
│                              │  (Triggers Lock Screen)   │                   │
│                              └──────────────────────────┘                   │
│                                              │                              │
│                                              ▼                              │
│                              ┌──────────────────────────┐                   │
│                              │   Security Events        │                   │
│                              │   (HTTPS to Backend)     │                   │
│                              └──────────────────────────┘                   │
│                                              │                              │
│  ┌───────────────────────────────────────────┼───────────────────────────┐  │
│  │                                           ▼                           │  │
│  │  ┌────────────────────────────────────────────────────────────────┐  │  │
│  │  │                    DragonGuard.Backend                          │  │  │
│  │  │  ┌──────────────┐  ┌──────────────┐  ┌──────────────────────┐ │  │  │
│  │  │  │  FastAPI     │  │  SQLite      │  │  JWT + TOTP Auth      │ │  │  │
│  │  │  │  Router      │  │  Database    │  │  (Master/Bearer/JWT)  │ │  │  │
│  │  │  └──────────────┘  └──────────────┘  └──────────────────────┘ │  │  │
│  │  └────────────────────────────────────────────────────────────────┘  │  │
│  │                                      │                                 │  │
│  │                                      ▼                                 │  │
│  │  ┌────────────────────────────────────────────────────────────────┐  │  │
│  │  │                    DragonGuard.Dashboard                        │  │  │
│  │  │  ┌──────────────┐  ┌──────────────┐  ┌──────────────────────┐ │  │  │
│  │  │  │  React + Vite│  │  Fleet View  │  │  Event/Alert Logs    │ │  │  │
│  │  │  │  TypeScript  │  │  Device Mgmt  │  │  Freeze Controls      │ │  │  │
│  │  │  └──────────────┘  └──────────────┘  └──────────────────────┘ │  │  │
│  │  └────────────────────────────────────────────────────────────────┘  │  │
│  └──────────────────────────────────────────────────────────────────────  │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## Components Overview

| Component | Technology | Purpose |
|-----------|------------|---------|
| **DragonGuard** | C# / .NET 6 | Windows service for BLE monitoring & workstation locking |
| **DragonGuard.Backend** | Python / FastAPI | REST API, database, authentication |
| **DragonGuard.Dashboard** | React / TypeScript / Vite | Admin interface for fleet management |
| **DragonGuard.Installer** | WiX v4 | MSI package for deployment |
| **DragonGuard.Launcher** | C# / .NET 6 | System tray application |

---

## Agent (Windows Service)

### File Structure

```
DragonGuard/
├── Program.cs                    # Entry point, CLI modes
├── DragonGuardService.cs         # Windows Service lifecycle
├── Logger.cs                     # Event Log + console logging
├── BLE/
│   ├── BleProximityMonitor.cs    # BLE RSSI monitoring + lock trigger
│   └── BlePairingTool.cs         # CLI tool for owner device registration
├── Lock/
│   └── WorkstationLock.cs        # Win32 LockWorkStation() wrapper
├── Config/
│   └── AgentConfig.cs            # Registry-based configuration
└── Telemetry/
    ├── HeartbeatReporter.cs      # Backend API communication
    └── DeviceRegistrar.cs        # First-run device registration
```

### BLE Proximity Monitoring

**Core Algorithm:**
- Watches for BLE advertisements from owner's registered device
- Default RSSI threshold: `-70 dBm` (~2-3 meters range)
- Missed scan debounce: 5 consecutive misses (~10 seconds) before locking
- Scan interval: 2 seconds

**State Machine:**
```
┌──────────┐    Signal Lost      ┌──────────┐
│  Owner   │ ───────────────────▶ │  Owner   │
│ Present  │   (5 missed scans) │ Departed │
└──────────┘                      └────┬─────┘
     ▲                                 │
     │         Signal Detected        │
     └────────────────────────────────┘
              (Triggers LockWorkStation)
```

**Security Note:** No auto-unlock exists. Windows Hello/Password always required on return.

### CLI Commands

| Command | Purpose |
|---------|---------|
| `--console` | Run in foreground mode for debugging |
| `--pair` | Interactive BLE device pairing tool |

### Registry Configuration

**Path:** `HKLM\SOFTWARE\DragonGuard`

| Key | Type | Description |
|-----|------|-------------|
| `CompanyToken` | String | Bearer token for backend authentication |
| `DeviceId` | String | Auto-generated UUID on first run |
| `OwnerBleMacAddress` | String | BLE MAC of owner's phone (set by --pair) |
| `ApiBaseUrl` | String | Backend API endpoint |
| `RssiThreshold` | DWORD | RSSI threshold in dBm (default: -70) |
| `DeviceName` | String | Display name (hostname by default) |

---

## Backend (FastAPI)

### Database Schema

```sql
-- Companies
create table companies (
    id text primary key,
    name text not null,
    token_hash text not null,
    created_at datetime
);

-- Devices (workstations)
create table devices (
    id text primary key,
    company_id text references companies(id),
    name text,
    agent_version text,
    last_heartbeat datetime,
    is_frozen boolean default 0,
    created_at datetime
);

-- Security Events
create table events (
    id integer primary key autoincrement,
    device_id text references devices(id),
    event_type text not null,  -- 'heartbeat', 'proximity_lock', 'owner_returned', etc.
    timestamp datetime,
    agent_version text
);

-- Admin Users
create table admin_users (
    id text primary key,
    company_id text references companies(id),
    email text unique not null,
    password_hash text not null,
    totp_secret text,
    totp_enabled boolean default 0,
    created_at datetime
);
```

### Router Structure

| Router | Prefix | Auth Method | Purpose |
|--------|--------|-------------|---------|
| `provision.py` | `/provision` | Master Key | Company provisioning |
| `auth.py` | `/auth` | None/JWT | Login, TOTP setup/verify |
| `agent.py` | `/agent` | Bearer Token | Device registration, heartbeat, events |
| `dashboard.py` | `/dashboard` | JWT + TOTP | Fleet management, device controls |

### Authentication Flow

```
┌──────────────────────────────────────────────────────────────┐
│                     Authentication Types                      │
├──────────────────────────────────────────────────────────────┤
│                                                              │
│  1. Master Key (Provisioning)                               │
│     Header: x-master-key: <MASTER_KEY>                        │
│     Used for: /provision/company                              │
│                                                              │
│  2. Company Token (Agent)                                    │
│     Header: Authorization: Bearer <COMPANY_TOKEN>           │
│     Used for: /agent/*                                        │
│                                                              │
│  3. JWT + TOTP (Dashboard)                                   │
│     Header: Authorization: Bearer <JWT>                       │
│     Optional: totp_code in request body for sensitive ops     │
│     Used for: /dashboard/*, /auth/totp/*                       │
│                                                              │
└──────────────────────────────────────────────────────────────┘
```

---

## Dashboard (React)

### Technology Stack

- **Framework:** React 18
- **Language:** TypeScript
- **Build Tool:** Vite
- **Routing:** React Router v6
- **Styling:** Inline styles (component-scoped)
- **Icons:** Lucide React
- **Date Formatting:** date-fns

### Page Structure

| Route | Component | Description |
|-------|-----------|-------------|
| `/login` | `Login.tsx` | Admin authentication with optional TOTP |
| `/fleet` | `Fleet.tsx` | Device cards, online/offline status, freeze/unfreeze |
| `/events` | `Events.tsx` | Paginated event log with filters |
| `/alerts` | `Alerts.tsx` | Real-time security alert feed |

### State Management

- **Auth Token:** Stored in `localStorage` key `dg_token`
- **HTTP Client:** Axios with JWT interceptor
- **401 Handling:** Auto-redirect to `/login` on unauthorized

### API Client

```typescript
// Base URL configuration
const API_URL = import.meta.env.VITE_API_URL || 'http://localhost:8000'

// Axios instance with JWT interceptor
api.interceptors.request.use((config) => {
  const token = localStorage.getItem('dg_token')
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})
```

---

## Installer (WiX)

### Package Details

| Property | Value |
|----------|-------|
| Name | DragonGuard |
| Version | 1.0.0 |
| Upgrade Code | 12345678-1234-1234-1234-123456789012 |
| Install Location | `%ProgramFiles%\DragonGuard` |

### Components

1. **Agent Service** - Windows service (`DragonGuardAgent`)
   - Account: `LocalSystem`
   - Start: `Auto`
   - Recovery: Restart on failure

2. **Backend Executable** - `DragonGuardBackend.exe` (PyInstaller)

3. **Launcher** - System tray app (`DragonGuardLauncher.exe`)
   - Auto-starts on user login
   - Start Menu shortcut

4. **Registry Configuration** - Written during install
   - `CompanyToken` (from MSI property)
   - `ApiBaseUrl`
   - Auto-run entry for launcher

### Installation Command

```powershell
msiexec /i dragonguard.msi COMPANY_TOKEN=<token> /quiet
```

---

## Security Model

### Data Privacy

**Agent transmits ONLY:**
- Device ID (UUID)
- Device name (hostname)
- Event type (heartbeat, lock, etc.)
- Timestamp
- Agent version

**Agent does NOT transmit:**
- File contents
- Network packet data
- Screen captures
- Keystrokes

### Authentication Layers

1. **Master Key** - Single-use provisioning key
2. **Company Token** - Per-company agent authentication
3. **JWT** - Time-limited dashboard sessions
4. **TOTP** - Optional MFA for sensitive operations

### Lock Behavior

```
Owner Departed:
  BLE signal lost for ~10 seconds
           ↓
  WorkstationLock.Lock() called
           ↓
  Win32 LockWorkStation() invoked
           ↓
  Windows Lock Screen appears
           ↓
  Owner Returns ──────────→ Windows Hello/Password REQUIRED
  (BLE detected)              (No auto-unlock)
```

---

## API Reference

### Provisioning Endpoints

| Method | Endpoint | Auth | Request | Response |
|--------|----------|------|---------|----------|
| POST | `/provision/company` | Master Key | `{company_name, admin_email, admin_password}` | `{company_id, company_token}` |

### Authentication Endpoints

| Method | Endpoint | Auth | Request | Response |
|--------|----------|------|---------|----------|
| POST | `/auth/login` | None | `{email, password, totp_code?}` | `{access_token, token_type, totp_enabled}` |
| POST | `/auth/totp/setup` | JWT | - | `{secret, qr_uri}` |
| POST | `/auth/totp/verify` | JWT | `code` | `{status: "totp_enabled"}` |

### Agent Endpoints

| Method | Endpoint | Auth | Request | Response |
|--------|----------|------|---------|----------|
| POST | `/agent/register` | Bearer | `{device_id, device_name, agent_version}` | `{status, device_id}` |
| POST | `/agent/heartbeat` | Bearer | `{device_id, agent_version}` | `{status, action?}` |
| POST | `/agent/events` | Bearer | `{device_id, event_type, timestamp, agent_version}` | `{status, event_id}` |

### Dashboard Endpoints

| Method | Endpoint | Auth | Request | Response |
|--------|----------|------|---------|----------|
| GET | `/dashboard/devices` | JWT | - | Device list |
| GET | `/dashboard/events` | JWT | `?device_id=&event_type=` | Paginated events |
| POST | `/dashboard/device/{id}/freeze` | JWT + TOTP | `{totp_code}` | `{status: "frozen"}` |
| POST | `/dashboard/device/{id}/unfreeze` | JWT | - | `{status: "unfrozen"}` |

---

## Deployment Guide

### Development Setup

```powershell
# 1. Clone and setup
.\start.ps1 --setup

# 2. Run all services
.\start.ps1              # Backend + Dashboard + Agent
.\start.ps1 --no-agent   # Skip agent
```

### Production Deployment

```powershell
# 1. Build Agent
cd DragonGuard
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained

# 2. Build Backend
cd DragonGuard.Backend
pyinstaller --onefile --name DragonGuardBackend app/main.py

# 3. Build Dashboard
cd DragonGuard.Dashboard
npm run build

# 4. Build Installer
cd DragonGuard.Installer
wix build Package.wxs -o DragonGuard.msi

# 5. Deploy
msiexec /i DragonGuard.msi COMPANY_TOKEN=<token> /quiet
```

### First-Time Provisioning

```bash
# Create company and admin
curl -X POST http://localhost:8000/provision/company \
  -H "x-master-key: <MASTER_KEY>" \
  -H "Content-Type: application/json" \
  -d '{
    "company_name": "Acme Corp",
    "admin_email": "admin@acme.com",
    "admin_password": "securepassword"
  }'

# Response: {"company_id": "...", "company_token": "..."}

# Set token in agent registry (Windows)
reg add "HKLM\SOFTWARE\DragonGuard" /v CompanyToken /t REG_SZ /d "<token>" /f
```

---

## Configuration Reference

### Backend Environment (.env)

```bash
DATABASE_URL=sqlite:///./dragonguard.db
SECRET_KEY=<random-string-for-jwt>
MASTER_KEY=<random-string-for-provisioning>
```

### Agent Registry

**Path:** `HKLM\SOFTWARE\DragonGuard`

| Key | Default | Description |
|-----|---------|-------------|
| `CompanyToken` | (required) | Bearer token from provisioning |
| `ApiBaseUrl` | `http://localhost:8000` | Backend API URL |
| `RssiThreshold` | `-70` | Lock threshold in dBm |
| `OwnerBleMacAddress` | (set by --pair) | Owner's BLE device MAC |
| `DeviceName` | Hostname | Display name in dashboard |
| `DeviceId` | Auto-generated | Unique device identifier |

### Dashboard Environment

```bash
VITE_API_URL=http://localhost:8000
```

---

## Event Types

| Event Type | Description | Source |
|------------|-------------|--------|
| `heartbeat` | Regular 60s ping from agent | Agent |
| `proximity_lock` | Workstation locked due to BLE loss | Agent |
| `owner_returned` | BLE signal recovered | Agent |
| `agent_started` | Service started | Agent |
| `agent_stopped` | Service stopped | Agent |
| `ble_watcher_error` | BLE monitoring error | Agent |
| `device_frozen` | Manual freeze from dashboard | Backend |
| `device_unfrozen` | Manual unfreeze from dashboard | Backend |

---

## Troubleshooting

### Agent Won't Start

1. Check registry has `CompanyToken` set
2. Verify backend is reachable at configured `ApiBaseUrl`
3. Check Windows Event Log for DragonGuard entries

### BLE Not Detecting

1. Run `DragonGuard.exe --pair` to register owner device
2. Ensure Bluetooth is enabled on workstation
3. Ensure owner's phone has Bluetooth advertising enabled
4. Check `RssiThreshold` isn't too restrictive

### Dashboard Login Fails

1. Verify backend is running (`curl http://localhost:8000/health`)
2. Check browser console for CORS errors
3. Clear `dg_token` from localStorage if corrupted

---

## Changelog

### v1.0.0 (2026-03-27)
- Initial release
- BLE proximity monitoring
- Workstation auto-lock
- Web dashboard with fleet management
- TOTP MFA support
- WiX installer

---

*End of Specifications*

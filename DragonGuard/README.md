# Dragon Guard — Windows Agent

Enterprise proximity-based laptop security. Auto-locks when owner walks away.

## Architecture

```
DragonGuard/
├── Program.cs                    # Entry point, debug mode support
├── DragonGuardService.cs         # Windows Service core
├── Logger.cs                     # Event Log + console logging
├── BLE/
│   ├── BleProximityMonitor.cs    # BLE RSSI monitoring + lock trigger
│   └── BlePairingTool.cs         # CLI tool to register owner device
├── Lock/
│   └── WorkstationLock.cs        # Win32 LockWorkStation() wrapper
├── Config/
│   └── AgentConfig.cs            # Registry-based config (set by MSI)
└── Telemetry/
    ├── HeartbeatReporter.cs      # Sends events to backend API
    └── DeviceRegistrar.cs        # First-run device registration
```

## How It Works

1. MSI installs agent as a Windows Service (auto-start, LocalSystem)
2. Agent reads `COMPANY_TOKEN` from registry (written by MSI)
3. On first run, generates unique `DeviceId` and registers with backend
4. BLE monitor watches for owner's registered phone/tag via RSSI
5. If owner signal lost for ~10 seconds → `LockWorkStation()` called
6. Event logged to backend (device ID, timestamp, event type — no file data)
7. Owner returns → event logged, but **Windows Hello/Password required** to unlock
8. Heartbeat sent every 60s so dashboard shows device as online

## Install (IT Admin)

```
msiexec /i dragonguard.msi COMPANY_TOKEN=your_token_here /quiet
```

Or via Intune / Group Policy with silent deployment.

## Pair Owner Device

After install, run once as admin:

```
DragonGuard.exe --pair
```

Scans for nearby BLE devices, shows list, user selects their phone.
MAC address saved to registry. Restart service to apply.

## Debug Mode (Dev)

```
DragonGuard.exe --console
```

Runs in foreground with console output. No Windows Service required.

## Configuration (Registry)

`HKLM\SOFTWARE\DragonGuard`

| Key | Type | Description |
|-----|------|-------------|
| CompanyToken | String | Set by MSI — auth token for backend |
| DeviceId | String | Auto-generated UUID on first run |
| OwnerBleMacAddress | String | Set by --pair tool |
| ApiBaseUrl | String | Default: https://api.dragonguard.io/v1 |
| RssiThreshold | DWORD | BLE signal threshold in dBm (default: -70) |
| DeviceName | String | Hostname by default |

## Security Notes

- Agent only transmits: device ID, device name, event type, timestamp, agent version
- Zero file data, zero network packet inspection
- Agent source code is fully open — audit it yourself
- No auto-unlock path exists. Windows Hello/Password always required on return.
- All API requests authenticated via Bearer token (CompanyToken)

## Build

```
dotnet build -c Release
```

Requires .NET 6+ and Windows 10 SDK (19041+) for BLE WinRT APIs.

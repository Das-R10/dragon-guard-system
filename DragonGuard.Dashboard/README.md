# DragonGuard Dashboard

React + Vite + TypeScript admin dashboard for the DragonGuard security platform.

## Setup

```bash
npm install
npm run dev
```

Opens at http://localhost:5173

Backend must be running at http://localhost:8000

## Pages

- **/fleet** — Device cards, online/offline status, freeze/unfreeze with TOTP MFA
- **/events** — Paginated event log with device and type filters
- **/alerts** — Real-time security alert feed, auto-refreshes every 15s

## Login

Use the admin credentials created during backend provisioning:
- Email: admin@dragonguard.io
- Password: admin123

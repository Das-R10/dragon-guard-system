# DragonGuard Backend

FastAPI backend for the DragonGuard enterprise security platform.

## Setup

```bash
python -m venv venv
venv\Scripts\activate        # Windows
pip install -r requirements.txt
copy .env.example .env       # then edit .env
```

## Run

```bash
uvicorn app.main:app --reload --port 8000
```

API docs available at: http://localhost:8000/docs

## First-Time Setup

### 1. Create your company + admin account

```bash
curl -X POST http://localhost:8000/provision/company \
  -H "x-master-key: master-dev-key" \
  -H "Content-Type: application/json" \
  -d "{\"company_name\": \"Acme Corp\", \"admin_email\": \"admin@acme.com\", \"admin_password\": \"yourpassword\"}"
```

Save the `company_token` from the response — this goes into the Windows agent registry.

### 2. Set the token in the agent registry

```powershell
reg add "HKLM\SOFTWARE\DragonGuard" /v CompanyToken /t REG_SZ /d "<your_token>" /f
reg add "HKLM\SOFTWARE\DragonGuard" /v ApiBaseUrl /t REG_SZ /d "http://localhost:8000" /f
```

### 3. Run the agent

```powershell
dotnet run -- --console
```

### 4. Login to dashboard API

```bash
curl -X POST http://localhost:8000/auth/login \
  -H "Content-Type: application/json" \
  -d "{\"email\": \"admin@acme.com\", \"password\": \"yourpassword\"}"
```

Use the returned `access_token` as Bearer token for dashboard endpoints.

## API Endpoints

| Method | Endpoint | Auth | Purpose |
|--------|----------|------|---------|
| POST | /provision/company | Master key | Create company + admin |
| POST | /auth/login | None | Admin login |
| POST | /auth/totp/setup | JWT | Set up MFA |
| POST | /auth/totp/verify | JWT | Enable MFA |
| POST | /agent/register | Bearer token | Device registration |
| POST | /agent/heartbeat | Bearer token | 60s ping |
| POST | /agent/events | Bearer token | Log events |
| GET | /dashboard/devices | JWT | Fleet view |
| GET | /dashboard/events | JWT | Event log |
| POST | /dashboard/device/{id}/freeze | JWT + TOTP | Freeze device |
| POST | /dashboard/device/{id}/unfreeze | JWT | Unfreeze device |

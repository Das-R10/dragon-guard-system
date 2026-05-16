from fastapi import APIRouter, Depends, HTTPException, Query, Form
from sqlalchemy.orm import Session
from pydantic import BaseModel
from app.database import get_db
from app import models, auth
import datetime
import secrets

router = APIRouter(prefix="/pairing", tags=["pairing"])


class PairingRequest(BaseModel):
    device_id: str


class PairingResponse(BaseModel):
    token: str
    qr_url: str
    expires_in: int


class PairingStatusResponse(BaseModel):
    status: str
    phone_mac_address: str = None


class ConfirmMACRequest(BaseModel):
    mac_address: str


@router.post("/request")
def request_pairing_token(
    req: PairingRequest,
    company: models.Company = Depends(auth.get_company_from_bearer),
    db: Session = Depends(get_db)
):
    """Create a new pairing token for QR code generation"""
    # Verify device belongs to this company
    device = db.query(models.Device).filter(
        models.Device.id == req.device_id,
        models.Device.company_id == company.id
    ).first()
    if not device:
        raise HTTPException(status_code=404, detail="Device not found")

    # Generate token
    token = secrets.token_hex(16)  # 32-char hex
    expires_at = datetime.datetime.utcnow() + datetime.timedelta(minutes=5)

    pairing_token = models.PairingToken(
        token=token,
        device_id=req.device_id,
        company_id=company.id,
        expires_at=expires_at,
        status="pending"
    )
    db.add(pairing_token)
    db.commit()

    # Build QR URL (use request headers to determine host)
    qr_url = f"/pairing/confirm?token={token}"

    return PairingResponse(
        token=token,
        qr_url=qr_url,
        expires_in=300
    )


@router.get("/confirm")
def confirm_pairing_page(
    token: str = Query(...),
    db: Session = Depends(get_db)
):
    """HTML page for phone to enter MAC address"""
    # Verify token exists and is valid
    pairing_token = db.query(models.PairingToken).filter(
        models.PairingToken.token == token
    ).first()

    if not pairing_token:
        raise HTTPException(status_code=404, detail="Invalid pairing token")

    if pairing_token.status != "pending":
        raise HTTPException(status_code=400, detail=f"Pairing already {pairing_token.status}")

    if datetime.datetime.utcnow() > pairing_token.expires_at:
        pairing_token.status = "expired"
        db.commit()
        raise HTTPException(status_code=400, detail="Pairing token expired")

    # Return simple HTML form
    html = f"""
    <!DOCTYPE html>
    <html>
    <head>
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>DragonGuard - Pair Device</title>
        <style>
            body {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; padding: 20px; background: #1a1a2e; color: #eee; }}
            .container {{ max-width: 400px; margin: 50px auto; background: #16213e; padding: 30px; border-radius: 12px; }}
            h1 {{ color: #4ecca3; margin-bottom: 10px; }}
            p {{ color: #888; margin-bottom: 20px; }}
            input[type="text"] {{ width: 100%; padding: 12px; margin: 10px 0; border: 1px solid #333; border-radius: 6px; background: #0f3460; color: #eee; font-size: 16px; box-sizing: border-box; }}
            button {{ width: 100%; padding: 14px; background: #4ecca3; color: #1a1a2e; border: none; border-radius: 6px; font-size: 16px; font-weight: bold; cursor: pointer; margin-top: 10px; }}
            button:hover {{ background: #45b08c; }}
            .error {{ color: #e74c3c; background: rgba(231,76,60,0.1); padding: 10px; border-radius: 6px; margin-top: 10px; }}
            .success {{ color: #4ecca3; background: rgba(78,204,163,0.1); padding: 10px; border-radius: 6px; margin-top: 10px; }}
        </style>
    </head>
    <body>
        <div class="container">
            <h1>Pair Your Phone</h1>
            <p>Enter your phone's Bluetooth MAC address to complete pairing.</p>
            <form id="pairForm">
                <label for="mac">Bluetooth MAC Address</label>
                <input type="text" id="mac" name="mac_address" placeholder="e.g., 00:1A:7D:DA:71:13" pattern="([0-9A-Fa-f]{{2}}[:-]){{5}}([0-9A-Fa-f]{{2}})" required>
                <button type="submit">Pair Device</button>
            </form>
            <div id="result"></div>
        </div>
        <script>
            document.getElementById('pairForm').addEventListener('submit', async (e) => {{
                e.preventDefault();
                const mac = document.getElementById('mac').value;
                const result = document.getElementById('result');
                try {{
                    const resp = await fetch('/pairing/confirm?token={token}', {{
                        method: 'POST',
                        headers: {{ 'Content-Type': 'application/json' }},
                        body: JSON.stringify({{ mac_address: mac }})
                    }});
                    const data = await resp.json();
                    if (resp.ok) {{
                        result.innerHTML = '<div class="success">✓ Device paired successfully! You can close this page.</div>';
                        document.getElementById('pairForm').style.display = 'none';
                    }} else {{
                        result.innerHTML = `<div class="error">Error: ${{data.detail || 'Unknown error'}}</div>`;
                    }}
                }} catch (err) {{
                    result.innerHTML = `<div class="error">Error: ${{err.message}}</div>`;
                }}
            }});
        </script>
    </body>
    </html>
    """
    from fastapi.responses import HTMLResponse
    return HTMLResponse(content=html)


@router.post("/confirm")
def confirm_mac_address(
    req: ConfirmMACRequest,
    token: str = Query(...),
    db: Session = Depends(get_db)
):
    """Phone submits MAC address to complete pairing"""
    pairing_token = db.query(models.PairingToken).filter(
        models.PairingToken.token == token
    ).first()

    if not pairing_token:
        raise HTTPException(status_code=404, detail="Invalid pairing token")

    if pairing_token.status != "pending":
        raise HTTPException(status_code=400, detail=f"Pairing already {pairing_token.status}")

    if datetime.datetime.utcnow() > pairing_token.expires_at:
        pairing_token.status = "expired"
        db.commit()
        raise HTTPException(status_code=400, detail="Pairing token expired")

    # Validate MAC address format
    import re
    mac_pattern = re.compile(r'^([0-9A-Fa-f]{2}[:-]){5}([0-9A-Fa-f]{2})$')
    if not mac_pattern.match(req.mac_address):
        raise HTTPException(status_code=400, detail="Invalid MAC address format")

    # Save MAC and mark as confirmed
    pairing_token.phone_mac_address = req.mac_address.upper()
    pairing_token.status = "confirmed"
    db.commit()

    return {"status": "confirmed", "mac_address": pairing_token.phone_mac_address}


@router.get("/status/{token}")
def get_pairing_status(
    token: str,
    company: models.Company = Depends(auth.get_company_from_bearer),
    db: Session = Depends(get_db)
):
    """Desktop polls to check if pairing is complete"""
    pairing_token = db.query(models.PairingToken).filter(
        models.PairingToken.token == token,
        models.PairingToken.company_id == company.id
    ).first()

    if not pairing_token:
        raise HTTPException(status_code=404, detail="Pairing token not found")

    # Check if expired
    if datetime.datetime.utcnow() > pairing_token.expires_at and pairing_token.status == "pending":
        pairing_token.status = "expired"
        db.commit()

    return PairingStatusResponse(
        status=pairing_token.status,
        phone_mac_address=pairing_token.phone_mac_address
    )

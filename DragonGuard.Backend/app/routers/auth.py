from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from pydantic import BaseModel
from app.database import get_db
from app import models, auth
import pyotp
import uuid

router = APIRouter(prefix="/auth", tags=["auth"])


class LoginRequest(BaseModel):
    email: str
    password: str
    totp_code: str = None


class TOTPSetupResponse(BaseModel):
    secret: str
    qr_uri: str


@router.post("/login")
def login(req: LoginRequest, db: Session = Depends(get_db)):
    user = db.query(models.AdminUser).filter(models.AdminUser.email == req.email).first()
    if not user or not auth.verify_password(req.password, user.password_hash):
        raise HTTPException(status_code=401, detail="Invalid credentials")

    if user.totp_enabled:
        if not req.totp_code:
            raise HTTPException(status_code=401, detail="TOTP code required")
        totp = pyotp.TOTP(user.totp_secret)
        if not totp.verify(req.totp_code):
            raise HTTPException(status_code=401, detail="Invalid TOTP code")

    token = auth.create_access_token({"sub": user.id, "company_id": user.company_id})
    return {
        "access_token": token,
        "token_type": "bearer",
        "totp_enabled": user.totp_enabled
    }


@router.post("/totp/setup")
def setup_totp(
    current_user: models.AdminUser = Depends(auth.get_current_admin),
    db: Session = Depends(get_db)
):
    secret = pyotp.random_base32()
    current_user.totp_secret = secret
    db.commit()
    totp = pyotp.TOTP(secret)
    qr_uri = totp.provisioning_uri(name=current_user.email, issuer_name="DragonGuard")
    return {"secret": secret, "qr_uri": qr_uri}


@router.post("/totp/verify")
def verify_totp(
    code: str,
    current_user: models.AdminUser = Depends(auth.get_current_admin),
    db: Session = Depends(get_db)
):
    if not current_user.totp_secret:
        raise HTTPException(status_code=400, detail="TOTP not set up")
    totp = pyotp.TOTP(current_user.totp_secret)
    if not totp.verify(code):
        raise HTTPException(status_code=400, detail="Invalid code")
    current_user.totp_enabled = True
    db.commit()
    return {"status": "totp_enabled"}

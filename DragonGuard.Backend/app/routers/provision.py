from fastapi import APIRouter, Depends, HTTPException, Header
from sqlalchemy.orm import Session
from pydantic import BaseModel
from app.database import get_db
from app import models, auth
import uuid
import os
import secrets

router = APIRouter(prefix="/provision", tags=["provision"])

MASTER_KEY = os.getenv("MASTER_KEY", "master-dev-key")


class ProvisionRequest(BaseModel):
    company_name: str
    admin_email: str
    admin_password: str


@router.post("/company")
def provision_company(
    req: ProvisionRequest,
    x_master_key: str = Header(...),
    db: Session = Depends(get_db)
):
    if x_master_key != MASTER_KEY:
        raise HTTPException(status_code=403, detail="Invalid master key")

    company_id = str(uuid.uuid4())
    raw_token = secrets.token_hex(32)
    token_hash = auth.hash_token(raw_token)

    company = models.Company(
        id=company_id,
        name=req.company_name,
        token_hash=token_hash
    )
    db.add(company)

    admin = models.AdminUser(
        id=str(uuid.uuid4()),
        company_id=company_id,
        email=req.admin_email,
        password_hash=auth.hash_password(req.admin_password)
    )
    db.add(admin)
    db.commit()

    return {
        "company_id": company_id,
        "company_name": req.company_name,
        "company_token": raw_token,
        "admin_email": req.admin_email,
        "note": "Save the company_token now — it cannot be retrieved again."
    }

from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.orm import Session
from pydantic import BaseModel
from app.database import get_db
from app import models, auth
import datetime

router = APIRouter(prefix="/agent", tags=["agent"])


class RegisterRequest(BaseModel):
    device_id: str
    device_name: str
    agent_version: str


class HeartbeatRequest(BaseModel):
    device_id: str
    agent_version: str


class EventRequest(BaseModel):
    device_id: str
    event_type: str
    timestamp: str
    agent_version: str


@router.post("/register")
def register_device(
    req: RegisterRequest,
    company: models.Company = Depends(auth.get_company_from_bearer),
    db: Session = Depends(get_db)
):
    device = db.query(models.Device).filter(models.Device.id == req.device_id).first()
    if device:
        device.name = req.device_name
        device.agent_version = req.agent_version
        db.commit()
        return {"status": "updated", "device_id": device.id}

    device = models.Device(
        id=req.device_id,
        company_id=company.id,
        name=req.device_name,
        agent_version=req.agent_version,
        last_heartbeat=datetime.datetime.utcnow()
    )
    db.add(device)
    db.commit()
    return {"status": "registered", "device_id": device.id}


@router.post("/heartbeat")
def heartbeat(
    req: HeartbeatRequest,
    company: models.Company = Depends(auth.get_company_from_bearer),
    db: Session = Depends(get_db)
):
    device = db.query(models.Device).filter(
        models.Device.id == req.device_id,
        models.Device.company_id == company.id
    ).first()
    if not device:
        raise HTTPException(status_code=404, detail="Device not found")

    if device.is_frozen:
        return {"status": "frozen", "action": "lock"}

    device.last_heartbeat = datetime.datetime.utcnow()
    device.agent_version = req.agent_version
    db.commit()
    return {"status": "ok"}


@router.post("/events")
def log_event(
    req: EventRequest,
    company: models.Company = Depends(auth.get_company_from_bearer),
    db: Session = Depends(get_db)
):
    device = db.query(models.Device).filter(
        models.Device.id == req.device_id,
        models.Device.company_id == company.id
    ).first()
    if not device:
        raise HTTPException(status_code=404, detail="Device not found")

    try:
        ts = datetime.datetime.fromisoformat(req.timestamp)
    except ValueError:
        ts = datetime.datetime.utcnow()

    event = models.Event(
        device_id=req.device_id,
        event_type=req.event_type,
        timestamp=ts,
        agent_version=req.agent_version
    )
    db.add(event)
    db.commit()
    return {"status": "logged", "event_id": event.id}

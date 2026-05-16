from fastapi import APIRouter, Depends, HTTPException, Query
from sqlalchemy.orm import Session
from app.database import get_db
from app import models, auth
import datetime
import pyotp

router = APIRouter(prefix="/dashboard", tags=["dashboard"])


@router.get("/devices")
def list_devices(
    current_user: models.AdminUser = Depends(auth.get_current_admin),
    db: Session = Depends(get_db)
):
    devices = db.query(models.Device).filter(
        models.Device.company_id == current_user.company_id
    ).all()

    now = datetime.datetime.utcnow()
    result = []
    for d in devices:
        online = (
            d.last_heartbeat is not None and
            (now - d.last_heartbeat).total_seconds() < 120
        )
        result.append({
            "id": d.id,
            "name": d.name,
            "agent_version": d.agent_version,
            "last_heartbeat": d.last_heartbeat.isoformat() if d.last_heartbeat else None,
            "online": online,
            "is_frozen": d.is_frozen,
            "created_at": d.created_at.isoformat()
        })
    return result


@router.get("/events")
def list_events(
    device_id: str = Query(None),
    event_type: str = Query(None),
    page: int = Query(1, ge=1),
    page_size: int = Query(50, ge=1, le=200),
    current_user: models.AdminUser = Depends(auth.get_current_admin),
    db: Session = Depends(get_db)
):
    company_device_ids = [
        d.id for d in db.query(models.Device).filter(
            models.Device.company_id == current_user.company_id
        ).all()
    ]

    query = db.query(models.Event).filter(models.Event.device_id.in_(company_device_ids))

    if device_id:
        query = query.filter(models.Event.device_id == device_id)
    if event_type:
        query = query.filter(models.Event.event_type == event_type)

    total = query.count()
    events = query.order_by(models.Event.timestamp.desc()).offset((page - 1) * page_size).limit(page_size).all()

    return {
        "total": total,
        "page": page,
        "page_size": page_size,
        "events": [
            {
                "id": e.id,
                "device_id": e.device_id,
                "event_type": e.event_type,
                "timestamp": e.timestamp.isoformat(),
                "agent_version": e.agent_version
            }
            for e in events
        ]
    }


@router.post("/device/{device_id}/freeze")
def freeze_device(
    device_id: str,
    totp_code: str,
    current_user: models.AdminUser = Depends(auth.get_current_admin),
    db: Session = Depends(get_db)
):
    if not current_user.totp_enabled:
        raise HTTPException(status_code=403, detail="MFA required to freeze devices")
    totp = pyotp.TOTP(current_user.totp_secret)
    if not totp.verify(totp_code):
        raise HTTPException(status_code=401, detail="Invalid TOTP code")

    device = db.query(models.Device).filter(
        models.Device.id == device_id,
        models.Device.company_id == current_user.company_id
    ).first()
    if not device:
        raise HTTPException(status_code=404, detail="Device not found")

    device.is_frozen = True
    db.add(models.Event(
        device_id=device_id,
        event_type="device_frozen",
        agent_version="dashboard"
    ))
    db.commit()
    return {"status": "frozen", "device_id": device_id}


@router.post("/device/{device_id}/unfreeze")
def unfreeze_device(
    device_id: str,
    current_user: models.AdminUser = Depends(auth.get_current_admin),
    db: Session = Depends(get_db)
):
    device = db.query(models.Device).filter(
        models.Device.id == device_id,
        models.Device.company_id == current_user.company_id
    ).first()
    if not device:
        raise HTTPException(status_code=404, detail="Device not found")

    device.is_frozen = False
    db.add(models.Event(
        device_id=device_id,
        event_type="device_unfrozen",
        agent_version="dashboard"
    ))
    db.commit()
    return {"status": "unfrozen", "device_id": device_id}

from sqlalchemy import Column, String, Integer, DateTime, Boolean, ForeignKey
from sqlalchemy.orm import relationship
from app.database import Base
import datetime


class Company(Base):
    __tablename__ = "companies"
    id = Column(String, primary_key=True)
    name = Column(String, nullable=False)
    token_hash = Column(String, nullable=False)
    created_at = Column(DateTime, default=datetime.datetime.utcnow)
    devices = relationship("Device", back_populates="company")
    admin_users = relationship("AdminUser", back_populates="company")


class Device(Base):
    __tablename__ = "devices"
    id = Column(String, primary_key=True)
    company_id = Column(String, ForeignKey("companies.id"), nullable=False)
    name = Column(String)
    agent_version = Column(String)
    last_heartbeat = Column(DateTime)
    is_frozen = Column(Boolean, default=False)
    created_at = Column(DateTime, default=datetime.datetime.utcnow)
    company = relationship("Company", back_populates="devices")
    events = relationship("Event", back_populates="device")


class Event(Base):
    __tablename__ = "events"
    id = Column(Integer, primary_key=True, autoincrement=True)
    device_id = Column(String, ForeignKey("devices.id"), nullable=False)
    event_type = Column(String, nullable=False)
    timestamp = Column(DateTime, default=datetime.datetime.utcnow)
    agent_version = Column(String)
    device = relationship("Device", back_populates="events")


class AdminUser(Base):
    __tablename__ = "admin_users"
    id = Column(String, primary_key=True)
    company_id = Column(String, ForeignKey("companies.id"), nullable=False)
    email = Column(String, unique=True, nullable=False)
    password_hash = Column(String, nullable=False)
    totp_secret = Column(String, nullable=True)
    totp_enabled = Column(Boolean, default=False)
    created_at = Column(DateTime, default=datetime.datetime.utcnow)
    company = relationship("Company", back_populates="admin_users")


class PairingToken(Base):
    __tablename__ = "pairing_tokens"
    token = Column(String, primary_key=True)
    device_id = Column(String, ForeignKey("devices.id"), nullable=False)
    company_id = Column(String, ForeignKey("companies.id"), nullable=False)
    phone_mac_address = Column(String, nullable=True)
    status = Column(String, default="pending")  # pending, confirmed, expired
    created_at = Column(DateTime, default=datetime.datetime.utcnow)
    expires_at = Column(DateTime, nullable=False)

from sqlalchemy import create_engine
from sqlalchemy.ext.declarative import declarative_base
from sqlalchemy.orm import sessionmaker
import os
import sys
import platform


def get_data_dir():
    """Get the data directory for the bundled application."""
    if platform.system() != "Windows":
        return os.path.expanduser("~/.dragonguard")

    # Windows: Use ProgramData for database (writable, shared across users)
    program_data = os.environ.get("ProgramData", r"C:\ProgramData")
    data_dir = os.path.join(program_data, "DragonGuard")
    os.makedirs(data_dir, exist_ok=True)
    return data_dir


def get_database_url():
    """Get database URL - use env var or default to ProgramData location."""
    env_url = os.getenv("DATABASE_URL")
    if env_url:
        return env_url

    # Default: SQLite in ProgramData
    data_dir = get_data_dir()
    db_path = os.path.join(data_dir, "dragonguard.db")
    return f"sqlite:///{db_path}"


DATABASE_URL = get_database_url()

connect_args = {"check_same_thread": False} if "sqlite" in DATABASE_URL else {}
engine = create_engine(DATABASE_URL, connect_args=connect_args)
SessionLocal = sessionmaker(autocommit=False, autoflush=False, bind=engine)
Base = declarative_base()

def get_db():
    db = SessionLocal()
    try:
        yield db
    finally:
        db.close()

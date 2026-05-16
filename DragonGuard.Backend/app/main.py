import os
from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.staticfiles import StaticFiles
from fastapi.responses import FileResponse
from pathlib import Path

from app.database import engine, Base
from app.routers import agent, auth, dashboard, provision, pairing

Base.metadata.create_all(bind=engine)

app = FastAPI(
    title="DragonGuard API",
    description="Enterprise proximity-based laptop security platform",
    version="1.0.0"
)

# CORS for local development (no external access needed in bundled mode)
app.add_middleware(
    CORSMiddleware,
    allow_origins=["http://localhost:5173", "http://localhost:8000"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

# API routes
app.include_router(agent.router)
app.include_router(auth.router)
app.include_router(dashboard.router)
app.include_router(provision.router)
app.include_router(pairing.router)

# Determine static files directory
# In dev: use ../DragonGuard.Dashboard/dist
# In production (PyInstaller): use _MEIPASS or runtime directory
def get_static_dir():
    if hasattr(sys, '_MEIPASS'):
        # PyInstaller bundle
        return Path(sys._MEIPASS) / "static"
    else:
        # Development
        return Path(__file__).parent.parent.parent / "DragonGuard.Dashboard" / "dist"

import sys
static_dir = get_static_dir()

# Mount static files if directory exists
if static_dir.exists():
    app.mount("/assets", StaticFiles(directory=str(static_dir / "assets")), name="assets")


@app.get("/health")
def health():
    return {"status": "healthy"}


# Serve the SPA - catch-all for client-side routing
@app.get("/{full_path:path}")
def serve_spa(full_path: str):
    """Serve the React SPA, handling client-side routing."""
    # API routes should be handled by routers above
    if full_path.startswith("agent/") or full_path.startswith("auth/") or full_path.startswith("dashboard/") or full_path.startswith("provision/"):
        return {"detail": "Not Found"}

    index_file = static_dir / "index.html"
    if index_file.exists():
        return FileResponse(str(index_file))
    else:
        return {
            "service": "DragonGuard API",
            "version": "1.0.0",
            "status": "ok",
            "mode": "api-only (dashboard not built)"
        }

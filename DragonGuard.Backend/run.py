"""
DragonGuard Backend - Entry point for PyInstaller bundle.

This module serves as the entry point when the backend is bundled as a
single executable using PyInstaller. It embeds the Python runtime and
starts the FastAPI application using uvicorn.
"""
import os
import sys
import webbrowser
import threading
import time
import uvicorn
from pathlib import Path

# Set up paths for PyInstaller bundle
if hasattr(sys, '_MEIPASS'):
    # Running in PyInstaller bundle
    bundle_dir = Path(sys._MEIPASS)
else:
    # Running in normal Python
    bundle_dir = Path(__file__).parent

# Add app to path
sys.path.insert(0, str(bundle_dir))

def open_browser_delayed():
    """Open browser to dashboard after server starts."""
    time.sleep(2)
    webbrowser.open("http://localhost:8000")

def main():
    """Main entry point - start the FastAPI server."""
    # Set environment for production
    os.environ["PYTHON_ENV"] = "production"

    # Ensure ProgramData directory exists
    program_data = os.environ.get("ProgramData", r"C:\ProgramData")
    data_dir = Path(program_data) / "DragonGuard"
    data_dir.mkdir(parents=True, exist_ok=True)

    # Create default config file if not exists
    config_file = data_dir / "config.txt"
    if not config_file.exists():
        import secrets
        secret_key = secrets.token_urlsafe(32)
        master_key = secrets.token_urlsafe(24)
        config_content = f"""# DragonGuard Backend Configuration
# Generated automatically on first run
SECRET_KEY={secret_key}
MASTER_KEY={master_key}
"""
        config_file.write_text(config_content)
        print(f"[DragonGuard] Created default config at {config_file}")
        print(f"[DragonGuard] Master Key (save this!): {master_key}")

    # Open browser in background thread (only if not already running as service)
    if not os.getenv("DRAGONGUARD_SERVICE"):
        threading.Thread(target=open_browser_delayed, daemon=True).start()

    print("[DragonGuard] Starting backend server...")
    print("[DragonGuard] API docs: http://localhost:8000/docs")
    print("[DragonGuard] Dashboard: http://localhost:8000")
    print("[DragonGuard] Press Ctrl+C to stop")

    # Start uvicorn server
    uvicorn.run(
        "app.main:app",
        host="0.0.0.0",
        port=8000,
        log_level="info",
        reload=False,
        workers=1
    )

if __name__ == "__main__":
    main()

# -*- mode: python ; coding: utf-8 -*-
"""
PyInstaller spec for bundling DragonGuard Backend into a single executable.

This creates a standalone exe that includes:
- Python runtime
- FastAPI + Uvicorn
- SQLAlchemy + SQLite
- All backend routers and models
- Static files (built React dashboard)
"""
import sys
from pathlib import Path

# Paths
project_root = Path('.').absolute()
dashboard_dist = project_root.parent / "DragonGuard.Dashboard" / "dist"
static_files = []

# Collect static files from dashboard build
if dashboard_dist.exists():
    for file_path in dashboard_dist.rglob("*"):
        if file_path.is_file():
            rel_path = file_path.relative_to(dashboard_dist)
            static_files.append(
                (str(file_path), str(Path("static") / rel_path.parent))
            )

block_cipher = None

a = Analysis(
    ['run.py'],
    pathex=[str(project_root)],
    binaries=[],
    datas=[
        # Include app package with all submodules
        ('app', 'app'),
        ('app/routers', 'app/routers'),
        # Include static files from dashboard
        *static_files,
    ],
    hiddenimports=[
        'uvicorn.logging',
        'uvicorn.protocols.http.h11_impl',
        'uvicorn.protocols.http.httptools_impl',
        'uvicorn.protocols.websockets.websockets_impl',
        'uvicorn.protocols.websockets.wsproto_impl',
        'uvicorn.lifespan.on',
        'uvicorn.lifespan.off',
        'fastapi',
        'fastapi.middleware',
        'fastapi.middleware.cors',
        'fastapi.staticfiles',
        'fastapi.responses',
        'fastapi.security',
        'fastapi.exceptions',
        'fastapi.dependencies',
        'fastapi.routing',
        'passlib',
        'passlib.context',
        'passlib.hash',
        'passlib.handlers',
        'passlib.handlers.bcrypt',
        'passlib.utils',
        'jose',
        'jose.jwt',
        'jose.exceptions',
        'jose.backends',
        'jose.backends.cryptography_backend',
        'jose.constants',
        'cryptography',
        'cryptography.hazmat',
        'cryptography.hazmat.backends',
        'cryptography.hazmat.primitives',
        'sqlalchemy',
        'sqlalchemy.ext',
        'sqlalchemy.ext.declarative',
        'sqlalchemy.orm',
        'sqlalchemy.sql',
        'sqlalchemy.sql.default_comparator',
        'sqlalchemy.dialects',
        'sqlalchemy.dialects.sqlite',
        'pyotp',
        'pyotp.totp',
        'pyotp.hotp',
        'qrcode',
        'qrcode.image',
        'qrcode.image.pil',
        'qrcode.image.base',
        'PIL',
        'PIL.Image',
        'PIL.ImageDraw',
        'PIL.ImageFont',
        'PIL._tkinter_finder',
        'starlette',
        'starlette.middleware',
        'starlette.middleware.cors',
        'starlette.staticfiles',
        'starlette.responses',
        'starlette.routing',
        'starlette.requests',
        'app.database',
        'app.models',
        'app.auth',
        'app.routers',
        'app.routers.agent',
        'app.routers.auth',
        'app.routers.dashboard',
        'app.routers.provision',
        'app.routers.pairing',
    ],
    hookspath=[],
    hooksconfig={},
    runtime_hooks=[],
    excludes=[
        'matplotlib',
        'numpy',
        'pandas',
        'tkinter',
        # 'PIL',  # Required for qrcode
        'pytest',
        'sphinx',
        'django',
        'flask',
    ],
    win_no_prefer_redirects=False,
    win_private_assemblies=False,
    cipher=block_cipher,
    noarchive=False,
)

pyz = PYZ(a.pure, a.zipped_data, cipher=block_cipher)

exe = EXE(
    pyz,
    a.scripts,
    a.binaries,
    a.zipfiles,
    a.datas,
    [],
    name='DragonGuardBackend',
    debug=False,
    bootloader_ignore_signals=False,
    strip=False,
    upx=True,
    upx_exclude=[],
    runtime_tmpdir=None,
    console=True,
    disable_windowed_traceback=False,
    argv_emulation=False,
    target_arch=None,
    codesign_identity=None,
    entitlements_file=None,
    icon=None,  # Could add icon here
    version=None,  # Could add version info
)

#!/usr/bin/env bash
# DragonGuard — One-command launcher (Mac / Linux)
# Starts backend + dashboard. Agent is Windows-only; run it separately on a Windows machine.
# Usage: ./start.sh [--setup]

set -e

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BACKEND="$ROOT/DragonGuard.Backend"
DASH="$ROOT/DragonGuard.Dashboard"

CYAN='\033[0;36m' GREEN='\033[0;32m' YELLOW='\033[1;33m' RED='\033[0;31m' GRAY='\033[0;37m' NC='\033[0m'

ok()   { echo -e "  ${GREEN}[OK]${NC}  $1"; }
warn() { echo -e "  ${YELLOW}[!!]${NC}  $1"; }
err()  { echo -e "  ${RED}[ERR]${NC} $1"; }
info() { echo -e "  ${GRAY}[--]${NC}  $1"; }

echo ""
echo -e "${CYAN}  ▄▄▄ ▄ ▄▄ ▄▄▄ ▄▄ ▄▄  ▄▄ ▄ ▄  ▄▄ ▄ ▄▄ ▄▄${NC}"
echo -e "${CYAN}  DragonGuard — proximity laptop security${NC}"
echo ""

# ─── Prerequisites ─────────────────────────────────────────────────────────────
missing=0
command -v python3 &>/dev/null || { err "python3 not found"; missing=1; }
command -v node    &>/dev/null || { err "node not found";    missing=1; }
command -v npm     &>/dev/null || { err "npm not found";     missing=1; }
[ $missing -eq 1 ] && exit 1

ok "Python: $(python3 --version)"
ok "Node:   $(node --version)"

# ─── Setup mode ────────────────────────────────────────────────────────────────
if [ "$1" = "--setup" ]; then
    echo ""
    echo -e "${CYAN}  First-time setup${NC}"
    echo ""

    # .env
    ENV_FILE="$BACKEND/.env"
    if [ ! -f "$ENV_FILE" ]; then
        SECRET=$(openssl rand -hex 32 2>/dev/null || cat /dev/urandom | tr -dc 'a-zA-Z0-9' | fold -w 40 | head -1)
        MASTER=$(openssl rand -hex 16 2>/dev/null || cat /dev/urandom | tr -dc 'a-zA-Z0-9' | fold -w 24 | head -1)
        cat > "$ENV_FILE" <<EOF
DATABASE_URL=sqlite:///./dragonguard.db
SECRET_KEY=$SECRET
MASTER_KEY=$MASTER
EOF
        ok "Created .env"
        warn "Master key: $MASTER  (save this!)"
    else
        info ".env exists, skipping"
    fi

    # Python venv
    if [ ! -d "$BACKEND/venv" ]; then
        info "Creating Python virtualenv..."
        python3 -m venv "$BACKEND/venv"
        "$BACKEND/venv/bin/pip" install -r "$BACKEND/requirements.txt" -q
        ok "Python deps installed"
    else
        info "venv exists, skipping"
    fi

    # npm
    if [ ! -d "$DASH/node_modules" ]; then
        info "Installing npm packages..."
        (cd "$DASH" && npm install --silent)
        ok "npm packages installed"
    else
        info "node_modules exists, skipping"
    fi

    ok "Setup complete. Run ./start.sh to launch."
    echo ""
    info "Provision your company (replace MASTER_KEY with the value above):"
    echo ""
    echo -e "${GRAY}  curl -s -X POST http://localhost:8000/provision/company \\"
    echo -e "    -H 'x-master-key: <MASTER_KEY>' \\"
    echo -e "    -H 'Content-Type: application/json' \\"
    echo -e "    -d '{\"company_name\":\"Acme\",\"admin_email\":\"admin@acme.com\",\"admin_password\":\"yourpass\"}' \\"
    echo -e "    | python3 -m json.tool${NC}"
    echo ""
    exit 0
fi

# ─── Guard: setup done? ────────────────────────────────────────────────────────
[ ! -d "$BACKEND/venv" ] && { warn "Run ./start.sh --setup first"; exit 1; }
[ ! -d "$DASH/node_modules" ] && { warn "Run ./start.sh --setup first"; exit 1; }

# ─── Launch ────────────────────────────────────────────────────────────────────
echo ""
echo -e "${CYAN}  Starting services...${NC}"
echo ""

PIDS=()

cleanup() {
    echo ""
    echo -e "${CYAN}  Shutting down...${NC}"
    for pid in "${PIDS[@]}"; do
        kill "$pid" 2>/dev/null && ok "Stopped PID $pid"
    done
    # Kill any child processes too
    kill 0 2>/dev/null
    exit 0
}
trap cleanup INT TERM

# Backend
(
    cd "$BACKEND"
    "$BACKEND/venv/bin/uvicorn" app.main:app --port 8000 2>&1 | \
        while IFS= read -r line; do echo -e "  ${CYAN}[backend  ]${NC} $line"; done
) &
PIDS+=($!)
ok "Backend   → http://localhost:8000   (API docs: http://localhost:8000/docs)"

# Brief pause so backend DB init runs before dashboard opens
sleep 1

# Dashboard
(
    cd "$DASH"
    npm run dev 2>&1 | \
        while IFS= read -r line; do echo -e "  \033[0;35m[dashboard]${NC} $line"; done
) &
PIDS+=($!)
ok "Dashboard → http://localhost:5173"

echo ""
echo -e "${GRAY}  ──────────────────────────────────────────────────${NC}"
echo -e "${GRAY}  Agent runs separately on your Windows machine.${NC}"
echo -e "${GRAY}  Ctrl+C to stop everything.${NC}"
echo -e "${GRAY}  ──────────────────────────────────────────────────${NC}"
echo ""

# Wait for all background jobs
wait
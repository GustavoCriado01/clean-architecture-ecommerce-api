#!/usr/bin/env bash
#
# dev-up.sh — sobe a solução completa no ambiente DEV e expõe via Cloudflare quick tunnel.
#
# Sobe, nesta ordem:
#   1. Postgres (container Docker)
#   2. Store.Api      -> http://localhost:8080
#   3. Store.Worker   -> http://localhost:8081  (Hangfire / e-mails)
#   4. Storefront     -> http://localhost:3000  (Vite, proxy /api -> :8080)
#   5. Admin panel    -> http://localhost:5173  (Vite, proxy /api -> :8080)
#   6. Dois quick tunnels (storefront + admin) e imprime as URLs públicas.
#
# Logs/PIDs ficam em .devrun/ (ignorado pelo git).
# Para derrubar tudo: scripts/dev-down.sh
#
set -uo pipefail

# ---------------------------------------------------------------- config ----
BACKEND_DIR="/home/gcriado/Downloads/claude-code-ecommerce-plan"
FRONTEND_DIR="/home/gcriado/Downloads/ecommerce-frontend"
PG_CONTAINER="store-pg"
CONN="Host=localhost;Port=5432;Database=store;Username=store;Password=store"
RUN_DIR="$BACKEND_DIR/.devrun"
mkdir -p "$RUN_DIR"

# dotnet em user space (ver memória env-dotnet-ubuntu-split)
export DOTNET_ROOT="$HOME/.local/dotnet"
export PATH="$HOME/.local/dotnet:$HOME/.dotnet/tools:$HOME/.local/bin:$PATH"

# node via nvm (ver memória env-node-via-nvm)
export NVM_DIR="$HOME/.nvm"
# shellcheck disable=SC1091
[ -s "$NVM_DIR/nvm.sh" ] && . "$NVM_DIR/nvm.sh"

# ------------------------------------------------------------- helpers ------
c_blue="\033[1;34m"; c_green="\033[1;32m"; c_red="\033[1;31m"; c_off="\033[0m"
log()  { printf "\n${c_blue}==> %s${c_off}\n" "$*"; }
ok()   { printf "    ${c_green}OK${c_off} %s\n" "$*"; }
err()  { printf "    ${c_red}FALHA${c_off} %s\n" "$*"; }

kill_port() { fuser -k "$1/tcp" >/dev/null 2>&1 || true; }

wait_http() { # url nome [tentativas]
  local url="$1" name="$2" tries="${3:-40}" code
  for ((i=1; i<=tries; i++)); do
    code=$(curl -s -o /dev/null -w '%{http_code}' "$url" 2>/dev/null || true)
    [ "$code" = "200" ] && { ok "$name ($url)"; return 0; }
    sleep 2
  done
  err "$name não respondeu em $url"; return 1
}

start_bg() { # nome dir "comando..."  -> roda em background, grava .log e .pid
  local name="$1" dir="$2"; shift 2
  ( cd "$dir" && nohup "$@" >"$RUN_DIR/$name.log" 2>&1 & echo $! >"$RUN_DIR/$name.pid" )
}

get_tunnel_url() { # arquivo-log
  local f="$1" url
  for ((i=1; i<=30; i++)); do
    url=$(grep -oE 'https://[a-z0-9-]+\.trycloudflare\.com' "$f" 2>/dev/null | head -1)
    [ -n "$url" ] && { echo "$url"; return 0; }
    sleep 1
  done
  return 1
}

# ------------------------------------------------------------- 1. Postgres --
log "Postgres ($PG_CONTAINER)"
if docker start "$PG_CONTAINER" >/dev/null 2>&1; then
  for i in {1..20}; do
    docker exec "$PG_CONTAINER" pg_isready -U store -d store >/dev/null 2>&1 && break
    sleep 1
  done
  ok "Postgres aceitando conexões (:5432)"
else
  err "não consegui iniciar o container '$PG_CONTAINER'. Confira 'docker ps -a'."
  exit 1
fi

# ------------------------------------------------------------- 2. Build -----
log "Build backend (Api + Worker)"
dotnet build "$BACKEND_DIR/src/Store.Api/Store.Api.csproj"       -c Debug -v q >/dev/null && ok "Store.Api" || { err "build Store.Api"; exit 1; }
dotnet build "$BACKEND_DIR/src/Store.Worker/Store.Worker.csproj" -c Debug -v q >/dev/null && ok "Store.Worker" || { err "build Store.Worker"; exit 1; }

# ------------------------------------------------------ 3+4. API e Worker ---
log "API :8080 + Worker :8081"
kill_port 8080; kill_port 8081
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__DefaultConnection="$CONN"
start_bg api    "$BACKEND_DIR/src/Store.Api"    dotnet run --no-build --no-launch-profile --urls "http://localhost:8080"
start_bg worker "$BACKEND_DIR/src/Store.Worker" dotnet run --no-build --no-launch-profile --urls "http://localhost:8081"
wait_http "http://localhost:8080/health" "API"
wait_http "http://localhost:8081/health" "Worker"

# ------------------------------------------------------- 5. Frontends -------
log "Frontends :3000 (storefront) + :5173 (admin)"
kill_port 3000; kill_port 5173
start_bg storefront "$FRONTEND_DIR/frontend/storefront"  npm run dev
start_bg admin      "$FRONTEND_DIR/frontend/admin-panel" npm run dev
wait_http "http://localhost:3000" "Storefront"
wait_http "http://localhost:5173" "Admin"

# ------------------------------------------------------- 6. Túneis ----------
log "Cloudflare quick tunnels"
pkill -f "cloudflared tunnel --url" >/dev/null 2>&1 || true
sleep 1
start_bg tunnel-storefront "$RUN_DIR" cloudflared tunnel --url http://localhost:3000 --no-autoupdate
start_bg tunnel-admin      "$RUN_DIR" cloudflared tunnel --url http://localhost:5173 --no-autoupdate
SF_URL=$(get_tunnel_url "$RUN_DIR/tunnel-storefront.log" || true)
AD_URL=$(get_tunnel_url "$RUN_DIR/tunnel-admin.log" || true)
[ -n "${SF_URL:-}" ] && ok "Storefront público: $SF_URL" || err "URL do storefront não saiu (ver $RUN_DIR/tunnel-storefront.log)"
[ -n "${AD_URL:-}" ] && ok "Admin público:      $AD_URL" || err "URL do admin não saiu (ver $RUN_DIR/tunnel-admin.log)"

# grava as URLs atuais para consulta rápida
{ echo "STOREFRONT=${SF_URL:-?}"; echo "ADMIN=${AD_URL:-?}"; echo "GERADO_EM=$(date '+%F %T')"; } > "$RUN_DIR/urls.txt"

# ------------------------------------------------------- Resumo -------------
printf "\n${c_green}========================================================${c_off}\n"
printf "${c_green} Solução no ar (DEV)${c_off}\n"
printf "${c_green}========================================================${c_off}\n"
printf "  Storefront (público): %s\n" "${SF_URL:-indisponível}"
printf "  Admin      (público): %s\n" "${AD_URL:-indisponível}"
printf "  Local: storefront http://localhost:3000 | admin http://localhost:5173\n"
printf "  API http://localhost:8080 (swagger /swagger) | Worker :8081\n"
printf "  Admin login: admin@store.local / admin123\n"
printf "  Logs: %s/*.log   |   Derrubar: scripts/dev-down.sh\n" "$RUN_DIR"
printf "  Obs.: as URLs *.trycloudflare.com mudam a cada execução.\n\n"

#!/usr/bin/env bash
#
# dev-down.sh — derruba o que o dev-up.sh subiu (API, Worker, frontends e túneis).
# O Postgres NÃO é parado por padrão (preserva o container rodando).
#   --pg  também para o container Postgres (store-pg).
#
set -uo pipefail

BACKEND_DIR="/home/gcriado/Downloads/claude-code-ecommerce-plan"
PG_CONTAINER="store-pg"
RUN_DIR="$BACKEND_DIR/.devrun"

stop_pid() { # nome
  local name="$1" pidfile="$RUN_DIR/$1.pid" pid
  [ -f "$pidfile" ] || return 0
  pid=$(cat "$pidfile" 2>/dev/null || true)
  [ -n "$pid" ] && kill "$pid" >/dev/null 2>&1 || true
  rm -f "$pidfile"
}

echo "==> Parando processos"
for n in tunnel-storefront tunnel-admin storefront admin api worker; do stop_pid "$n"; done
# garantia por porta / padrão (caso os PIDs tenham mudado)
for port in 8080 8081 3000 5173; do fuser -k "$port/tcp" >/dev/null 2>&1 || true; done
pkill -f "cloudflared tunnel --url" >/dev/null 2>&1 || true
echo "    OK API, Worker, frontends e túneis derrubados."

if [ "${1:-}" = "--pg" ]; then
  echo "==> Parando Postgres ($PG_CONTAINER)"
  docker stop "$PG_CONTAINER" >/dev/null 2>&1 && echo "    OK" || echo "    (já estava parado)"
else
  echo "    Postgres mantido no ar. Use 'scripts/dev-down.sh --pg' para pará-lo também."
fi

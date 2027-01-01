#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export CHECK_PORT="${CHECK_PORT:-6420}"
export RECONCILE_PORT="$CHECK_PORT"
name="spx-check-$$"
if [[ -n "$(docker compose ls -aq --filter "name=^$name$")" ]];then
  echo "An earlier project uses the same test name." >&2
  exit 2
fi
python3 scripts/keys.py
python3 -m unittest discover -s scripts -p 'test_*.py'
npm run lint
function finish_settlement_check(){
  docker compose -p "$name" down --timeout 5 --rmi local
}
trap finish_settlement_check EXIT
trap 'exit 130' INT TERM HUP
docker compose -p "$name" --progress=plain build
docker compose -p "$name" up -d --no-build
python3 scripts/wait.py "$CHECK_PORT"
npm run e2e

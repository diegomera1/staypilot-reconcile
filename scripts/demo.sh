#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
python3 scripts/keys.py
echo 'Open http://127.0.0.1:6220 after startup unless RECONCILE_PORT is set. Control+C stops the app.'
docker compose up --build

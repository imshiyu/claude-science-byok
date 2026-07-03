#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
DATA_DIR="${CLAUDE_SCIENCE_DATA_DIR:-$HOME/.claude-science}"
CONFIG="$DATA_DIR/byok-proxy.json"
PID_FILE="$DATA_DIR/byok-proxy.pid"
LOG_FILE="$DATA_DIR/byok-proxy.log"

mkdir -p "$DATA_DIR"

if [ ! -f "$CONFIG" ]; then
  cp "$ROOT/config.example.json" "$CONFIG"
  chmod 600 "$CONFIG"
  echo "Created $CONFIG. Fill in api_key/base_url/model, then run again."
  exit 1
fi

chmod 600 "$CONFIG"

if ! python3 - <<'PY' >/dev/null 2>&1
import cryptography
PY
then
  python3 -m pip install --user cryptography >/dev/null
fi

python3 "$ROOT/setup_token.py" >/dev/null

read_config() {
  python3 - "$1" "$2" <<'PY'
import json, sys
from pathlib import Path
key, fallback = sys.argv[1], sys.argv[2]
cfg = json.loads((Path.home() / ".claude-science" / "byok-proxy.json").read_text())
print(cfg.get(key, fallback))
PY
}

HOST="$(read_config listen_host 127.0.0.1)"
PORT="$(read_config listen_port 8787)"

if ! curl --max-time 1 -fsS "http://$HOST:$PORT/health" >/dev/null 2>&1; then
  if [ -s "$PID_FILE" ]; then
    old_pid="$(cat "$PID_FILE" 2>/dev/null || true)"
    if [ -n "$old_pid" ] && kill -0 "$old_pid" 2>/dev/null; then
      kill "$old_pid" 2>/dev/null || true
      sleep 0.5
    fi
  fi

  cd "$ROOT"
  nohup python3 "$ROOT/proxy.py" >"$LOG_FILE" 2>&1 &
  echo "$!" >"$PID_FILE"
  sleep 1
fi

if ! curl --max-time 2 -fsS "http://$HOST:$PORT/health" >/dev/null; then
  echo "BYOK proxy did not pass health check."
  tail -n 80 "$LOG_FILE" 2>/dev/null || true
  exit 1
fi

export ANTHROPIC_BASE_URL="http://$HOST:$PORT"

claude-science stop >/dev/null 2>&1 || true
claude-science serve --no-browser --detached

science_url="$(claude-science url 2>/dev/null | grep -E '^https?://' | tail -n 1 || true)"

echo
echo "Claude Science BYOK is running."
echo "Proxy:  http://$HOST:$PORT"
if [ -n "$science_url" ]; then
  echo "URL:    $science_url"
fi
echo "Log:    $LOG_FILE"
echo "Stop:   claude-science stop && kill $(cat "$PID_FILE" 2>/dev/null || echo proxy-pid)"

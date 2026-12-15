#!/usr/bin/env bash
set -euo pipefail

# Put this script beside index.html and activity.csv.
DASHBOARD_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PORT="${PORT:-8080}"
URL="http://127.0.0.1:${PORT}/"

command -v python3 >/dev/null || { echo 'Python 3 is required.' >&2; exit 1; }
command -v xdg-open >/dev/null || { echo 'xdg-open is required to open your default browser.' >&2; exit 1; }
[[ -f "$DASHBOARD_DIR/index.html" ]] || { echo 'Put this script in the dashboard folder beside index.html.' >&2; exit 1; }

# Fail clearly if the requested port is already occupied.
python3 - "$PORT" <<'PY'
import socket, sys
try:
    port = int(sys.argv[1])
    if not 1 <= port <= 65535:
        raise ValueError('Port must be between 1 and 65535')
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', port))
except (OSError, ValueError) as error:
    print(f'Cannot use port {sys.argv[1]}: {error}. Try PORT=8081 bash start-dashboard.sh', file=sys.stderr)
    sys.exit(1)
PY

python3 -m http.server "$PORT" --bind 127.0.0.1 --directory "$DASHBOARD_DIR" &
SERVER_PID=$!
cleanup() {
    kill "$SERVER_PID" 2>/dev/null || true
    wait "$SERVER_PID" 2>/dev/null || true
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

# Wait briefly for the server before opening the browser.
python3 - "$URL" <<'PY'
import sys, time, urllib.request
for attempt in range(50):
    try:
        with urllib.request.urlopen(sys.argv[1], timeout=0.5) as response:
            if response.status == 200:
                break
    except OSError:
        time.sleep(0.1)
else:
    sys.exit('The local server did not start.')
PY
kill -0 "$SERVER_PID" 2>/dev/null || { echo 'The local server stopped unexpectedly.' >&2; exit 1; }
xdg-open "$URL" >/dev/null 2>&1 || echo "Open $URL in your browser."
echo "Dashboard running at $URL"
echo 'Keep this terminal open. Press Ctrl+C to stop.'
wait "$SERVER_PID"

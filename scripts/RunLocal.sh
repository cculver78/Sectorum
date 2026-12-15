#!/usr/bin/env bash

set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$SCRIPT_DIR/react-client"
VITE_BIN="$PROJECT_DIR/node_modules/.bin/vite"
export VITE_API_TARGET="${VITE_API_TARGET:-https://game.sectorum.net}"

if ! command -v node >/dev/null 2>&1; then
  echo 'Node.js is required to run the React client.' >&2
  exit 1
fi

if [[ ! -x "$VITE_BIN" ]]; then
  echo "React dependencies are missing: $VITE_BIN" >&2
  if command -v npm >/dev/null 2>&1; then
    echo 'Run "npm ci" from react-client/, then rerun RunLocal.sh.' >&2
  else
    echo 'npm is not installed. Install Node.js with npm, or restore react-client/node_modules.' >&2
  fi
  exit 1
fi

cd "$PROJECT_DIR"
echo "Using Sectorum API: $VITE_API_TARGET"
exec "$VITE_BIN" --config vite.config.ts --host 0.0.0.0

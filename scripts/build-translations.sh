#!/usr/bin/env bash
# Regenerates extension/frontend/public/translations/en/dev.yanpla.impostor.json from
# extension/frontend/src/translations.ts. Run this whenever you add or change a translation key,
# and commit the result - the JSON is what the panel actually loads at runtime.
set -euo pipefail

if [[ $# -lt 1 ]]; then
  echo "usage: $0 <path-to-calagopus-panel>" >&2
  exit 1
fi

PANEL="$(cd "$1" && pwd)"
REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
TSX="$PANEL/frontend/node_modules/.bin/tsx"

if [[ ! -x "$TSX" ]]; then
  echo "error: $TSX not found; run 'pnpm install' in $PANEL/frontend first" >&2
  exit 1
fi

"$TSX" "$REPO/scripts/build-translations.mts"

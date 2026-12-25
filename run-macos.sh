#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")" && pwd)"
CFG="${1:-Debug}"
OUT="$ROOT/bin/$CFG/net10.0"

cd "$ROOT"
dotnet build -c "$CFG" -v q

: > /tmp/amphetamine-net-run.log
cd "$OUT"
# macOS 26+: Avalonia RenderTimer uses broken CVDisplayLinkCreateWithActiveCGDisplays
exec env \
  DYLD_INSERT_LIBRARIES="$OUT/libcvdisplaylink_fix.dylib" \
  AMPHETAMINE_NET_CVFIX=1 \
  ./AmphetamineNet >> /tmp/amphetamine-net-run.log 2>&1

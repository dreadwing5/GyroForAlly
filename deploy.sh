#!/usr/bin/env bash
# Build inside the tr-dev distrobox and copy the mod + loader + SDL3 into the game folder.
set -euo pipefail
cd "$(dirname "$0")"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Tomb Raider}"
distrobox enter tr-dev -- cmake --build build
cp -v build/TR2013Gyro.asi third_party/SDL3/bin/SDL3.dll dist/version.dll "$GAME/"

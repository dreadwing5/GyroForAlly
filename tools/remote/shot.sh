#!/usr/bin/env bash
# Screenshot this machine's screen; works over SSH. Prints the file's path.
# Usage: shot.sh [output.png]
set -euo pipefail
export XDG_RUNTIME_DIR="${XDG_RUNTIME_DIR:-/run/user/$(id -u)}"
export DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=$XDG_RUNTIME_DIR/bus}"
out="$(realpath -m "${1:-/tmp/tr2013-shot-$(date +%Y%m%d-%H%M%S).png}")"
[ ! -e "$out" ] || { echo "$out already exists" >&2; exit 1; }

if pgrep -u "$(id -u)" -x plasmashell >/dev/null; then      # KDE desktop
    WAYLAND_DISPLAY="$(systemctl --user show-environment | sed -n 's/^WAYLAND_DISPLAY=//p')"
    export WAYLAND_DISPLAY="${WAYLAND_DISPLAY:-wayland-0}" QT_QPA_PLATFORM=wayland
    timeout 20 spectacle -b -n -f -o "$out" 2>/dev/null
else                                                      # Game Mode
    export GAMESCOPE_WAYLAND_DISPLAY="${GAMESCOPE_WAYLAND_DISPLAY:-gamescope-0}"
    timeout 20 gamescopectl screenshot "$out" >/dev/null
fi
for _ in $(seq 20); do                                    # the file is written asynchronously
    if [ -s "$out" ] && magick identify "$out" >/dev/null 2>&1; then echo "$out"; exit 0; fi
    sleep 0.25
done
echo "no screenshot was written" >&2; exit 1

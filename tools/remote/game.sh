#!/usr/bin/env bash
# Control Tomb Raider (2013) on this machine; works over SSH.
# Usage: game.sh start | stop | status | log [lines]
set -euo pipefail
APPID=203160
EXE=TombRaider.exe
LOG="${GAME:-$HOME/.local/share/Steam/steamapps/common/Tomb Raider}/TR2013Gyro.log"
export XDG_RUNTIME_DIR="${XDG_RUNTIME_DIR:-/run/user/$(id -u)}"

running() { pgrep -u "$(id -u)" -x "$EXE" >/dev/null; }

case "${1:-}" in
start)
    if running; then echo "already running"; exit 0; fi
    pgrep -u "$(id -u)" -x steam >/dev/null || { echo "Steam is not running; start it on this machine first" >&2; exit 1; }
    # systemd-run gives the command the desktop session's environment, which SSH lacks.
    systemd-run --user --collect --quiet steam "steam://rungameid/$APPID"
    for _ in $(seq 60); do
        if running; then echo "started"; exit 0; fi
        sleep 1
    done
    echo "game did not start within 60 s; take a screenshot to see why" >&2; exit 1 ;;
stop)
    # Asks the process to end. Progress since the last in-game checkpoint is lost.
    if ! running; then echo "not running"; exit 0; fi
    pkill -TERM -u "$(id -u)" -x "$EXE"
    for _ in $(seq 15); do
        if ! running; then echo "stopped"; exit 0; fi
        sleep 1
    done
    echo "still running after 15 s" >&2; exit 1 ;;
status)
    if running; then echo "game: running"; else echo "game: not running"; fi
    echo "gyro service: $(systemctl --user is-active tr2013gyro-dsu || true)" ;;
log) tail -n "${2:-30}" "$LOG" ;;
*) sed -n '2,3s/^# //p' "$0"; exit 2 ;;
esac

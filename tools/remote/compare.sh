#!/usr/bin/env bash
# Changes between our gyro and Gyro4All while Tomb Raider runs, after "gyro4all.sh on". Both read their settings again by themselves.
# Usage: compare.sh ours | gyro4all | status
set -euo pipefail
THEIRS="${GAME:-$HOME/.local/share/Steam/steamapps/common/Tomb Raider}/Gyro4All/gyrolib.ini"
OURS="${XDG_CONFIG_HOME:-$HOME/.config}/linux-gyro/games/203160.ini"
SPEED="$THEIRS.speed"  # what Gyro4All was set to before it was paused

# GyroLib writes the speed for fast turns down with the other one, so a pause would leave it at 0.
speed() { sed -i -E "s/^(context\.1\.(sensitivity|gyro\.fast_sensitivity)_x=)[0-9.]+/\1$1/; s/^(context\.1\.(sensitivity|gyro\.fast_sensitivity)_y=)[0-9.]+/\1$2/" "$THEIRS"; }
# Even at speed 0 Gyro4All throws away all mouse movement, and with it ours, when the controls go through Steam Input: 1 blocks, 0 lets it pass.
mouse() { sed -i -E "s/^(context\.1\.input\.steam_mouse=).*/\1$1/" "$THEIRS"; }
now() { sed -nE "s/^context\.1\.sensitivity_$1=([0-9.]+).*/\1/p" "$THEIRS"; }

case "${1:-}" in
ours)
    if [ ! -e "$SPEED" ]; then echo "$(now x) $(now y)" >"$SPEED"; speed 0 0; fi
    mouse 0
    if [ -e "$OURS.off" ]; then mv "$OURS.off" "$OURS"; fi ;;
gyro4all)
    if [ -e "$OURS" ]; then mv "$OURS" "$OURS.off"; fi
    if [ -e "$SPEED" ]; then read -r x y <"$SPEED"; speed "$x" "$y"; rm "$SPEED"; fi
    mouse 1 ;;
status) ;;
*) sed -n '2,3s/^# //p' "$0"; exit 2 ;;
esac
echo "Gyro4All: $(now x) $(now y)"
if [ -e "$OURS" ]; then echo "ours: $(sed -n 's/^Sensitivity=//p' "$OURS")"; else echo "ours: off"; fi

#!/usr/bin/env bash
# Runs on the Ally, from tools/ally.sh panel: puts the panel into Decky, whose plugin folder belongs to root, and restarts Decky.
set -euo pipefail
cd "$(dirname "$0")"
TO="$HOME/homebrew/plugins/gyro-for-ally"
# Restarting Decky loads Steam's screen again, which is no fun in the middle of a game.
if pgrep -f "[S]teamLaunch AppId=" >/dev/null; then echo "Close the game first." >&2; exit 1; fi
sudo mkdir -p "$TO/dist"
sudo install -m 0644 -o root -g root plugin.json package.json "$TO/"
sudo install -m 0644 -o "$(id -un)" -g "$(id -gn)" main.py "$TO/"
sudo install -m 0644 -o "$(id -un)" -g "$(id -gn)" dist/index.js "$TO/dist/"
sudo systemctl restart plugin_loader
echo "The panel is in. Open the ... menu, then Decky, then GyroForAlly."

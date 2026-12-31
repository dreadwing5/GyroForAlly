#!/usr/bin/env bash
# Switch Decky Loader to the stable v3.3.1 binary (Bazzite's installer picked the v4 prerelease,
# which only supports Steam beta clients). Plugins and settings in ~/homebrew are kept.
set -euo pipefail
SRC="$HOME/development/TR2013Gyro/deps/decky/PluginLoader-v3.3.1"
DEST="$HOME/homebrew/services/PluginLoader"
[ -s "$SRC" ] || { echo "missing $SRC"; exit 1; }
sudo systemctl stop plugin_loader
sudo install -m 0755 -o root -g root "$SRC" "$DEST"
sudo chcon -t bin_t "$DEST" 2>/dev/null || true
echo -n "v3.3.1" | sudo tee "$HOME/homebrew/services/.loader.version" >/dev/null
sudo systemctl start plugin_loader
echo "Decky Loader v3.3.1 installed and started."

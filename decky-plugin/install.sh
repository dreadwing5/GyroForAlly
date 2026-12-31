#!/usr/bin/env bash
# Installs the built plugin into Decky Loader (its plugin folder is owned by root) and restarts Decky.
set -euo pipefail
cd "$(dirname "$0")"
[ -f dist/index.js ] || { echo "Build first: distrobox enter tr-dev -- npm run build"; exit 1; }
DEST="$HOME/homebrew/plugins/TR2013Gyro"
sudo rm -rf "$DEST"
sudo mkdir -p "$DEST/dist"
sudo cp plugin.json package.json main.py "$DEST/"
sudo cp dist/index.js "$DEST/dist/"
sudo chown -R root:root "$DEST"
sudo systemctl restart plugin_loader
echo "Installed to $DEST; Decky restarted."

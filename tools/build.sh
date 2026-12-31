#!/usr/bin/env bash
# Builds build/GyroForAlly.zip, the whole plugin. Needs the .NET 10 SDK, gcc, Node and pnpm.
set -euo pipefail
cd "$(dirname "$0")/.."
out=build/gyro-for-ally
rm -rf "$out" build/publish build/GyroForAlly.zip
mkdir -p "$out"/{bin,dist,games}
dotnet publish service/GyroForAlly -c Release -o build/publish --nologo -v quiet &
service=$!
(cd panel && pnpm install --frozen-lockfile --ignore-scripts --silent && pnpm run build)
wait $service
install -m 0755 build/publish/gyro-for-ally "$out/bin/"
install -m 0644 panel/dist/index.js "$out/dist/"
install -m 0644 panel/{main.py,plugin.json,package.json} LICENSE third_party/GamepadMotion.LICENSE.txt "$out/"
install -m 0644 games/*.ini "$out/games/"
python3 -I tools/try-plugin.py "$out"
(cd build && zip -qrX GyroForAlly.zip gyro-for-ally)
unzip -l build/GyroForAlly.zip

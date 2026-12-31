#!/usr/bin/env bash
# Work on the Ally from this PC.
# Usage: ally.sh diff | push | service | panel | run <command...>
set -euo pipefail
cd "$(dirname "$0")/.."
HOST="${ALLY_HOST:-ally}"
DIR="${ALLY_DIR:-development/GyroForAlly}"  # relative to the home folder there
SSH=(ssh -o ConnectTimeout=10 -o ConnectionAttempts=3 -o ServerAliveInterval=5)
SYNC=(rsync -e "${SSH[*]}" --itemize-changes
      --exclude .git --exclude /build --exclude /deps --exclude node_modules --exclude __pycache__
      --exclude bin --exclude obj --exclude /recordings)

# The Ally's Wi-Fi dozes, and the first connection then fails with "No route to host".
wake() {
    local address
    address="$(ssh -G "$HOST" 2>/dev/null | awk '$1 == "hostname" { print $2 }')"
    for _ in $(seq 15); do
        if ping -c1 -W2 "$address" >/dev/null 2>&1; then return; fi
    done
    echo "the Ally does not answer; wake its screen and try again" >&2
    exit 1
}

case "${1:-}" in
diff) wake; "${SYNC[@]}" -rcn --delete ./ "$HOST:$DIR/" ;;
push) wake; "${SYNC[@]}" -rtpcu ./ "$HOST:$DIR/" ;;  # -u keeps files that are newer there
service)  # builds the motion service here, then swaps it in and restarts it there
    out="$(mktemp -d)"
    trap 'rm -rf "$out"' EXIT
    dotnet publish service/GyroForAlly -c Release -o "$out" --nologo -v quiet
    wake
    "${SSH[@]}" "$HOST" 'mkdir -p ~/.local/bin ~/.config/systemd/user' </dev/null
    rsync -e "${SSH[*]}" -t "$out/gyro-for-ally" "$HOST:.local/bin/"  # rsync swaps the file in whole
    rsync -e "${SSH[*]}" -t tools/gyro-for-ally.service "$HOST:.config/systemd/user/"
    "${SSH[@]}" "$HOST" 'systemctl --user daemon-reload && systemctl --user enable -q gyro-for-ally &&
        systemctl --user restart gyro-for-ally && sleep 1 && systemctl --user is-active gyro-for-ally' </dev/null ;;
panel)  # builds the Decky panel here and installs it there; asks for the password of the Ally
    (cd panel && pnpm install --frozen-lockfile --ignore-scripts --silent && pnpm run build)
    wake
    "${SSH[@]}" "$HOST" 'mkdir -p ~/.local/share/gyro-for-ally/panel' </dev/null
    rsync -e "${SSH[*]}" -tR panel/./{main.py,plugin.json,package.json,dist/index.js,install.sh} "$HOST:.local/share/gyro-for-ally/panel/"
    "${SSH[@]}" -t "$HOST" '~/.local/share/gyro-for-ally/panel/install.sh' ;;
run) shift; [ $# -gt 0 ] || { echo "run what?" >&2; exit 2; }
    wake; "${SSH[@]}" "$HOST" "cd '$DIR' && $*" ;;
*) sed -n '2,3s/^# //p' "$0"; exit 2 ;;
esac

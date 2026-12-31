#!/usr/bin/env bash
# Work on the Ally from this PC.
# Usage: ally.sh diff | push | send | update | run <command...>
set -euo pipefail
cd "$(dirname "$0")/.."
HOST="${ALLY_HOST:-ally}"
DIR="${ALLY_DIR:-development/GyroForAlly}"  # relative to the home folder there
PLUGIN=homebrew/plugins/gyro-for-ally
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
send)  # builds the plugin and puts the ZIP into Downloads there, to be installed in Decky
    tools/build.sh
    wake
    rsync -e "${SSH[*]}" -t build/GyroForAlly.zip "$HOST:Downloads/"
    echo "On the Ally: Decky settings, Developer, Install Plugin from ZIP File, Downloads, GyroForAlly.zip" ;;
update)  # builds the plugin and swaps its program and panel into the installed one, which needs no password
    tools/build.sh
    wake
    rsync -e "${SSH[*]}" -c build/gyro-for-ally/bin/gyro-for-ally "$HOST:$PLUGIN/bin/"  # rsync swaps the file in whole
    rsync -e "${SSH[*]}" -c build/gyro-for-ally/dist/index.js "$HOST:$PLUGIN/dist/"
    rsync -e "${SSH[*]}" -c build/gyro-for-ally/games/*.ini "$HOST:$PLUGIN/games/"
    "${SSH[@]}" "$HOST" 'pkill -TERM -f "^[^ ]*gyro-for-ally serve"; sleep 3; pgrep -af "^[^ ]*gyro-for-ally serve"' </dev/null  # the plugin starts it again
    echo "The program is new now. The panel is after Decky's Reload of the plugin; main.py only after sending the ZIP." ;;
run) shift; [ $# -gt 0 ] || { echo "run what?" >&2; exit 2; }
    wake; "${SSH[@]}" "$HOST" "cd '$DIR' && $*" ;;
*) sed -n '2,3s/^# //p' "$0"; exit 2 ;;
esac

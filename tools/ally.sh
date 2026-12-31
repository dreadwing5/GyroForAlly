#!/usr/bin/env bash
# Work on the Ally from this PC.
# Usage: ally.sh diff | push | deploy | run <command...>
set -euo pipefail
cd "$(dirname "$0")/.."
HOST="${ALLY_HOST:-ally}"
DIR="${ALLY_DIR:-development/TR2013Gyro}"  # relative to the home folder there
SSH=(ssh -o ConnectTimeout=10 -o ConnectionAttempts=3 -o ServerAliveInterval=5)
SYNC=(rsync -e "${SSH[*]}" --itemize-changes
      --exclude .git --exclude /build --exclude /deps --exclude node_modules --exclude __pycache__)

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
deploy)
    wake
    "${SSH[@]}" "$HOST" "cd '$DIR' && if tools/remote/game.sh status | grep -q '^game: running'; then
        echo 'the game is running; close it first' >&2; exit 1; fi; ./deploy.sh" </dev/null ;;
run) shift; [ $# -gt 0 ] || { echo "run what?" >&2; exit 2; }
    wake; "${SSH[@]}" "$HOST" "cd '$DIR' && $*" ;;
*) sed -n '2,3s/^# //p' "$0"; exit 2 ;;
esac

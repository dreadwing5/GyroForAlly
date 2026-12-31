#!/usr/bin/env bash
# Tries Gyro4All in Tomb Raider instead of our gyro, to compare how they feel. Close the game first.
# Usage: gyro4all.sh on <folder with the unpacked x86 release> | play | off | status
set -euo pipefail
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Tomb Raider}"
OURS="${XDG_CONFIG_HOME:-$HOME/.config}/linux-gyro/games/203160.ini"
MOD="$GAME/TR2013Gyro.asi"
KEPT="$HOME/linux-gyro-play/gyro4all-settings"

closed() { ! pgrep -u "$(id -u)" -x TombRaider.exe >/dev/null || { echo "Tomb Raider is running; save and close it first" >&2; exit 1; }; }

# InputPlumber shows the Ally's controls as a Deck pad with an id of its own (28de:12fd), which Gyro4All does not know.
# Its "deck" target has the id of a real Deck. As a DualSense Edge the game read the pad itself and looked up all the time.
# A restart of the Ally undoes this.
controls() {
    busctl --system call org.shadowblip.InputPlumber /org/shadowblip/InputPlumber/CompositeDevice0 \
        org.shadowblip.Input.CompositeDevice SetTargetDevices as 3 "$1" keyboard mouse
}

# Gyro4All switches its gyro off when the game brings a Visual C++ library older than 14.40. Without these two the game
# takes Proton's own.
OLD=("$GAME/msvcp140.dll" "$GAME/vcruntime140.dll")

swap() { if [ -e "$1" ]; then mv "$1" "$2"; fi; }

case "${1:-}" in
on)
    closed
    from="${2:?which folder?}"
    [ -e "$from/winmm.dll" ] && [ -d "$from/Gyro4All" ] || { echo "no Gyro4All in $from" >&2; exit 1; }
    [ -e "$GAME/version.dll" ] || { echo "the ASI loader is missing" >&2; exit 1; }
    controls deck  # first, so that nothing has changed yet if it fails
    cp -r "$from/Gyro4All" "$GAME/"
    if [ -d "$KEPT" ]; then cp "$KEPT"/*.ini "$GAME/Gyro4All/"; fi
    cp "$from/winmm.dll" "$GAME/gyro4all.asi"
    swap "$MOD" "$MOD.off"
    swap "$OURS" "$OURS.off"
    for f in "${OLD[@]}"; do swap "$f" "$f.off"; done ;;
play)
    # OpenGamepadUI sets the controls back to the Deck pad a moment after a game starts.
    "$(dirname "$0")/game.sh" start
    since="$(date '+%F %T')"  # after the start: closing a game resets them too
    for _ in $(seq 60); do
        if journalctl -u inputplumber --since "$since" -o cat --no-pager | grep -q 'Setting target devices.*deck-uhid'; then break; fi
        sleep 0.2
    done
    controls "${PAD:-deck}"
    exit 0 ;;
off)
    closed
    if compgen -G "$GAME/Gyro4All/*.ini" >/dev/null; then mkdir -p "$KEPT" && cp "$GAME"/Gyro4All/*.ini "$KEPT/"; fi
    rm -rf "$GAME/gyro4all.asi" "$GAME/Gyro4All"
    swap "$MOD.off" "$MOD"
    swap "$OURS.off" "$OURS"
    for f in "${OLD[@]}"; do swap "$f.off" "$f"; done
    controls deck-uhid ;;
status) ;;
*) sed -n '2,3s/^# //p' "$0"; exit 2 ;;
esac
for f in "$GAME/gyro4all.asi" "$MOD" "$OURS" "${OLD[@]}"; do if [ -e "$f" ]; then echo "on:  $(basename "$f")"; else echo "off: $(basename "$f")"; fi; done

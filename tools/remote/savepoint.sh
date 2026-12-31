#!/usr/bin/env bash
# Keeps places in Tomb Raider to test the gyro at; runs on the Ally.
# Usage: savepoint.sh keep <name> [slot] | put <name> | list
#   keep   copies the game's last save in a slot (1), which may be a little before the place you see
#   put    puts a kept place into slot 2, from where the game can load it at any time; the game must be closed
set -euo pipefail
KEPT="${KEPT:-$HOME/linux-gyro-play/savepoints/203160}"
TEST_SLOT=2  # the game must have saved there once itself, or Steam does not know the file
if [ -z "${SAVES:-}" ]; then
    found=("$HOME"/.local/share/Steam/userdata/*/203160/remote)
    [ ${#found[@]} -eq 1 ] && [ -d "${found[0]}" ] || { echo "found no saves, or those of several accounts; set SAVES" >&2; exit 1; }
    SAVES="${found[0]}"
fi
name="${2:-}"
needName() { [[ "$name" =~ ^[a-z0-9-]+$ ]] || { echo "give it a name of small letters, digits and dashes" >&2; exit 2; }; }

case "${1:-}" in
keep)
    needName
    from="$SAVES/save${3:-1}.dat"
    [ -f "$from" ] || { echo "no save in slot ${3:-1}" >&2; exit 1; }
    [ ! -e "$KEPT/$name" ] || { echo "$name is there already" >&2; exit 1; }
    mkdir -p "$KEPT/$name"
    cp -p "$from" "$KEPT/$name/save1.dat"
    cmp "$from" "$KEPT/$name/save1.dat"
    echo "kept $name, saved by the game at $(date -r "$from" '+%F %T')" ;;
put)
    needName
    kept="$KEPT/$name/save1.dat" to="$SAVES/save$TEST_SLOT.dat"
    [ -f "$kept" ] || { echo "no place called $name" >&2; exit 1; }
    if pgrep -u "$(id -u)" -x TombRaider.exe >/dev/null; then echo "close the game first" >&2; exit 1; fi
    if [ -f "$to" ] && ! cmp -s "$kept" "$to"; then  # what was in the slot is never lost
        mkdir -p "$KEPT/replaced"
        cp -p "$to" "$KEPT/replaced/$(date +%Y%m%d-%H%M%S).dat"
    fi
    cp "$kept" "$to.new" && mv "$to.new" "$to"  # with the time of now, so that Steam takes it for the newer one
    echo "$name is in slot $TEST_SLOT" ;;
list) find "$KEPT" -mindepth 2 -name save1.dat -printf '%TF %TH:%TM  %P\n' | sed 's#/save1.dat##' ;;
*) sed -n '2,5s/^# //p' "$0"; exit 2 ;;
esac

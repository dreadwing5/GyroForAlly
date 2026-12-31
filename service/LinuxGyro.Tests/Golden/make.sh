#!/usr/bin/env bash
# Makes the answers that AimTests.cs compares with, from the mod's own source. Run it after a change to the maths in src/main.cpp.
set -euo pipefail
cd "$(dirname "$0")"
root=../../..
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
sed -n '/^struct GyroProcessor {/,/^};/p; /^struct MouseOutput {/,/^};/p' "$root/src/main.cpp" > "$work/cut.inc"
g++ -O2 -std=c++20 -w -I "$work" -I "$root/third_party" golden.cpp -o "$work/golden"
"$work/golden" made-up.bin
for recording in "$root"/recordings/*.bin; do
    [ -e "$recording" ] && "$work/golden" "${recording%.bin}.golden" "$recording" &
done
wait

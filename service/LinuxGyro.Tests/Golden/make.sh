#!/usr/bin/env bash
# Makes the answers that AimTests.cs compares with, from the maths of the first version, a C++ mod (mod.inc).
set -euo pipefail
cd "$(dirname "$0")"
root=../../..
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
g++ -O2 -std=c++20 -w -I "$root/third_party" golden.cpp -o "$work/golden"
"$work/golden" made-up.bin
for recording in "$root"/recordings/*.bin; do
    [ -e "$recording" ] && "$work/golden" "${recording%.bin}.golden" "$recording" &
done
wait

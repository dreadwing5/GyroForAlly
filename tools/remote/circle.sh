#!/usr/bin/env bash
# Tomb Raider: waits until the owner aims calmly, then: a virtual mouse there and back, and 16 equal steps of 12 degrees to the right through the mod.
mkdir -p /tmp/lg-cam && cd /tmp/lg-cam || exit 1; rm -f c*.png c*.jpg m*.png m*.jpg
H=~/development/TR2013Gyro/tools/remote
coproc D { ~/.local/bin/linux-gyro drive --while-held 2>drive.log; }
say() { echo "$1" >&${D[1]}; read -r -t 8 r <&${D[0]} || { echo "no answer to: $1"; cat drive.log; exit 1; }; }
shot() { $H/shot.sh /tmp/lg-cam/$1.png >/dev/null; }
echo "hold" >&${D[1]}; read -r -t 310 r <&${D[0]} || { cat drive.log; exit 3; }; date +"started %T"; t=$SECONDS; say "mouse 0 0 0.1"; say "wait 0.3"
shot m0; say "mouse 300 0 0.4"; say "wait 0.15"; shot m1; say "mouse -300 0 0.4"; say "wait 0.15"
shot c00; for i in 01 02 03 04 05 06 07 08 09 10 11 12 13 14 15 16; do say "turn 12 0 0.4"; say "wait 0.1"; shot c$i; done
exec {D[1]}>&-; wait; echo "took $((SECONDS-t)) s"; $H/game.sh log 80 | grep -E "active=1" | tail -30 | cut -c1-70
systemctl --user is-active tr2013gyro-dsu
for f in m?.png c??.png; do magick $f -resize 960x -quality 92 ${f%.png}.jpg & done; wait

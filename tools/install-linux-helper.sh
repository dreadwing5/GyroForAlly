#!/usr/bin/env bash
# One-time setup of the Linux side: udev permission rule (needs sudo) + user service.
set -euo pipefail
cd "$(dirname "$0")"
[ -x ~/.local/bin/linux-gyro ] || { echo "run tools/ally.sh service on the PC first" >&2; exit 1; }
sudo install -m 0644 70-tr2013gyro-imu.rules /etc/udev/rules.d/70-tr2013gyro-imu.rules
sudo udevadm control --reload
sudo udevadm trigger --subsystem-match=input --action=change
mkdir -p ~/.config/systemd/user
install -m 0644 tr2013gyro-dsu.service ~/.config/systemd/user/tr2013gyro-dsu.service
systemctl --user daemon-reload
systemctl --user enable --now tr2013gyro-dsu.service
systemctl --user --no-pager status tr2013gyro-dsu.service | head -12

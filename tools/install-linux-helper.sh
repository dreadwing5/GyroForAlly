#!/usr/bin/env bash
# One-time setup of the Linux side: udev permission rule (needs sudo) + user service.
set -euo pipefail
cd "$(dirname "$0")"
[ -x ~/.local/bin/gyro-for-ally ] || { echo "run tools/ally.sh service on the PC first" >&2; exit 1; }
sudo install -m 0644 70-gyro-for-ally.rules /etc/udev/rules.d/70-gyro-for-ally.rules
sudo rm -f /etc/udev/rules.d/70-tr2013gyro-imu.rules  # its name until 2026-12-31
sudo udevadm control --reload
sudo udevadm trigger --subsystem-match=input --action=change
mkdir -p ~/.config/systemd/user
install -m 0644 gyro-for-ally.service ~/.config/systemd/user/gyro-for-ally.service
systemctl --user daemon-reload
systemctl --user enable --now gyro-for-ally.service
systemctl --user --no-pager status gyro-for-ally.service | head -12

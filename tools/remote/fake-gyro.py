#!/usr/bin/env python3
"""Send a fake controller turn to the TR2013Gyro mod, for testing without moving the Ally.

  fake-gyro.py --yaw 20            turn right 20 degrees (negative = left)
  fake-gyro.py --pitch -10         tilt down 10 degrees (positive = up)
  fake-gyro.py --yaw 20 --no-hold  same, without holding the left trigger (gyro should stay off)

Degrees are device rotation; the mod multiplies them by Sensitivity. The left trigger is held
only in the mod's input: the game itself does not see it, so Lara does not aim.

Temporarily replaces the tr2013gyro-dsu service, then starts it again. Turns ease in and out
because the mod's auto-calibration can treat a constant rotation as a controller at rest.
"""
import argparse
import importlib.util
import math
import os
import random
import signal
import socket
import struct
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.realpath(__file__))
spec = importlib.util.spec_from_file_location("dsu", os.path.join(HERE, "..", "tr2013gyro-dsu.py"))
sys.dont_write_bytecode = True
dsu = importlib.util.module_from_spec(spec)
spec.loader.exec_module(dsu)

SERVICE = "tr2013gyro-dsu.service"
RATE = 250
STILL = 3.0  # seconds at rest before the turn, so the mod can calibrate
os.environ.setdefault("XDG_RUNTIME_DIR", f"/run/user/{os.getuid()}")


def systemctl(*args):
    return subprocess.run(["systemctl", "--user", *args]).returncode


def poll_clients(sock, clients):
    while True:
        try:
            data, addr = sock.recvfrom(1024)
        except BlockingIOError:
            return
        if len(data) >= 20 and data[:4] == b"DSUC" and struct.unpack_from("<I", data, 16)[0] == dsu.MSG_PADDATA:
            clients.add(addr)


def run(sock, args):
    clients = set()
    deadline = time.monotonic() + args.wait
    while not clients:
        poll_clients(sock, clients)
        if time.monotonic() > deadline:
            print("the mod did not connect; is the game running with the mod loaded?", file=sys.stderr)
            return 1
        time.sleep(0.02)

    src = dsu.Source("fake-gyro", "fake")
    rng = random.Random(1)  # same noise every run
    dt = 1.0 / RATE
    up = [0.0, 1.0, 0.0]    # what the accelerometer reads, in g
    still, turn = int(STILL * RATE), round(args.duration * RATE)
    base_ts, start = time.monotonic_ns() // 1000, time.monotonic()
    for i in range(still + turn + RATE // 2):
        poll_clients(sock, clients)
        turning = still <= i < still + turn
        speed = (1 - math.cos(2 * math.pi * (i - still + 0.5) / turn)) / args.duration if turning else 0.0
        wx, wy = args.pitch * speed, -args.yaw * speed  # +y is a left turn
        rx, ry = math.radians(wx) * dt, math.radians(wy) * dt
        up = [up[0] - ry * up[2], up[1] + rx * up[2], up[2] + ry * up[0] - rx * up[1]]
        norm = math.sqrt(sum(v * v for v in up))
        up = [v / norm for v in up]
        held = turning and not args.no_hold
        src.buttons = [0, 1 if held else 0, 0, 0]
        src.l2 = 255 if held else 0
        gyro = [w + rng.gauss(0, 0.03) for w in (wx, wy, 0.0)]
        pkt = dsu.pad_data(i + 1, base_ts + i * 1_000_000 // RATE, up, gyro, src)
        for addr in clients:
            try:
                sock.sendto(pkt, addr)
            except OSError:
                pass
        time.sleep(max(0.0, start + (i + 1) * dt - time.monotonic()))
    print(f"sent yaw {args.yaw:g}, pitch {args.pitch:g} degrees over {args.duration:g} s")
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--yaw", type=float, default=0.0)
    ap.add_argument("--pitch", type=float, default=0.0)
    ap.add_argument("--duration", type=float, default=2.0, help="seconds the turn takes (default 2)")
    ap.add_argument("--no-hold", action="store_true", help="do not hold the left trigger")
    ap.add_argument("--wait", type=float, default=5.0, help="seconds to wait for the mod (default 5)")
    ap.add_argument("--port", type=int, default=dsu.PORT, help="other ports leave the service alone")
    args = ap.parse_args()
    if not args.yaw and not args.pitch:
        ap.error("give --yaw and/or --pitch")
    if args.duration < 0.1:
        ap.error("--duration must be at least 0.1")

    # Turn a dropped SSH connection or kill into a normal exit, so the service is restored.
    for sig in (signal.SIGHUP, signal.SIGTERM):
        signal.signal(sig, lambda *_: sys.exit(1))
    restore = args.port == dsu.PORT and systemctl("is-active", "--quiet", SERVICE) == 0
    try:
        if restore:
            systemctl("stop", SERVICE)
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
            sock.bind((dsu.HOST, args.port))
            sock.setblocking(False)
            return run(sock, args)
    finally:
        if restore and systemctl("start", SERVICE) != 0:
            print(f"could not restart {SERVICE}", file=sys.stderr)


if __name__ == "__main__":
    sys.exit(main())

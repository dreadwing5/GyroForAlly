#!/usr/bin/env python3
"""Minimal DSU ("cemuhook") motion server for Linux controllers.

Motion sources (all of them are watched; the one you last pressed a button on is served):
  * evdev motion sensors: any input device flagged INPUT_PROP_ACCELEROMETER, e.g.
    "Pro Controller (IMU)" (8BitDo / Switch Pro via hid-nintendo), "... Motion Sensors".
    Buttons come from the controller's main evdev node.
  * Steam Deck style HID controllers (28de:1205 real Deck, 28de:12fd InputPlumber's Deck
    emulation used for the ROG Ally): gyro, accel and buttons are parsed from the hidraw reports.

Served as DSU slot 0 on 127.0.0.1:26760 in SDL's axis convention (x = pitch axis / right,
y = yaw axis / up, z = roll axis / toward the player), accel in g, gyro in deg/s.
The DSU MAC address identifies the source, so clients can keep per-device calibration.
No dependencies beyond the Python standard library.
"""
import fcntl
import glob
import os
import re
import select
import socket
import struct
import sys
import time
import zlib

HOST, PORT = "127.0.0.1", 26760
PROTOCOL = 1001
MSG_VERSION, MSG_PORTS, MSG_PADDATA = 0x100000, 0x100001, 0x100002
CLIENT_TIMEOUT = 5.0
RESCAN_INTERVAL = 2.0
KICK_AFTER = 1.0      # seconds without motion samples before re-enabling a Switch controller's IMU
KICK_INTERVAL = 3.0

EV_SYN, EV_KEY, EV_ABS, EV_MSC = 0x00, 0x01, 0x03, 0x04
SYN_REPORT, MSC_TIMESTAMP = 0, 5
INPUT_PROP_ACCELEROMETER = 6
VENDOR_NINTENDO = 0x057E
DECK_IDS = {(0x28DE, 0x1205), (0x28DE, 0x12FD)}
EVENT = struct.Struct("llHHi")  # struct input_event on 64-bit
SERVER_ID = os.getpid() & 0xFFFFFFFF
STANDARD_GRAVITY = 9.80665


def log(msg):
    print(msg, file=sys.stderr, flush=True)


def eviocgabs(axis):
    return (2 << 30) | (24 << 16) | (ord("E") << 8) | (0x40 + axis)


EVIOCGKEY = (2 << 30) | (96 << 16) | (ord("E") << 8) | 0x18

# Button state uses the DSU layout:
#   byte 0: share, L3, R3, options, up, right, down, left
#   byte 1: L2, R2, L1, R1, north, east, south, west
#   byte 2: home
#   byte 3: DSU "touchpad click" byte; bit 0x01 unused here, and as a private extension
#           0x02 = left back button, 0x04 = right back button (Steam Deck L4/L5, R4/R5)
# evdev key code -> (DSU byte, bit)
KEYMAP = {
    0x13A: (0, 0x01),  # BTN_SELECT
    0x13D: (0, 0x02),  # BTN_THUMBL
    0x13E: (0, 0x04),  # BTN_THUMBR
    0x13B: (0, 0x08),  # BTN_START
    0x220: (0, 0x10),  # BTN_DPAD_UP
    0x223: (0, 0x20),  # BTN_DPAD_RIGHT
    0x221: (0, 0x40),  # BTN_DPAD_DOWN
    0x222: (0, 0x80),  # BTN_DPAD_LEFT
    0x138: (1, 0x01),  # BTN_TL2
    0x139: (1, 0x02),  # BTN_TR2
    0x136: (1, 0x04),  # BTN_TL
    0x137: (1, 0x08),  # BTN_TR
    0x133: (1, 0x10),  # BTN_NORTH
    0x131: (1, 0x20),  # BTN_EAST
    0x130: (1, 0x40),  # BTN_SOUTH
    0x134: (1, 0x80),  # BTN_WEST
    0x13C: (2, 0x01),  # BTN_MODE (home)
}

# Steam Deck ulButtonsL bit -> (DSU byte, bit)
DECK_BUTTONS = {
    0x00000001: (1, 0x02),  # R2
    0x00000002: (1, 0x01),  # L2
    0x00000004: (1, 0x08),  # R1
    0x00000008: (1, 0x04),  # L1
    0x00000010: (1, 0x10),  # Y (north)
    0x00000020: (1, 0x20),  # B (east)
    0x00000040: (1, 0x80),  # X (west)
    0x00000080: (1, 0x40),  # A (south)
    0x00000100: (0, 0x10),  # d-pad up
    0x00000200: (0, 0x20),  # d-pad right
    0x00000400: (0, 0x80),  # d-pad left
    0x00000800: (0, 0x40),  # d-pad down
    0x00001000: (0, 0x01),  # view
    0x00002000: (2, 0x01),  # steam (home)
    0x00004000: (0, 0x08),  # menu
    0x00400000: (0, 0x02),  # L3
    0x04000000: (0, 0x04),  # R3
}


def mac_for(key):
    return b"TRG" + (zlib.crc32(key.encode()) & 0xFFFFFF).to_bytes(3, "little")


class Source:
    """Common state: DSU-layout buttons, analog triggers, activity tracking."""

    def __init__(self, key, name):
        self.key, self.name, self.mac = key, name, mac_for(key)
        self.buttons = [0, 0, 0, 0]
        self.l2 = self.r2 = 0
        self.pressed = False  # set when a button goes down; consumed by the selector

    def set_buttons(self, new):
        if any(n & ~o for n, o in zip(new, self.buttons)):
            self.pressed = True
        self.buttons = list(new)

    def maybe_kick(self, now):
        pass


class EvdevImuSource(Source):
    def __init__(self, sysdir, devnode, name, vendor):
        super().__init__(devnode, name)
        self.vendor = vendor
        self.fd = os.open(devnode, os.O_RDONLY | os.O_NONBLOCK)
        self.res = []
        for axis in range(6):  # ABS_X..ABS_Z accel, ABS_RX..ABS_RZ gyro
            info = struct.unpack("6i", fcntl.ioctl(self.fd, eviocgabs(axis), bytes(24)))
            self.res.append(float(info[5]) or 1.0)
        self.raw = [0] * 6
        self.msc_last = None
        self.msc_total = 0
        self.hidraw = self._hidraw_for(sysdir)
        self.btn_fd, self.btn_node = self._open_buttons(sysdir)
        self.last_sample = time.monotonic()
        self.next_kick = 0.0
        self.kick_counter = 0

    @staticmethod
    def _hidraw_for(sysdir):
        nodes = glob.glob(os.path.realpath(sysdir + "/device/device") + "/hidraw/hidraw*")
        return "/dev/" + os.path.basename(nodes[0]) if nodes else None

    def _open_buttons(self, sysdir):
        me = os.path.basename(sysdir)
        for node in sorted(glob.glob(os.path.realpath(sysdir + "/device/device") + "/input/input*/event*")):
            if os.path.basename(node) == me:
                continue
            devnode = "/dev/input/" + os.path.basename(node)
            try:
                fd = os.open(devnode, os.O_RDONLY | os.O_NONBLOCK)
            except OSError as e:
                log(f"cannot read buttons from {devnode}: {e}")
                continue
            keys = fcntl.ioctl(fd, EVIOCGKEY, bytes(96))
            state = [0, 0, 0, 0]
            for code, (byte, bit) in KEYMAP.items():
                if keys[code // 8] & (1 << (code % 8)):
                    state[byte] |= bit
            self.buttons = state
            return fd, devnode
        return None, None

    def fds(self):
        return [self.fd] + ([self.btn_fd] if self.btn_fd is not None else [])

    def close(self):
        os.close(self.fd)
        if self.btn_fd is not None:
            os.close(self.btn_fd)

    def handle(self, fd):
        if fd == self.btn_fd:
            data = os.read(fd, EVENT.size * 64)
            state = list(self.buttons)
            for off in range(0, len(data) - EVENT.size + 1, EVENT.size):
                _, _, etype, code, value = EVENT.unpack_from(data, off)
                if etype == EV_KEY and code in KEYMAP:
                    byte, bit = KEYMAP[code]
                    state[byte] = state[byte] | bit if value else state[byte] & ~bit
            self.set_buttons(state)
            self.l2 = 255 if self.buttons[1] & 0x01 else 0
            self.r2 = 255 if self.buttons[1] & 0x02 else 0
            return []

        samples = []
        data = os.read(fd, EVENT.size * 128)
        for off in range(0, len(data) - EVENT.size + 1, EVENT.size):
            sec, usec, etype, code, value = EVENT.unpack_from(data, off)
            if etype == EV_ABS and code < 6:
                self.raw[code] = value
            elif etype == EV_MSC and code == MSC_TIMESTAMP:
                value &= 0xFFFFFFFF
                if self.msc_last is not None:
                    self.msc_total += (value - self.msc_last) & 0xFFFFFFFF
                self.msc_last = value
            elif etype == EV_SYN and code == SYN_REPORT:
                ts = self.msc_total if self.msc_last is not None else sec * 1_000_000 + usec
                v = [self.raw[i] / self.res[i] for i in range(6)]
                accel, gyro = v[0:3], v[3:6]
                if self.vendor == VENDOR_NINTENDO:  # same correction SDL applies
                    accel = [-accel[1], accel[2], -accel[0]]
                    gyro = [-gyro[1], gyro[2], -gyro[0]]
                self.last_sample = time.monotonic()
                samples.append((ts, accel, gyro))
        return samples

    def maybe_kick(self, now):
        """Switch controllers (and clones like 8BitDo in Switch mode) can be left in the basic
        0x3F report mode with the IMU off, e.g. when Steam and hid-nintendo both talk to them.
        Re-send 'enable IMU' + 'full report mode' over hidraw when motion data stops."""
        if self.vendor != VENDOR_NINTENDO or not self.hidraw:
            return
        if now - self.last_sample < KICK_AFTER or now < self.next_kick:
            return
        self.next_kick = now + KICK_INTERVAL
        rumble = bytes([0x00, 0x01, 0x40, 0x40, 0x00, 0x01, 0x40, 0x40])
        try:
            fd = os.open(self.hidraw, os.O_WRONLY)
            try:
                for cmd, arg in ((0x40, 0x01), (0x03, 0x30)):  # enable IMU, full report mode
                    os.write(fd, bytes([0x01, self.kick_counter & 0xF]) + rumble + bytes([cmd, arg]))
                    self.kick_counter += 1
                    time.sleep(0.05)
            finally:
                os.close(fd)
            log(f"no motion data from {self.name}; re-enabled IMU via {self.hidraw}")
        except OSError as e:
            log(f"could not re-enable IMU via {self.hidraw}: {e}")


class DeckHidSource(Source):
    """Steam Deck controller reports (report 0x01, type 0x09). InputPlumber's Deck emulation
    sends accel in m/s^2 instead of the Deck's 2 g / 32768 scale, so the unit is detected."""

    GYRO_SCALE = 2000.0 / 32768.0  # deg/s per LSB

    def __init__(self, devnode, name):
        super().__init__(devnode, name)
        self.fd = os.open(devnode, os.O_RDONLY | os.O_NONBLOCK)

    def fds(self):
        return [self.fd]

    def close(self):
        os.close(self.fd)

    def handle(self, fd):
        samples = []
        while True:
            try:
                d = os.read(fd, 128)
            except BlockingIOError:
                break
            if len(d) < 48 or d[0] != 0x01 or d[2] != 0x09:
                continue
            lbuttons, hbuttons = struct.unpack_from("<II", d, 8)
            ax, ay, az, gx, gy, gz = struct.unpack_from("<6h", d, 24)
            trig_l, trig_r = struct.unpack_from("<2H", d, 44)

            state = [0, 0, 0, 0]
            for mask, (byte, bit) in DECK_BUTTONS.items():
                if lbuttons & mask:
                    state[byte] |= bit
            if hbuttons & 0x200 or lbuttons & 0x8000:   # L4 / L5
                state[3] |= 0x02
            if hbuttons & 0x400 or lbuttons & 0x10000:  # R4 / R5
                state[3] |= 0x04
            self.l2 = min(255, trig_l * 255 // 32767)
            self.r2 = min(255, trig_r * 255 // 32767)
            if self.l2 > 76:
                state[1] |= 0x01
            if self.r2 > 76:
                state[1] |= 0x02
            self.set_buttons(state)

            mag = (ax * ax + ay * ay + az * az) ** 0.5
            accel_scale = 2.0 / 32768.0 if mag > 1000 else 1.0 / STANDARD_GRAVITY
            accel = [ax * accel_scale, az * accel_scale, -ay * accel_scale]  # same remap as SDL
            gyro = [gx * self.GYRO_SCALE, gz * self.GYRO_SCALE, -gy * self.GYRO_SCALE]
            samples.append((time.monotonic_ns() // 1000, accel, gyro))
        return samples


def scan_sources(known, warned):
    """Returns newly found sources (keys not already in `known`)."""
    found = []
    for sysdir in sorted(glob.glob("/sys/class/input/event*")):
        devnode = "/dev/input/" + os.path.basename(sysdir)
        if devnode in known:
            continue
        dev = sysdir + "/device"
        try:
            props = int(open(dev + "/properties").read().split()[-1], 16)
        except (OSError, ValueError):
            continue
        if not props & (1 << INPUT_PROP_ACCELEROMETER):
            continue
        name = open(dev + "/name").read().strip()
        vendor = int(open(dev + "/id/vendor").read(), 16)
        try:
            src = EvdevImuSource(sysdir, devnode, name, vendor)
        except PermissionError:
            if devnode not in warned:
                log(f"no permission for {devnode} ({name}); run tools/install-linux-helper.sh once")
                warned.add(devnode)
            continue
        except OSError:
            continue
        log(f"found {name}: motion {devnode}, buttons {src.btn_node}, hidraw {src.hidraw}")
        found.append(src)

    for sysdir in sorted(glob.glob("/sys/class/hidraw/hidraw*")):
        devnode = "/dev/" + os.path.basename(sysdir)
        if devnode in known:
            continue
        try:
            uevent = open(sysdir + "/device/uevent").read()
        except OSError:
            continue
        m = re.search(r"HID_ID=\w+:0000(\w{4}):0000(\w{4})", uevent)
        if not m or (int(m.group(1), 16), int(m.group(2), 16)) not in DECK_IDS:
            continue
        name = re.search(r"HID_NAME=(.*)", uevent).group(1).strip()
        try:
            src = DeckHidSource(devnode, name)
        except OSError as e:
            if devnode not in warned:
                log(f"cannot open {devnode} ({name}): {e}")
                warned.add(devnode)
            continue
        log(f"found {name}: Steam Deck style reports on {devnode}")
        found.append(src)
    return found


def packet(msg_type, payload):
    body = struct.pack("<I", msg_type) + payload
    head = b"DSUS" + struct.pack("<HHII", PROTOCOL, len(body), 0, SERVER_ID)
    pkt = bytearray(head + body)
    struct.pack_into("<I", pkt, 8, zlib.crc32(pkt) & 0xFFFFFFFF)
    return bytes(pkt)


def shared_header(src):
    # slot, state (2 = connected), model (2 = full gyro), connection (2 = bluetooth), mac, battery
    if src is None:
        return struct.pack("<BBBB6sB", 0, 0, 2, 2, bytes(6), 0)
    return struct.pack("<BBBB6sB", 0, 2, 2, 2, src.mac, 0x05)


def pad_data(counter, ts, accel, gyro, src):
    b1, b2, home, extra = src.buttons
    # buttons, home, touch (+ back-button extension), sticks (neutral), d-pad analog, face analog,
    # R1 L1 R2 L2, 2 touches
    inputs = bytes([b1, b2, home, extra, 128, 128, 128, 128]) + bytes(8)
    inputs += bytes([255 if b2 & 0x08 else 0, 255 if b2 & 0x04 else 0, src.r2, src.l2]) + bytes(12)
    payload = shared_header(src) + struct.pack("<BI", 1, counter) + inputs
    payload += struct.pack("<Q6f", ts, *accel, *gyro)
    return packet(MSG_PADDATA, payload)


def main():
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind((HOST, PORT))
    log(f"DSU server listening on {HOST}:{PORT}")
    clients = {}
    sources = {}          # key -> Source
    active = None         # Source currently served
    warned, next_scan, counter = set(), 0.0, 0

    def drop(src):
        nonlocal active
        log(f"{src.name} ({src.key}) disconnected")
        try:
            src.close()
        except OSError:
            pass
        sources.pop(src.key, None)
        if active is src:
            active = None

    while True:
        now = time.monotonic()
        if now >= next_scan:
            next_scan = now + RESCAN_INTERVAL
            for src in scan_sources(sources, warned):
                sources[src.key] = src

        fd_owner = {fd: src for src in sources.values() for fd in src.fds()}
        ready, _, _ = select.select([sock] + list(fd_owner), [], [], 0.5)

        if sock in ready:
            try:
                data, addr = sock.recvfrom(1024)
            except OSError:
                data = b""
            if len(data) >= 20 and data[:4] == b"DSUC":
                msg_type = struct.unpack_from("<I", data, 16)[0]
                if msg_type == MSG_VERSION:
                    sock.sendto(packet(MSG_VERSION, struct.pack("<H", PROTOCOL)), addr)
                elif msg_type == MSG_PORTS:
                    count = struct.unpack_from("<i", data, 20)[0] if len(data) >= 24 else 0
                    for slot in data[24:24 + max(0, min(count, 4))]:
                        hdr = shared_header(active) if slot == 0 else bytes([slot]) + bytes(10)
                        sock.sendto(packet(MSG_PORTS, hdr + b"\x00"), addr)
                elif msg_type == MSG_PADDATA:
                    if addr not in clients:
                        log(f"client {addr[0]}:{addr[1]} subscribed")
                    clients[addr] = now

        for fd in ready:
            src = fd_owner.get(fd)
            if src is None or src.key not in sources:
                continue
            try:
                samples = src.handle(fd)
            except OSError:
                drop(src)
                continue

            # Serve the controller that was last used: switch on any button press.
            if src.pressed:
                src.pressed = False
                if active is not src:
                    active = src
                    log(f"active controller: {src.name}")
            if active is None and samples:
                active = src
                log(f"active controller: {src.name}")
            if src is not active:
                continue

            for ts, accel, gyro in samples:
                counter = (counter + 1) & 0xFFFFFFFF
                pkt = pad_data(counter, ts, accel, gyro, src)
                for addr, seen in list(clients.items()):
                    if now - seen > CLIENT_TIMEOUT:
                        del clients[addr]
                        continue
                    try:
                        sock.sendto(pkt, addr)
                    except OSError:
                        pass

        for src in list(sources.values()):
            src.maybe_kick(now)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass

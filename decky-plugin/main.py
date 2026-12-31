"""Decky backend for TR2013 Gyro: reads and edits TR2013Gyro.ini in the Tomb Raider folder.

The mod reloads the file within ~0.5 s of it changing, so edits apply while the game runs.
Edits are done line by line so the file's comments and layout are kept.
"""
import asyncio
import os
import re
import socket
import struct
import time
import zlib

import decky

APP_ID = "203160"
INI_NAME = "TR2013Gyro.ini"

# Keys the panel may change: (section, key) -> validator returning the string to write.
_NUMBER = re.compile(r"^-?\d+(\.\d+)?$")
EDITABLE = {
    ("Gyro", "Enabled"), ("Gyro", "Sensitivity"), ("Gyro", "VerticalScale"), ("Gyro", "InvertX"), ("Gyro", "InvertY"),
    ("Gyro", "TighteningThreshold"), ("Gyro", "SmoothingThreshold"), ("Gyro", "AccelSensitivity"),
    ("Button", "Mode"), ("Button", "Button"),
    ("Output", "MouseCountsPerDegree"),
}
MODES = {"Always", "WhileHeld", "OffWhileHeld", "Toggle"}
BUTTONS = {
    "lefttrigger", "righttrigger", "leftshoulder", "rightshoulder", "l4", "r4",
    "leftstick", "rightstick", "a", "b", "x", "y", "view", "menu",
    "dpup", "dpdown", "dpleft", "dpright",
}

# DSU button bits (as sent by tools/tr2013gyro-dsu.py) -> ini button name.
# (byte offset in the pad-data packet, bit) ; order = priority when several go down together.
DSU_BUTTON_BITS = [
    (37, 0x01, "lefttrigger"), (37, 0x02, "righttrigger"), (39, 0x02, "l4"), (39, 0x04, "r4"),
    (37, 0x04, "leftshoulder"), (37, 0x08, "rightshoulder"), (36, 0x02, "leftstick"),
    (36, 0x04, "rightstick"), (37, 0x40, "a"), (37, 0x20, "b"), (37, 0x80, "x"), (37, 0x10, "y"),
    (36, 0x01, "view"), (36, 0x08, "menu"), (36, 0x10, "dpup"), (36, 0x40, "dpdown"),
    (36, 0x80, "dpleft"), (36, 0x20, "dpright"),
]
DSU_PORT = 26760


def _dsu_request():
    body = struct.pack("<I", 0x100002) + bytes(8)  # pad data, all pads
    pkt = bytearray(b"DSUC" + struct.pack("<HHII", 1001, len(body), 0, 0x7472) + body)
    struct.pack_into("<I", pkt, 8, zlib.crc32(pkt) & 0xFFFFFFFF)
    return bytes(pkt)


def _pressed_names(pkt):
    return [name for off, bit, name in DSU_BUTTON_BITS if pkt[off] & bit]


def capture_button_blocking(timeout):
    """Waits for a button to be newly pressed on the controller the DSU helper is serving."""
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.settimeout(0.2)
    try:
        baseline, next_request, end = None, 0.0, time.monotonic() + timeout
        while time.monotonic() < end:
            if time.monotonic() >= next_request:
                sock.sendto(_dsu_request(), ("127.0.0.1", DSU_PORT))
                next_request = time.monotonic() + 1.0
            try:
                pkt = sock.recv(256)
            except socket.timeout:
                continue
            if len(pkt) < 100 or pkt[:4] != b"DSUS" or struct.unpack_from("<I", pkt, 16)[0] != 0x100002:
                continue
            held = set(_pressed_names(pkt))
            if baseline is None:
                baseline = held  # ignore buttons that were already down when capture started
                continue
            baseline &= held     # a button released and pressed again counts as new
            new = [n for n in _pressed_names(pkt) if n not in baseline]
            if new:
                return {"ok": True, "button": new[0]}
        if baseline is None:
            return {"ok": False, "error": "No controller data. Is the tr2013gyro-dsu helper running?"}
        return {"ok": False, "error": "No button pressed."}
    finally:
        sock.close()


def _steam_roots():
    home = decky.DECKY_USER_HOME
    for root in (os.path.join(home, ".local/share/Steam"), os.path.join(home, ".steam/steam"),
                 os.path.join(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam")):
        if os.path.isdir(root):
            yield root


def find_ini():
    """Path of TR2013Gyro.ini in whichever Steam library has Tomb Raider installed."""
    libraries = []
    for root in _steam_roots():
        libraries.append(root)
        vdf = os.path.join(root, "steamapps", "libraryfolders.vdf")
        try:
            libraries += re.findall(r'"path"\s+"([^"]+)"', open(vdf, encoding="utf-8").read())
        except OSError:
            pass
    for lib in dict.fromkeys(libraries):
        acf = os.path.join(lib, "steamapps", f"appmanifest_{APP_ID}.acf")
        try:
            m = re.search(r'"installdir"\s+"([^"]+)"', open(acf, encoding="utf-8").read())
        except OSError:
            continue
        if m:
            return os.path.join(lib, "steamapps", "common", m.group(1), INI_NAME)
    return None


def read_ini(path):
    values, section = {}, None
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith(";"):
                continue
            m = re.match(r"^\[(.+)\]$", line)
            if m:
                section = m.group(1)
            elif "=" in line and section:
                key, value = line.split("=", 1)
                values[f"{section}.{key.strip()}"] = value.strip()
    return values


def write_value(path, section, key, value):
    with open(path, encoding="utf-8") as f:
        lines = f.readlines()
    current, section_end, done = None, None, False
    for i, line in enumerate(lines):
        stripped = line.strip()
        m = re.match(r"^\[(.+)\]$", stripped)
        if m:
            if current == section:
                section_end = i
            current = m.group(1)
            continue
        if current == section and "=" in stripped and not stripped.startswith(";"):
            if stripped.split("=", 1)[0].strip() == key:
                lines[i] = f"{key}={value}\n"
                done = True
                break
    if not done:
        if current == section and section_end is None:
            section_end = len(lines)
        if section_end is None:  # section missing entirely
            lines += [f"\n[{section}]\n", f"{key}={value}\n"]
        else:
            while section_end > 0 and not lines[section_end - 1].strip():
                section_end -= 1  # keep the blank line between sections
            lines.insert(section_end, f"{key}={value}\n")
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        f.writelines(lines)
    os.replace(tmp, path)


class Plugin:
    async def get_settings(self):
        path = find_ini()
        if not path:
            return {"found": False, "reason": "Tomb Raider (2013) is not installed in a Steam library."}
        if not os.path.exists(path):
            return {"found": False,
                    "reason": "TR2013Gyro.ini doesn't exist yet. Start the game once with the mod installed."}
        return {"found": True, "path": path, "values": read_ini(path)}

    async def set_setting(self, section, key, value):
        value = str(value)
        if (section, key) not in EDITABLE:
            return {"ok": False, "error": f"{section}.{key} is not editable"}
        if key == "Mode" and value not in MODES:
            return {"ok": False, "error": f"unknown mode {value}"}
        if key == "Button":
            names = [n.strip() for n in value.split(",") if n.strip()]
            bad = [n for n in names if n not in BUTTONS]
            if not names or bad:
                return {"ok": False, "error": f"unknown button {', '.join(bad) or value}"}
            value = ",".join(dict.fromkeys(names))
        if key not in ("Mode", "Button") and not _NUMBER.match(value):
            return {"ok": False, "error": f"not a number: {value}"}
        path = find_ini()
        if not path or not os.path.exists(path):
            return {"ok": False, "error": "TR2013Gyro.ini not found"}
        write_value(path, section, key, value)
        return {"ok": True}

    async def capture_button(self, timeout=6):
        return await asyncio.get_running_loop().run_in_executor(None, capture_button_blocking, float(timeout))

    async def _main(self):
        decky.logger.info("TR2013 Gyro backend loaded; ini: %s", find_ini())

    async def _unload(self):
        pass

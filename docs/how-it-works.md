# How it works

```
controller ── Linux motion service ──UDP 26760──> mod in the game ──mouse movement──> camera
     └─────── Steam Input (virtual Xbox pad) ───> game (buttons and sticks)
                                 Decky panel ──> TR2013Gyro.ini ──> mod
```

The gyro and the buttons take different ways. Steam gives the game an ordinary Xbox pad, which has no gyro, so the motion goes around it.

## The parts

**Mod** (`src/main.cpp`, 32-bit, built with MinGW). `version.dll` is the Ultimate ASI Loader and loads `TR2013Gyro.asi` with the game. About 1000 times a second it takes the newest motion, removes drift (GamepadMotionHelpers), converts it to Player Space, applies tightening, smoothing and sensitivity, and sends mouse movement. It moves nothing unless the game is in front and the gyro button is held. Without the service it falls back to SDL, which only helps if the game sees a pad with motion sensors. The settings file is read again within 0.5 s of a change. The log is `TR2013Gyro.log` in the game folder, new at each start.

**Motion service** (`service/`, C#, the program `linux-gyro`, run by the user service `tr2013gyro-dsu`). It speaks DSU, also known as cemuhook, on `127.0.0.1:26760`. It finds controllers in two ways:

- Motion sensors in evdev, such as "Pro Controller (IMU)" for the 8BitDo. The udev rule lets it read them without root.
- Steam Deck reports in hidraw (`28de:1205`, or `28de:12fd` from InputPlumber on the Ally).

It serves whichever controller last had a button pressed. For a game that has a file in `~/.config/linux-gyro/games` it does what the mod does (`service/LinuxGyro/Aiming`), moves a virtual mouse, and sends the motion to nobody. So a mod in the game rests and no turn counts twice. Which game is in front comes from `xprop -spy GAMESCOPE_FOCUSED_APP`, so this works in Gaming Mode only. While Steam's menu is open, that should be Steam and the gyro should rest; not checked yet. The back buttons travel in the byte that DSU uses for the touchpad (0x02 left, 0x04 right), which is our own addition.

**Panel** (`decky-plugin/`). `main.py` edits the settings file line by line, so comments stay. "Set by pressing a button" listens to the motion service. Only the keys listed in `EDITABLE` can be changed.

**Test helpers.** `tools/remote/` starts the game and takes screenshots, on the desktop and in Gaming Mode. `linux-gyro fake` stops the service, takes its place, sends a turn and starts it again, also when it is interrupted.

## On the Ally, outside this repo

| What | Where |
|---|---|
| Game folder | `~/.local/share/Steam/steamapps/common/Tomb Raider` (app id 203160) |
| In it, from us | `version.dll`, `TR2013Gyro.asi`, `SDL3.dll`, `TR2013Gyro.ini`, `TR2013Gyro.log` |
| Proton prefix | `~/.local/share/Steam/steamapps/compatdata/203160/pfx` |
| In `user.reg` | `[Software\\Wine\\DllOverrides]`: `"version"="native,builtin"` |
| In `system.reg` | `[System\\ControlSet001\\Services\\winebus]`: `EnableHidraw` = `054C:0DF2`, `054C:0CE6` (from the first approach) |
| udev rule | `/etc/udev/rules.d/70-tr2013gyro-imu.rules` |
| Service | `~/.local/bin/linux-gyro`, `~/.config/systemd/user/tr2013gyro-dsu.service` |
| Panel | `~/homebrew/plugins/TR2013Gyro` (owned by root) |
| Build container | distrobox `tr-dev`, Fedora 44 |
| Steam launch options | `-norestrictions -nomemrestrict -managed`, not needed by the mod |

Steam Input is on for both controllers.

`deps/` holds the original downloads and is not in git: SDL3 3.4.20 for MinGW, Ultimate ASI Loader (its `dinput8.dll` is our `dist/version.dll`) and the Decky Loader v3.3.1 binary that `tools/install-decky-3.3.1.sh` needs.

## Traps

**Loading the mod**
- `TombRaider.exe` does not import `dinput8.dll`, so the loader must be called `version.dll`. Another game may need another name: look at what its exe imports.
- The override is in the prefix, not in the launch options. A new prefix (deleted, or a reinstall) loses it, and the mod then silently does not load: no new log.
- Copying a DLL over one the game has loaded can crash it. Close the game before a deploy.

**Steam**
- Steam rewrites `localconfig.vdf` when it starts, so launch options and Steam Input changed in that file do not stay. Change them in Steam.
- Tomb Raider seems to listen only to XInput player 1. Steam's controller order decides who that is. Not confirmed.

**Wine and hidraw**
- `EnableHidraw` was first written as `str(7):"A\0054C..."`. `\005` is read as an octal escape, the value is garbled, winebus hangs and the game sees no controller at all. Write it as `hex(7)`, or with the three digits Wine itself uses: `"054C:0DF2\000054C:0CE6\0"`.
- `057E:2009` (Switch Pro, and the 8BitDo in Switch mode) must not be in that list. The 8BitDo then loses its buttons and stays in its basic mode.

**8BitDo Ultimate 2**
- Motion needs Bluetooth and Switch mode. It did not work through the 2.4G dongle.
- It can fall into its basic report mode (0x3F) without motion when Steam and the kernel both talk to it. The service notices after 1 s and switches the motion sensor on again.

**The Ally's own controls**
- InputPlumber shows them as a virtual Steam Deck pad (`28de:12fd`). Its accelerometer arrives in whole m/s², not in the Deck's scale, so the service detects the unit. The gyro does use the Deck's scale.
- The first approach was to turn it into a DualSense Edge. It is no longer needed and does not survive a reboot:
  `busctl --system call org.shadowblip.InputPlumber /org/shadowblip/InputPlumber/CompositeDevice0 org.shadowblip.Input.CompositeDevice SetTargetDevices as 3 ds5-edge keyboard mouse` (back: `deck-uhid`).
- InputPlumber 0.81.0 gives no program that uses SDL usable motion ([#715](https://github.com/ShadowBlip/InputPlumber/issues/715), fixed in 0.82.0): the pretend DualSense's sensor clock hardly moves, so a turn adds up to nothing, and the pretend Deck's gravity is about 1600 times too small. Its `deck` target (`28de:1205`) also confirms 0 bytes for a feature report, so SDL refuses it; 0.86.1 still does. The DualSense is right in 0.86.1: its clock and its calibration were measured.
- **Before the Ally is updated:** 0.86.0 turns round the Y axis of the Deck report ([b3599bd](https://github.com/ShadowBlip/InputPlumber/commit/b3599bd0232681dadd83a29f7adfb67a40ca3100)) and sends gravity in the Deck's scale. Our reader takes care of the scale, not of the axis, because the reports about it do not agree: measure it after the update, with a slow turn, a nod and a lean, and compare with gravity. Before 0.82 the turning speed had 12 counts for a degree per second instead of 16.384 (checked against gravity in the recordings), so all settings from before 2026-12-31 were in degrees 27 % too small. The old mod does not know that: its `TR2013Gyro.ini` still says 4.8 and would now be 37 % faster. Check turning and leaning right after an update.
- OpenGamepadUI sets the controls back to `deck-uhid` about 2 s after a game starts and again when it closes. The choice is `gamepad_profile_target` in `~/.local/share/opengamepadui/settings.cfg`, read when it starts. Do not swap the controls while Tomb Raider starts: it closes.
- As a DualSense Edge the game read the pad itself in one run and looked up all the time with the sticks at rest.

**Motion**
- A perfectly even turn can look like a controller at rest, and the automatic calibration would cancel it. Fake turns therefore ease in and out and carry a little noise.
- Calibration is kept per controller, by the id the service sends.
- The kernel tells only what changes. A reader must ask for the values once when it opens a sensor, or an axis that stands still is taken for zero.

**The camera**
- With a controller in use, Tomb Raider takes mouse movement only while Lara really aims. Without that nothing moves, neither from the mod nor from another mouse, although the log says `active=1`. So another gyro button, or always on, does not help for looking around.
- `linux-gyro fake` holds the trigger for the mod only. To see the camera move, the owner must hold the real left trigger during the fake turn, about 4 s for each.

**Pressing buttons from software**
- Do not use InputPlumber's `SendEvent`. In 0.81.0 it panics ("Cannot block the current thread from within a runtime") and the call times out. The controls survived it.
- `/dev/uinput` and `/dev/uhid` can be written without root, so virtual mice and controllers are possible.

**Gaming Mode**
- `focus=1` in the mod's log does not mean that Tomb Raider is in front. With another game in front and Tomb Raider behind it, the log still said so. Take a screenshot before a test.

**Decky**
- If Decky and Steam do not match, the whole Decky tab is gone, which looks like a broken plugin. With the stable Steam client of 2026-11-24, v3.2.1 failed (`window.App?.BFinishedInitStageOne is not a function`) and so did v4.0.0-pre1, which `ujust setup-decky install` chose (`Cannot read properties of undefined (reading 'jsx')`). v3.3.1 works.
- To diagnose, look for `window.DeckyPluginLoader` in SharedJSContext through CEF debugging on `127.0.0.1:8080` and read the console errors before reinstalling anything.
- Decky only shows in Gaming Mode and Big Picture, never in Steam's desktop window.

**Over SSH**
- SSH has no desktop environment, so Steam is started through `systemd-run --user`, and the screenshot script finds the display itself.

## If the gyro stops

1. `tools/remote/game.sh status`: is the service active?
2. `journalctl --user -u tr2013gyro-dsu -n 20`: is a controller found and active, and has a client subscribed?
3. `tools/remote/game.sh log`: `Gyro source: DSU`, then `active=1` with the trigger held and `focus=1`. In Gaming Mode, look at the screen too.
4. No new log at all: the mod did not load. Check `version.dll` and the override.
5. Ally's own gyro only: check that InputPlumber still offers `28de:12fd`.

# How it works

```
controller ── service (gyro-for-ally) ──virtual mouse──> game (camera)
     └─────── Steam Input (virtual Xbox pad) ───────> game (buttons and sticks)
```

The gyro and the buttons take different ways. Steam gives the game an ordinary Xbox pad, which has no gyro, so the motion goes around it.

## The parts

**Service** (`service/`, C#, the program `gyro-for-ally`). The plugin starts it and starts it again when it stops. It speaks DSU, also known as cemuhook, on `127.0.0.1:26760`. It reads the Steam Deck reports in hidraw (`28de:1205`, or `28de:12fd` from InputPlumber on the Ally), which Steam's udev rules let the user read. Other controllers are not supported here; the branch `feature/8bitdo` has the code for the 8BitDo Ultimate 2.

It serves whichever controller last had a button pressed. For a game that has a file in `~/.config/gyro-for-ally/games` it works out the aiming (`service/GyroForAlly/Aiming`), moves a virtual mouse, and sends the motion to nobody. So no turn counts twice if something in the game listens to DSU as well. Which game is in front comes from `xprop -spy GAMESCOPE_FOCUSED_APP`, so this works in Gaming Mode only. While Steam's menu is open, that should be Steam and the gyro should rest; not checked yet. The back buttons travel in the byte that DSU uses for the touchpad (0x02 left, 0x04 right), which is our own addition.

**Plugin.** `panel/` is a Decky plugin, and `tools/build.sh` packs it with the service and the files of `games/` into one ZIP. `main.py` keeps the service running. The service stops when its stdin closes, because Decky leaves the children of a plugin behind when it crashes. A game that has a file in `games/` starts with that, all others with the usual values. Its page (`src/index.tsx`) shows the settings of the game that runs, or of one picked from a list. `main.py` hands every change to `gyro-for-ally settings <game> Gyro.Sensitivity=3 ...`, which checks the whole file and swaps it in, with its comments. The service sees the new file within half a second. Speed and acceleration are saved together, because the file wants both in degrees.

**Choosing buttons.** `src/Chooser.tsx` is a page in the layout of Steam's "Choose Gyro Button(s)": the buttons stand around a drawing, and the drawing lights up the part that is meant. `gyro-for-ally settings` also tells the device's board name. The ROG Ally and Ally X get `ally.svg`, all others `controller.svg`, with L4 and R4 instead of M2 and M1. Each part of a drawing is a group with the button's name from the settings file as its id. The signs are Steam's own, loaded from Steam while it runs; they are not in this repo.

**Test helpers.** `tools/remote/` starts the game and takes screenshots, on the desktop and in Gaming Mode. `gyro-for-ally fake` stops the service, takes its place and sends a turn. The plugin starts the service again within two seconds.

## On the Ally, outside this repo

| What | Where |
|---|---|
| Game folder | `~/.local/share/Steam/steamapps/common/Tomb Raider` (app id 203160) |
| Proton prefix | `~/.local/share/Steam/steamapps/compatdata/203160/pfx` |
| In `user.reg`, of no use without the old mod | `[Software\\Wine\\DllOverrides]`: `"version"="native,builtin"` |
| In `system.reg`, which lets a game read a DualSense itself | `[System\\ControlSet001\\Services\\winebus]`: `EnableHidraw` = `054C:0DF2`, `054C:0CE6` (from the first approach) |
| Plugin with the service | `~/homebrew/plugins/gyro-for-ally`, its log in `~/homebrew/logs/gyro-for-ally` |
| Settings of the games | `~/.config/gyro-for-ally/games`; they stay when the plugin is removed |
| Steam launch options | `-norestrictions -nomemrestrict -managed` |

Steam Input is on.

## Problems

Everything that went wrong so far, with cause and fix, is in [`problems.md`](problems.md).

`/dev/uinput` and `/dev/uhid` can be written on Bazzite without root, so virtual mice and controllers are possible.

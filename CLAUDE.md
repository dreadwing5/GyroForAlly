# Linux Gyro

Gyro aiming for Tomb Raider (2013) on Linux. The mod itself is called `TR2013Gyro`. Read `docs/status.md` first: it says what works, what is open and what to do next. `docs/how-it-works.md` has the parts and every trap found so far; read it before touching input, Wine or Decky. `docs/decisions.md` says why things are so.

## Two computers

- **This PC** (Ubuntu) holds this repo, which is the main copy. It builds the motion service, but has no MinGW, no game and no controller to test with.
- **The ROG Ally** (Bazzite, `ssh ally`) builds the mod and runs everything. The project is in `~/development/TR2013Gyro` there, the motion service is `~/.local/bin/linux-gyro`.

`tools/ally.sh` is the way from here to there:

| Command | What it does |
|---|---|
| `tools/ally.sh diff` | lists files that differ (`*deleting` = only on the Ally) |
| `tools/ally.sh push` | copies changes over; files that are newer on the Ally are kept, nothing is deleted |
| `tools/ally.sh deploy` | builds there and installs the mod; refuses while the game runs |
| `tools/ally.sh service` | builds the motion service here, installs it there and restarts it |
| `tools/ally.sh run <command>` | runs a command in the project folder there |

Run `diff` before `push`, in case something was changed on the Ally.

- The Ally's Wi-Fi dozes. "No route to host" usually means that, not that it is off; the script pings until it answers. If it never does, ask the owner to wake the screen.
- `sudo` on the Ally needs the owner's password. Give the owner the command to run: `tools/install-linux-helper.sh`, `decky-plugin/install.sh` and `tools/install-decky-3.3.1.sh` all need it.

## Rules

- The owner does not like Python. New code on the Linux side is C# (.NET 10, Native AOT), in `service/`. Two exceptions, both agreed: `decky-plugin/main.py`, because Decky only loads Python, and the mod in C++ with CMake, because it is a 32-bit Windows DLL inside the game.
- The owner is playing on that machine. Never stop the game without asking: `game.sh stop` loses everything since the last checkpoint.
- Never take the camera or pause the gyro while the owner plays. On 2026-12-31 a waiting test started in the middle of a fight. Tests in a game use `linux-gyro drive --while-held`, and are started only after the owner has said, just then, that they are ready.
- `TR2013Gyro.ini` in the game folder holds the owner's own tuning. Never overwrite it; `reference/TR2013Gyro.ini` is a copy from 2026-12-31.
- Never edit the Proton prefix registry or Steam's files while the game or Steam runs. Read the traps in `docs/how-it-works.md` first.
- Only single-player games. No injected DLL or fake input in anything with anti-cheat.
- The panel follows Steam's own look and button names (L4, R4, LT), as the owner asked. The Pixel style is not used here.
- Nothing personal in the repo: no addresses, account ids or network details. Use the `ally` alias.
- Record trade-offs in `docs/decisions.md`, newest first. When something is learned the hard way, add it to `docs/how-it-works.md`, and keep `docs/status.md` true.

## Check a change

1. Motion service: in `service/`, `dotnet csharpier format .` (once: `dotnet tool restore`) and `dotnet test LinuxGyro.Tests`. Run `LinuxGyro.Tests/Golden/make.sh` once in a new copy, or the tests with the owner's recorded play are skipped. After a change to the maths in `src/main.cpp`, run it again and change `service/LinuxGyro/Aiming` with it. Then `tools/ally.sh service`, and read `journalctl --user -u tr2013gyro-dsu` on the Ally.
2. Mod: push, deploy, start the game, then `tools/remote/game.sh log`.
3. Movement: `~/.local/bin/linux-gyro fake --yaw 20` on the Ally, with the game in front and the owner holding the real left trigger: the game takes the mouse only while aiming. With `--no-hold` the camera stays still, which is enough to see in the log that motion arrives. How it feels can only be judged by the owner, holding the Ally.
4. Panel: build it on the Ally, let the owner run `decky-plugin/install.sh`, and look in Gaming Mode.

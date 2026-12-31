# GyroForAlly

Gyro aiming for the ROG Ally: a service that reads the gyro and turns the camera inside the game, in a Decky plugin, with a settings file for each game. The owner makes it to understand gyro aiming and to be able to change every part of it. Steam already does gyro as a mouse, so this does not. Read `docs/status.md` first: it says what works, what is open and what to do next. `docs/how-it-works.md` has the parts, `docs/problems.md` every problem so far with its cause and fix; read both before touching input or Wine. `docs/decisions.md` says why things are so.

## Two computers

- **This PC** (Ubuntu) holds this repo, which is the main copy. It builds the service, but has no game and no controller to test with.
- **The ROG Ally** (Bazzite, `ssh ally`) runs everything. A copy of the project is in `~/development/GyroForAlly` there, the plugin with the service in it is `~/homebrew/plugins/gyro-for-ally`.

`tools/ally.sh` is the way from here to there:

| Command | What it does |
|---|---|
| `tools/ally.sh diff` | lists files that differ (`*deleting` = only on the Ally) |
| `tools/ally.sh push` | copies changes over; files that are newer on the Ally are kept, nothing is deleted |
| `tools/ally.sh send` | builds the plugin and puts its ZIP into Downloads there; the owner installs it in Decky |
| `tools/ally.sh update` | builds the plugin and swaps the program and the panel into the installed one, without a password; not `main.py` |
| `tools/ally.sh run <command>` | runs a command in the project folder there |

Run `diff` before `push`, in case something was changed on the Ally.

- The Ally's Wi-Fi dozes. "No route to host" usually means that, not that it is off; the script pings until it answers. If it never does, ask the owner to wake the screen.
- `sudo` on the Ally needs the owner's password. Nothing here needs it any more; if something does, give the owner the command to run.

## Rules

- The owner does not like Python. All code is C# (.NET 10, Native AOT), in `service/`. Decky wants `panel/main.py`; it only starts `gyro-for-ally serve` and passes words on to `gyro-for-ally settings`, so keep it that small.
- Only the device's own controls are supported on `main`. The 8BitDo code is on the branch `feature/8bitdo`.
- The owner is playing on that machine. Never stop the game without asking: `game.sh stop` loses everything since the last checkpoint.
- Never take the camera or pause the gyro while the owner plays. On 2026-12-31 a waiting test started in the middle of a fight. A test that moves the camera is started only after the owner has said, just then, that they are ready.
- The files in `~/.config/gyro-for-ally/games` on the Ally hold the owner's own tuning. Show new values before saving over them.
- Never edit the Proton prefix registry or Steam's files while the game or Steam runs. Read `docs/problems.md` first.
- Only single-player games without anti-cheat: the service changes the memory of the game.
- Gyro4All is the model, but its code is GPL and must stay out. Take facts, check them in the game's own program, write the code ourselves.
- The Pixel style is not used here.
- Writing: short and plain, like a person. The README says what the app does and how to install it, nothing about folders, tools or SSH. No "this, not that". Docs hold only what somebody will need again.
- Nothing personal in the repo: no addresses, account ids or network details. Use the `ally` alias.
- Record trade-offs in `docs/decisions.md`, newest first. When something is learned the hard way, add it to `docs/problems.md`: what was seen, the cause, the fix; and keep `docs/status.md` true.

## Check a change

1. Service: in `service/`, `dotnet csharpier format .` (once: `dotnet tool restore`) and `dotnet test GyroForAlly.Tests`. Run `GyroForAlly.Tests/Golden/make.sh` once in a new copy, or the tests with the owner's recorded play are skipped. Then `tools/ally.sh update`, and read the newest file in `~/homebrew/logs/gyro-for-ally` on the Ally.
2. The camera: `~/homebrew/plugins/gyro-for-ally/bin/gyro-for-ally camera 203160` on the Ally shows its angles live and changes nothing. How it feels can only be judged by the owner, holding the Ally.

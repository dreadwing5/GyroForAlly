# How it works

```
Ally ── gyro ──> service ── virtual mouse ──> game (camera)
  └── buttons and sticks ──> Steam Input ───> game
```

Steam gives the game a normal Xbox pad, and that has no gyro. So the gyro takes its own way around, as a mouse.

**Service** (`service/`, C#). Reads the Ally's motion, which InputPlumber reports in the format of a Steam Deck. It works out the aiming ([the maths](maths.md)) and moves the mouse. It asks gamescope which game is in front, so it works in Gaming Mode only. Games without settings are left alone; for those it offers the motion over DSU on `127.0.0.1:26760`.

**Plugin** (`panel/`). The menu, plus a small `main.py` that keeps the service running. The service stops when its stdin closes, because Decky leaves a plugin's programs behind when it crashes. `tools/build.sh` packs everything into one ZIP.

**Settings.** One file per game in `~/.config/gyro-for-ally/games`, named after the game's number in Steam. The menu changes them through `gyro-for-ally settings`, which checks the whole file before saving, and the service picks up the change within half a second. They stay when the plugin is removed. A game with a file in `games/` starts from that.

**Choosing buttons** (`panel/src/Chooser.tsx`). It is a page, because Steam puts dialogs behind a running game. The Ally gets `ally.svg`, other devices `controller.svg`. Each part of a drawing has the button's name from the settings file as its id. The button signs are loaded from Steam while it runs.

**Testing.** `gyro-for-ally fake --yaw 20` takes the service's place and pretends to turn the device. The plugin starts the service again within two seconds. `tools/remote/` starts the game, takes screenshots and keeps a save for testing.

The plugin is in `~/homebrew/plugins/gyro-for-ally` on the Ally, and its log in `~/homebrew/logs/gyro-for-ally`. When something breaks, look in the [problem log](problems.md).

## Tomb Raider's camera

With `Camera=Game` under `[Output]`, the service turns the camera inside the game (`service/GyroForAlly/Cameras`). There is no mouse, so no cursor in menus and no change to keyboard button pictures. Linux lets a program read and write another one of the same user.

- The first turn puts about 500 bytes of our own code into unused room behind the game's code, and has the game run it each time it updates a camera (function 4 of the camera's class). It adds what the hands turned since that camera's last update, so each picture gets exactly its share. Nothing is left when the game ends.
- The service only writes running totals, and the code remembers for each camera which total it had. A camera without an update for 0.1 s starts from the total of now, so movement in a menu or while loading is dropped.
- If that room is not empty, or the game's version differs, nothing is changed and the log says so.
- The camera classes are found by their names, and the pointer to the camera manager by the code that uses it. In the Steam version these are `00D8AD68` (`ExplorationCameraController`, while Lara walks), `00D8AFF8` (`AimCameraController`) and `012D5A10`.
- A camera has the yaw at `+D38` and the pitch at `+D50` while Lara walks, and at `+7F8` and `+810` when she aims. Both are in radians. The yaw gets smaller to the right, the pitch larger down.
- The manager has up to 150 owners from `+BC20`, each `CF0` long, and their number at `+850C4`. An owner has five lists from `+BD0`, each `10` long: the number of entries, then at `+8` where they are. An entry is `1C0` long, with the camera at `+1C`. Only `gyro-for-ally camera 203160` needs this, to show the angles live.

A mouse in this game, ours or Steam's, works only while Lara aims. The game notes at `00F022D0` whether it is played with mouse and keyboard. While she walks, the camera takes the mouse only if that note is 1. A mouse that moves more than 30 counts at once sets it, and then the button pictures change.

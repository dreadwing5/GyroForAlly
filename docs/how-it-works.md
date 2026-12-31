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

With `Camera=Game` under `[Output]`, the service turns the camera in the game's memory (`service/GyroForAlly/Cameras`). Linux lets a program read and write another one of the same user.

- The fixed pointer to the camera manager is found by the code that uses it, the camera classes by their names. In the Steam version these are `012D5A10`, `00D8AD68` (`ExplorationCameraController`) and `00D8AFF8` (`AimCameraController`).
- The manager has up to 150 owners from `+BC20`, each `CF0` long, and their number at `+850C4`. An owner has five lists from `+BD0`, each `10` long: the number of entries, then at `+8` where they are. An entry is `1C0` long, with the camera at `+1C`.
- A camera has the yaw at `+D38` and the pitch at `+D50` when it follows Lara, and at `+7F8` and `+810` when she aims. Both are in radians. The yaw gets smaller to the right, the pitch larger down.
- `gyro-for-ally camera 203160` shows them live.

### Tomb Raider and the mouse

The game notes at `00F022D0` whether it is played with mouse and keyboard. While Lara aims, the camera takes the mouse in any case. While she walks, it adds the mouse to the stick only if that note is 1, and with a controller it is 0. `gyro-for-ally mouse 203160 on` changes one byte at each of three places in memory (`service/GyroForAlly/Cameras/TombRaiderMouse.cs`):

| Address | Byte | Then |
|---|---|---|
| `00919A2C` | `2C` to `00` | walking takes the mouse left and right |
| `00919108` | `2C` to `00` | walking takes the mouse up and down |
| `0054AABA` | `75` to `EB` | a fast mouse (more than 30 counts at once) or a click no longer changes the button pictures to keys |

`off` puts them back, and so does the end of the game.

# How it works

```
Ally ── gyro ──> service ── how far to turn ──> the game's camera
  └── buttons and sticks ──> Steam Input ─────> game
```

Steam gives the game a normal Xbox pad, and that has no gyro. So the gyro takes its own way, straight to the camera.

**Service** (`service/`, C#). Reads the Ally's motion, which InputPlumber reports in the format of a Steam Deck, works out the turn ([the maths](maths.md)) and gives it to the camera of the game. It asks gamescope which game is in front, so it works in Gaming Mode only. It leaves every game alone that it does not know (`GameCamera.Games`).

**Plugin** (`panel/`). The menu, plus a small `main.py` that keeps the service running. The service stops when its stdin closes, because Decky leaves a plugin's programs behind when it crashes. `tools/build.sh` packs everything into one ZIP.

**Crosshair** (`panel/src/Crosshair.tsx`). The service sees which cameras the game updates: the one that follows Lara, the one that aims, or none in a menu. It writes one line to stdout when the crosshair has to change, `main.py` passes it on, and the panel draws it over the game the way Steam draws its notifications.

**Settings.** One file per game in `~/.config/gyro-for-ally/games`, named after the game's number in Steam. The menu changes them through `gyro-for-ally settings`, which checks the whole file before saving, and the service picks up the change within half a second. They stay when the plugin is removed. A game with a file in `games/` starts from that.

**Choosing buttons** (`panel/src/Chooser.tsx`). It is a page, because Steam puts dialogs behind a running game. The Ally gets `ally.svg`, other devices `controller.svg`. Each part of a drawing has the button's name from the settings file as its id. The button signs are loaded from Steam while it runs.

**Testing.** The tests build a small 32-bit program that has cameras like the game (`TinyGame`), and turn them with a made-up Deck. `tools/remote/` starts the game, takes screenshots and keeps a save for testing.

The plugin is in `~/homebrew/plugins/gyro-for-ally` on the Ally, and its log in `~/homebrew/logs/gyro-for-ally`. When something breaks, look in the [problem log](problems.md).

## Tomb Raider's camera

`service/GyroForAlly/Cameras`. Linux lets a program read and write another one of the same user.

- The first turn puts about 700 bytes of our own code into unused room behind the game's code, and has the game run it each time it updates a camera (function 4 of the camera's class). It adds what the hands turned since that camera's last update, so each picture gets exactly its share. Nothing is left when the game ends.
- The service only writes running totals, and the code remembers for each camera which total it had. A camera without an update for 0.1 s starts from the total of now, so movement in a menu or while loading is dropped.
- If that room is not empty, or the game's version differs, nothing is changed and the log says so.
- The camera classes are found by their names, and the pointer to the camera manager by the code that uses it. In the Steam version these are `00D8AD68` (`ExplorationCameraController`, while Lara walks), `00D8AFF8` (`AimCameraController`) and `012D5A10`.
- A camera has the yaw at `+D38` and the pitch at `+D50` while Lara walks, and at `+7F8` and `+810` when she aims. Both are in radians. The yaw gets smaller to the right, the pitch larger down.
- A camera's place is at `+970` while Lara walks. When she aims it starts at `+160` and is at `+2A0` from then on. Three floats in centimetres, with up as the third. Forward is (sin yaw, -cos yaw).
- The game has two cameras and lets the picture go over from one to the other in about 0.3 s. A new one starts out looking the way the last one did. Both circle around Lara and look past her on the right: the walking one 18 cm beside her from 160 cm behind, the aiming one 53 cm beside her from 100 cm behind. Lara's place is the first thing in her entry in the table of all things.
- So what was in the middle of the screen while she walked is 35 cm beside the aim: 7° at 3 m from Lara, 1° at 20 m. We turn the aiming camera so that both look at the same target, and the walking camera when she stops aiming, or the view would creep to the left with every aim. The service prepares the turn all the time, and our code gives it to a camera that starts, with its second update. The game's own change of cameras makes it smooth.
- For that we have to know how far the target is:
  - The game has a function that follows a line until it hits something (`005EAE80`). Its weapons use it, and its cameras do during the same update, so our code may call it there. We find it through the class `AGPhysicsLineProbeNode`.
  - The service writes a line and a number. Our code in the camera calls the function and writes the same number when the answer is there. Lara herself does not stop the line: a camera has her number at `+1C8` in the table of all things, `021249E0`, where each is `D0` long.
  - When another version of the game has this elsewhere, Lara aims as without us.
- How high a camera is above Lara differs by 15 cm or so from place to place. We take what it was the last time.
- How much a camera sees from top to bottom, in radians: `+558` while Lara walks (55° to 65°), `+588` when she aims (33° to 35°). Zoom Scaling uses the second.
- The manager has up to 150 owners from `+BC20`, each `CF0` long, and their number at `+850C4`. An owner has five lists from `+BD0`, each `10` long: the number of entries, then at `+8` where they are. An entry is `1C0` long, with the camera at `+1C`. Only `gyro-for-ally camera 203160` needs this, to show the angles live.

What a mouse does in this game, for example from Steam's gyro: the game notes at `00F022D0` whether it is played with mouse and keyboard. While Lara walks, the camera takes the mouse only if that note is 1; while she aims, always. A mouse that moves more than 30 counts at once sets it, and then the button pictures change.

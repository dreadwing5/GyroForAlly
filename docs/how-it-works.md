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

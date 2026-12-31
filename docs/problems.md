# Problem log

Every problem met so far: what it looked like, why, and what helped. Newest first in each part. Measured or seen unless it says otherwise. Add to it when something is learned the hard way.

## If the gyro stops

1. `tools/remote/game.sh status`: is the service active?
2. `journalctl --user -u gyro-for-ally -n 20`: is a controller found and in use?
3. Is there a line `game <number>` for the game in front? If not, its file in `~/.config/gyro-for-ally/games` is missing, or it is not Gaming Mode.
4. Which controller does the Ally pretend to be? `grep gamepad_profile_target ~/.local/share/opengamepadui/settings.cfg` should say `deck-uhid`. If it was changed while the game ran, close the game and start it again.
5. Is the trigger really held? In Tomb Raider the camera takes the mouse only while Lara aims.
6. Is anything else in the game that hooks the mouse? See "Our gyro sends movement, the camera stands still".

## The controller type on the Ally

The Ally has one set of controls. InputPlumber reads them and makes a virtual controller, and OpenGamepadUI, the overlay, chooses which kind.

| | Steam Deck (`deck-uhid`) | DualSense Edge (`ds5-edge`) |
|---|---|---|
| Id | `28DE:12FD`, not a real Deck's `28DE:1205` | `054C:0DF2`, as Sony's |
| Read by | Steam and this project | also SDL, the kernel and some games themselves |
| Icons | A B X Y | PlayStation |
| Reports | 125 a second, so about a third of the sensor's 200 readings is skipped | about 250 a second in one measurement, 200 in another |
| Use it | **always** | not with Tomb Raider |

### Dead buttons, and the camera looks up by itself

- **Seen:** Tomb Raider, 2026-12-31, twice, after the type was changed from Steam Deck to DualSense Edge while the game ran. No button did anything and the camera stuck at the sky.
- **Cause:** the game opens the DualSense itself (Sony's id, `EnableHidraw` in the prefix lets it) and gets Steam's Xbox pad as well. It looks as if it misreads the reports of the Edge, which is newer than the game; that part is a guess.
- **Fix:** close the game, choose Steam Deck, start it again. Nothing helps while it runs. Everything after the last checkpoint is lost.
- **Avoid:** change the type only while no game runs.

### The game closes in its first seconds

- **Cause:** the type changed while Tomb Raider was starting. OpenGamepadUI sets its own choice about 2 s after a game starts and again when it closes, so a change made only through InputPlumber is undone at the worst moment.
- **Fix:** change it in the overlay's menu. From a script: `gamepad_profile_target` in `~/.local/share/opengamepadui/settings.cfg`, then restart the Ally, because the file is read only when the overlay starts. The overlay is the main program of the session, so it cannot be restarted alone.

### The trigger does nothing on the DualSense Edge

- **Seen:** the gyro was read, the left trigger was held, no movement was sent.
- **Cause:** InputPlumber's Edge says only how far a trigger is pulled (`ABS_Z`, `ABS_RZ`) and never sends the button (`BTN_TL2`). The service listened for the button.
- **Fix:** it reads the axes of Sony's controllers (`KeyEvents`, `TriggerTests`).

### "Down" is lost when the Ally is tipped

- **Seen:** nothing obvious. Found by a recording: after a tilt, gravity worked out from the gyro was 69° away from the measured one.
- **Cause:** InputPlumber 0.86 turns the Y axis of both sensors round in its Deck reports ([b3599bd](https://github.com/ShadowBlip/InputPlumber/commit/b3599bd0232681dadd83a29f7adfb67a40ca3100)). That makes a left-handed system, in which every turn of gravity goes the wrong way.
- **Fix:** `DeckController.Corrected` turns it back; 2.4° remain. Versions 0.82 to 0.85 have the new units and the old axis, and cannot be told from 0.86.

### The same setting is suddenly 37 % faster

- **Cause:** before 0.82 InputPlumber sent 12 counts for a degree per second instead of 16.384, and gravity in whole m/s² instead of 1/16384 g. Everything tuned before 2026-12-31 was in degrees that were 27 % too small.
- **Fix:** the service recognises the old units by the length of gravity. The owner's old 4.8 is 3.52 in true degrees.

### Programs that use SDL get no motion from the Ally

- **Cause:** InputPlumber 0.81.0 ([#715](https://github.com/ShadowBlip/InputPlumber/issues/715), fixed in 0.82.0): the clock of its DualSense hardly moves and its Deck's gravity is about 1600 times too small. Its `deck` target (`28DE:1205`) confirms 0 bytes for a feature report, so SDL refuses it; 0.86.1 still does. SDL does not know `28DE:12FD` at all.
- **Fix:** update Bazzite. This project reads the reports itself and does not need SDL.

### InputPlumber's `SendEvent`

Do not use it to press buttons. In 0.81.0 it panics ("Cannot block the current thread from within a runtime") and the call times out. The controls survived it.

## The camera

### Our gyro sends movement, the camera stands still

- **Seen:** 2026-12-31, with another gyro mod loaded in the game and paused.
- **Cause:** that mod threw away every mouse movement while the controls went through Steam Input: 399 of ours in 10 s.
- **Fix:** no other gyro mod in the game. To see whether movement is sent, watch `syscw` in `/proc/<pid of the service>/io` while aiming: it must rise.

### The gyro does not look around, only aims

- **Cause:** with a controller in use Tomb Raider takes mouse movement only while Lara really aims, from any mouse. Another gyro button, or always on, does not change that.
- **Fix:** none from outside the game. Other games must be tried one by one.

### Slow aiming feels late or sticky

- **Cause:** below 8.2°/s movement is smoothed over 0.125 s, and below 4.1°/s it is made smaller.
- **Fix:** `SmoothingTime=0`, on trial since 2026-12-31. Then 0.04 if it shakes. The controller type is worth about 2 ms, a frame at 60 fps 17 ms.

### A fake turn does not move the camera

`gyro-for-ally fake` holds the trigger for the service only. The real left trigger must be held during the turn, about 4 s for each.

## Motion

- **The sensor is taken for a controller at rest** when a turn is perfectly even, and the automatic calibration cancels it. Fake turns ease in and out and carry a little noise.
- **An axis that stands still is taken for zero:** the kernel tells only what changes. Ask for the values once when opening a sensor.
- **Drift differs between controllers:** calibration is kept for each, by its id.

## 8BitDo Ultimate 2 (branch `feature/8bitdo`)

- **No motion through the 2.4G dongle.** It needs Bluetooth and Switch mode.
- **Motion stops when Steam and the kernel both talk to it:** it falls into its basic report mode (0x3F). The service notices after 1 s and switches the sensor on again.
- **It loses its buttons** if `057E:2009` is in Wine's `EnableHidraw`. Keep it out.

## Wine and Proton

- **The game sees no controller at all:** `EnableHidraw` was written as `str(7):"A\0054C..."`. `\005` is read as an octal escape, the value is garbled and winebus hangs. Write `hex(7)`, or three digits: `"054C:0DF2\000054C:0CE6\0"`.
- Never edit the prefix registry while the game or Steam runs.

## Steam

- **Launch options or Steam Input do not stay:** Steam writes `localconfig.vdf` anew when it starts. Change them in Steam.
- **A save put into a new slot by hand is not in the game's list:** Steam keeps its own list (`remotecache.vdf`). The game must save to that slot once itself; then the file can be replaced while the game is closed (`tools/remote/savepoint.sh`).
- Tomb Raider seems to listen only to XInput player 1. Not confirmed.

## Decky

- **The whole Decky tab is gone after a Steam update,** which looks like a broken plugin: Decky does not support that Steam yet. 3.3.1 did not support the Steam of December 2026, 4.0.0 does. Check the version before looking at plugins.
- **SteamGridDB and CSS Loader** must be new as well (1.9.0 and 2.1.3). A Steam Deck owner reported a freeze that began with an error of an old SteamGridDB.
- **Web Browser 1.4.3** does not start with either version (`No module named 'injector'`).

- **A dialog of a plugin opens behind the running game:** it takes the buttons, but nobody sees it. `showModal` puts it into Steam's main window, which is behind the game. A page (`routerHook.addRoute` and `Navigation.Navigate`) comes in front, and B goes back to the game.
- **B must be pressed several times to leave the page:** every `Navigate` to it adds it to the history again. When the page is already on the screen, change it in place.
- **The plugin still shows its old code after a reload:** a panel that is open keeps it. Go back to Decky's list and open it again.

## Working from the PC

- **A changed file does not arrive:** `rsync -t` skips a file of the same size and the same second. Use `-c` for `panel/dist/index.js`.
- **One of the whole-way tests fails now and then:** two test runs at the same time take each other's virtual mouse. Run them one after the other.

- **"No route to host":** the Ally's Wi-Fi dozes. Ping until it answers; if it never does, wake its screen.
- **Steam does not start over SSH:** there is no desktop environment. Use `systemd-run --user`.
- **A recording stopped after 6 s:** `gyro-for-ally` ends when the SSH connection closes, also with `nohup`, because it handles that signal itself. Use `systemd-run --user --unit=... gyro-for-ally record <file>`.
- **The wrong game is in front:** take a screenshot before a test.

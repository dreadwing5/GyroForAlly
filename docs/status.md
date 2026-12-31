# Status

Last checked on 2026-12-31, over SSH from the PC. Update this file when something changes.

## Works

- **Gyro in the game** with the 8BitDo Ultimate 2 and with the Ally's own controls. The owner on the first: "now it works amazing".
- **Hold to aim:** the gyro moves the camera only while the left trigger is held.
- **Switching controllers:** the one that last had a button pressed is used, each with its own calibration.
- **Motion service in C#**, on the Ally since 2026-12-31. Side by side with the Python one it replaced, 5902 of 5902 live readings from the Ally were the same.
- **Test helpers:** `game.sh start`, `status` and `log`, `shot.sh` on the desktop and in Gaming Mode, and `linux-gyro fake`.

- **The whole way, in the game:** with the owner holding the left trigger, fake turns moved the camera, in Gaming Mode on 2026-12-31.

## The tests

`dotnet test LinuxGyro.Tests` in `service/`, 56 tests, 7 s, all passed on 2026-12-31:

- **Like the first version:** the same motion through the C++ of the old mod and through the service gives the same camera speed and the same mouse movement, for made-up motion and for all 362,000 readings of the owner's play. One difference is meant: when a sensor sends only zeros, the mod goes on turning and the service does not.
- **Aiming:** a turn of 30° moves the mouse as far as it should, leaned back by 0, 30, 64, 90 and -20°. A steady hand stays still for a minute, with a sensor that has a bias of 0.9°/s.
- **Settings and buttons:** every mode, several buttons, the owner's own file, mistakes in a file, changes while a game runs.
- **The whole way:** a virtual motion sensor in, a virtual mouse out, through the kernel. The delay was about 0.05 to 0.08 ms in the middle, on the PC.
- **One at a time:** nobody else gets the motion while the service aims.

On the Ally, next to the running service and with aiming off, the new one saw Tomb Raider in front and took 1.1% of one core (the running one 1.7%).

## Not tested

- The C# service with a real 8BitDo: its buttons, and switching its motion sensor on again. Checked so far against recorded output of the Python one, and with a virtual sensor.
- `game.sh stop`.

## What the owner's play says

Recorded on 2026-12-31 in Tomb Raider at sensitivity 5.8, 4.8 minutes, 26 aims, 54 s of aiming, 54 shots. The owner's word: "too fast". The files are in `recordings/`, each with the settings of that session. The owner asked to have them on GitHub. They hold only buttons, sticks, triggers and motion. `LinuxGyro.Tests/Golden/make.sh` makes the mod's answers to them, which are not in git.

- 57 of 91 sideways aiming moves were followed by a move back, by half the way (median 54%). Up and down 66 of 120. Some of that is going to the next target, but it fits "too fast".
- Taken at face value this asks for about two thirds of 5.8, near 4.
- **Then at 4.0**, 4.6 minutes, 27 aims, 113 s of aiming, 118 shots: 26 of 57 sideways moves were turned back (46% instead of 63%), but the right stick helped in 17 of 28 aims instead of 6 of 26, which fits "too slow". Up and down went the other way, 164 of 245, perhaps because of recoil: twice as many shots. The Ally was leaned back 29° this time, and the fights were not the same, so this is a hint and no proof.
- **The owner chose 4.8**, set on 2026-12-31. The same speed is 3.52 in true degrees, which is what `games/203160.ini` says since the Ally's units are corrected. Sensitivity and AccelSensitivity change together, or acceleration goes on.
- The Ally is held leaned back by 64° in one session and 29° in the other, so turning is split over two sensor axes. Tests must cover that, not only an upright controller.
- Half of the aiming time the hands turn slower than about 7°/s, where tightening (3) and smoothing (6) act. Pulling the right trigger moves the aim by about 0.7° of hand turn.
- The right stick helps in 6 of 26 aims, 6% of the time.
- The sensors at rest: noise 0.03 to 0.05°/s, bias about 0.01°/s.

## Next

The owner wants the gyro in other first and third person shooters, and a test suite for it. The service can now aim by itself, with a file for each game in `~/.config/linux-gyro/games`, and no mod in the game. It is **on the Ally since 2026-12-31 and switched on for Tomb Raider**; the mod's log confirms that it gets no motion any more. Asked whether it feels the same, better or worse than the mod, the owner said "good".

1. **Compare with Gyro4All in Tomb Raider.** Tried on 2026-12-31 after the Ally got Bazzite 45.20261228 with InputPlumber 0.86.1; the owner on Gyro4All: "okay this is good". Ours first did nothing there, because the trigger was not seen (fixed). After trying ours as well, without smoothing, the owner chose on the same day: "Lets use gyro4all", for Tomb Raider. No scores were given. `tools/remote/compare.sh ours | gyro4all | status` switches while the game runs, `tools/remote/gyro4all.sh on | off` sets it up with the game closed.
2. **Compare in other games, without starting from scratch.** Left 4 Dead 2 and Portal 2 can start any map offline from the console, Borderlands 2 and Tomb Raider need a copy of a save at a good spot. Five tasks for each gyro: turn to a target behind, hold on something small, follow something, switch between three targets, stick and gyro together. The owner scores each without knowing which gyro is on.
   **Tomb Raider's place is kept** since 2026-12-31: `tools/remote/savepoint.sh` on the Ally copies it into save slot 3 with the game closed, and the owner's progress stays in slot 1. The game saves over slot 3 while testing, so put it back before each test. Steam does not register a file that was put there by hand (not in `remotecache.vdf`), so the game must first save to slot 3 itself once. `lastcamp.dat` is shared by all slots. The saves are not in git.
3. **Calibrate.** `MouseCountsPerDegree` in Tomb Raider is still the first guess of 10; from two steps of `tools/remote/circle.sh` it should be about 19. A whole circle gives the exact number. Then change both numbers so that the speed stays the same.
4. **For each new game:** does it take mouse movement while a pad is in use, does the picture flicker between pad and keyboard hints, how many counts make a degree. Offline only, because of anti-cheat. The owner does not like the feel of Steam's own gyro.
5. **Smoothing:** off in Tomb Raider on the Ally since 2026-12-31 (`SmoothingTime=0`), as a trial, because it delays slow movements by up to 0.125 s. The owner's word on it is open; `games/203160.ini` still has it on.
6. **A clip at the top of the README.** The owner will film it later with a phone: hands, Ally and screen in one shot, 10 to 15 s. Show it to the owner before it goes on GitHub.

A mouse from outside the game works in Tomb Raider (2026-12-31, owner aiming, Gaming Mode): `mouse 300 0 0.4` of `linux-gyro drive` turned the camera, and the same way back brought it to the very same picture.

Another way is a camera hook inside the game, as Gyro4All does it. It would also let the gyro look around without aiming, which the mouse cannot do in this game, but it would have to be made for every game.

## How it came about

Made on the Ally on 2026-11-24 in one Claude session (15:58 to 18:01). Claude Code has since deleted that transcript, so this was put together from the owner's prompts, the notes, the code and the logs. The first prompt, a pasted plan of about 165 lines, is lost too.

| Time | What the owner said | What came of it |
|---|---|---|
| 15:58 | the pasted plan | the mod, loaded as an ASI |
| 16:11 | "I have turned it on bluetooth mode for motion control support" | 8BitDo over Bluetooth in Switch mode |
| 16:17 | "how about you can use my rog ally controller" | the Ally as a DualSense Edge through InputPlumber, dropped later |
| 16:21 | "are we using the fortnite gyro?" | the maths follows Jibb Smart's GyroWiki |
| 16:37 | "why would the 8bit controller won't work it also has gyro" | the Linux motion service |
| 16:52 | "Gyro should be activated with button press like the rt button and not always on" | `Mode=WhileHeld` |
| 17:05 | "make the lt button as gyro activation please" | `Button=lefttrigger` |
| 17:08 | "the camera is moving the wrong direction" | direction fixed |
| 17:17 | "my rog ally controller is not working" (in the game) | both go through Steam Input |
| 17:23 | "how to make the rog ally gyro works?" | the service also reads InputPlumber's Deck reports |
| 17:32 | "how can i make all of this configurable though steam menu" | the Decky panel |
| 17:48 | Decky missing from Quick Access | Decky Loader v3.3.1 |
| 17:55 | "There is not option for turning off gyro" | the on/off switch |
| 17:56 | "can we use the steam like ui for setting up the gyro button", "l4 and r4" | Steam's button names, set by pressing |
| 17:59 | "why can't we make the plugin generic" | open |

The settings file was last changed on 2026-11-25. On 2026-12-31 the remote helpers were added, the project moved to the PC, and the motion service was rewritten in C#. The Python version is in the first commit, the mod and the panel in 6485b48.

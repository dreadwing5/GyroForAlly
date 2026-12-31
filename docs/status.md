# Status

Last checked on 2026-12-31, over SSH from the PC. Update this file when something changes.

## Works

- **Gyro in the game** with the 8BitDo Ultimate 2 and with the Ally's own controls. The owner on the first: "now it works amazing".
- **Hold to aim:** the gyro moves the camera only while the left trigger is held.
- **Switching controllers:** the one that last had a button pressed is used, each with its own calibration.
- **Steam panel** installed in Decky, same as in this repo but for a comment. Decky Loader is at v3.3.1.
- **Motion service in C#**, on the Ally since 2026-12-31. Side by side with the Python one it replaced, 5902 of 5902 live readings from the Ally were the same.
- **Test helpers:** `game.sh start`, `status` and `log`, `shot.sh` on the desktop and in Gaming Mode, and `linux-gyro fake`. The mod read a fake 20° turn in 2 s as 116.1°/s, where 116 was expected (peak 20°/s × sensitivity 5.8).

The mod in the game folder is the build of 2026-11-24 17:57. Building this repo again gives the same file apart from 8 bytes, probably the time stamp and checksum, and exactly the same panel. Since then only a comment in the settings file it writes has changed.

- **The whole way, in the game:** with the owner holding the left trigger, fake turns moved the camera, in Gaming Mode on 2026-12-31.

## Not tested

- The C# service with a real 8BitDo: its buttons, and switching its motion sensor on again. Checked so far against recorded output of the Python one, and with a virtual sensor.
- `game.sh stop`.
- The panel as last installed (on/off switch, L4/R4 names, set by pressing a button): no reply about it is on record.

## What the owner's play says

Recorded on 2026-12-31 in Tomb Raider at sensitivity 5.8, 4.8 minutes, 26 aims, 54 s of aiming, 54 shots. The owner's word: "too fast". The file is in `recordings/`, which stays off GitHub: the owner was told that recordings stay on their own computers.

- 57 of 91 sideways aiming moves were followed by a move back, by half the way (median 54%). Up and down 66 of 120. Some of that is going to the next target, but it fits "too fast".
- Taken at face value this asks for about two thirds of 5.8, near 4.
- **Then at 4.0**, 4.6 minutes, 27 aims, 113 s of aiming, 118 shots: 26 of 57 sideways moves were turned back (46% instead of 63%), but the right stick helped in 17 of 28 aims instead of 6 of 26, which fits "too slow". Up and down went the other way, 164 of 245, perhaps because of recoil: twice as many shots. The Ally was leaned back 29° this time, and the fights were not the same, so this is a hint and no proof.
- **The owner chose 4.8**, set on 2026-12-31. Sensitivity and AccelSensitivity change together, or acceleration goes on.
- The Ally is held leaned back by 64° in one session and 29° in the other, so turning is split over two sensor axes. Tests must cover that, not only an upright controller.
- Half of the aiming time the hands turn slower than about 7°/s, where tightening (3) and smoothing (6) act. Pulling the right trigger moves the aim by about 0.7° of hand turn.
- The right stick helps in 6 of 26 aims, 6% of the time.
- The sensors at rest: noise 0.03 to 0.05°/s, bias about 0.01°/s.

## Next

The owner wants the gyro in other first and third person shooters, and a test suite for it:

- **Maths, no hardware:** direction, 1:1 scale, no drift, a steady aim, nothing lost in slow turns, at any tilt. Replay `recordings/` as well.
- **Whole chain, no game:** a virtual controller in, mouse movement out, and how long it takes.
- **In each game:** the camera turns the right way and as far as it should, and stops when the trigger is released. Offline only, because of anti-cheat. First Portal 2, Borderlands 2 and Left 4 Dead 2, which are installed.
- **Feel:** a short list for the owner, with a recording next to it.

**A mouse from outside the game works** (2026-12-31, owner aiming, Gaming Mode): `mouse 300 0 0.4` of `linux-gyro drive` turned the camera, and the same way back brought it to the very same picture. The mod and the virtual mouse have the same scale. So one Linux program with a profile for each game can do it, without a mod in the game. While it runs, the mod's own output must be off, or every turn counts twice. Compare with Steam Input's own gyro to mouse as well.

1. **Calibrate the output.** `MouseCountsPerDegree` is still the first guess of 10. From two steps of `tools/remote/circle.sh` it should be about 19 (17 to 22, because the game's field of view is not known). So at the setting of 4.8 the camera really turns about 2.5 times as far as the hands. A whole circle gives the exact number; the test needs the trigger held for about 25 s after it starts. Then change both numbers so that it feels the same, and ask before saving them.
2. **Decide about other games.** The owner asked "why can't we make the plugin generic so that it will work with other games?". The answer is lost. The motion service, the gyro maths and the panel hardly depend on the game; the loader's DLL name, the output scale, the app id and the names do.
3. **Camera hook** (`InstallCameraHook` in `src/main.cpp`, an empty TODO): turn the camera directly instead of moving the mouse. Find the camera yaw with PINCE, confirm it in Ghidra, hook it with MinHook. It would also let the gyro look around without aiming, which the mouse way cannot do.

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

The settings file was last changed on 2026-11-25. On 2026-12-31 the remote helpers were added, the project moved to the PC, and the motion service was rewritten in C#. The Python version is in the first commit.

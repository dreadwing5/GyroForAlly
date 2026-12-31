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

## The tests

`dotnet test LinuxGyro.Tests` in `service/`, 45 tests, 7 s, all passed on 2026-12-31:

- **Like the mod:** the same motion through the mod's own C++ and through the service gives the same camera speed and the same mouse movement, for made-up motion and for all 362,000 readings of the owner's play. One difference is meant: when a sensor sends only zeros, the mod goes on turning and the service does not.
- **Aiming:** a turn of 30° moves the mouse as far as it should, leaned back by 0, 30, 64, 90 and -20°. A steady hand stays still for a minute, with a sensor that has a bias of 0.9°/s.
- **Settings and buttons:** every mode, several buttons, the owner's own file, mistakes in a file, changes while a game runs.
- **The whole way:** a virtual motion sensor in, a virtual mouse out, through the kernel. The delay was about 0.05 to 0.08 ms in the middle, on the PC.
- **One at a time:** the mod gets no motion while the service aims.

On the Ally, next to the running service and with aiming off, the new one saw Tomb Raider in front and took 1.1% of one core (the running one 1.7%).

## Not tested

- The C# service with a real 8BitDo: its buttons, and switching its motion sensor on again. Checked so far against recorded output of the Python one, and with a virtual sensor.
- `game.sh stop`.
- The panel as last installed (on/off switch, L4/R4 names, set by pressing a button): no reply about it is on record.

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

1. **Try it in Tomb Raider.** It should feel the same as the mod. Deleting `~/.config/linux-gyro/games/203160.ini` on the Ally brings the mod back at once. Installing with `tools/ally.sh service` pauses the gyro for a moment, so only when the owner says so.
2. **Calibrate.** `MouseCountsPerDegree` is still the first guess of 10. From two steps of `tools/remote/circle.sh` it should be about 19 (17 to 22, because the game's field of view is not known). So at the setting of 4.8 the camera really turns about 2.5 times as far as the hands. A whole circle gives the exact number; the test needs the trigger held for about 25 s after it starts. Then change both numbers so that it feels the same, and ask before saving them.
3. **Portal 2, Left 4 Dead 2, Borderlands 2**, which are installed. Offline only, because of anti-cheat. For each: does the game take mouse movement while a pad is in use, does the picture on screen flicker between pad and keyboard hints, how many counts make a degree. The owner does not like the feel of Steam's own gyro, so it is no way out. In Tomb Raider they had it on mouse, and it "felt off because of the mixed input issue": mouse and pad at the same time. Ours mixes them as well, but only while the trigger is held. Ask in every game whether it shows, first of all in Portal 2, where the gyro is always on.
   **First, a comparison:** the owner wants to try Gyro4All before settling on ours. It supports Tomb Raider (2013) and turns the game's camera itself. Tried on 2026-12-31: it loads and finds the camera, but no gyro reaches it, because of the Ally's InputPlumber 0.81.0 (see "Traps" in `how-it-works.md`). So its feel is not judged yet. It needs a Bazzite with InputPlumber 0.82.0 or later; 45.20261228 has 0.86.1. `tools/remote/gyro4all.sh on <folder>`, `play` and `off` do the switching (`PAD=ds5-edge` for the DualSense). Launch options: `PROTON_ENABLE_HIDRAW=1 SDL_GAMECONTROLLER_IGNORE_DEVICES= %command%` in front of the usual ones. JoyShockMapper was dropped by the owner.
4. **The panel** only knows the mod's file. It needs a game to choose and the new folder.
5. **Feel:** a short list for the owner, with a recording next to it.
6. **A clip at the top of the README.** The owner will film it later with a phone: hands, Ally and screen in one shot, 10 to 15 s, a slow sweep, a quick turn and a precise shot. Trim it, make it play by itself, and show it to the owner before it goes on GitHub.

A mouse from outside the game works in Tomb Raider (2026-12-31, owner aiming, Gaming Mode): `mouse 300 0 0.4` of `linux-gyro drive` turned the camera, and the same way back brought it to the very same picture.

An older idea is a camera hook (`InstallCameraHook` in `src/main.cpp`, an empty TODO). It would also let the gyro look around without aiming, which the mouse cannot do in this game, but it would have to be made for every game.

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

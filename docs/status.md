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

## Not tested

- The C# service with a real 8BitDo: its buttons, and switching its motion sensor on again. Checked so far against recorded output of the Python one, and with a virtual sensor.
- The camera moving from a fake turn. On the first try the game was behind the browser, and the mod only acts when the game is in front.
- `game.sh stop`.
- The panel as last installed (on/off switch, L4/R4 names, set by pressing a button): no reply about it is on record.

## Next

1. **Finish the camera test.** The owner opens the game in front, with Lara standing still in an open area. Then on the Ally: `shot.sh`, `linux-gyro fake --yaw 20`, `shot.sh`, and compare.
2. **Calibrate the output.** `MouseCountsPerDegree` is still the first guess of 10, and the owner's sensitivity is 5.8 while the panel's slider ends at 6. Find the number at which sensitivity 1.0 turns the camera 1:1, then scale the sensitivity down so that it feels the same.
3. **Decide about other games.** The owner asked "why can't we make the plugin generic so that it will work with other games?". The answer is lost. The motion service, the gyro maths and the panel hardly depend on the game; the loader's DLL name, the output scale, the app id and the names do.
4. **Camera hook** (`InstallCameraHook` in `src/main.cpp`, an empty TODO): turn the camera directly instead of moving the mouse. Find the camera yaw with PINCE, confirm it in Ghidra, hook it with MinHook. Only worth it if the mouse way falls short.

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

# Linux Gyro

Gyro aiming for Tomb Raider (2013) on Linux, made on a ROG Ally with Bazzite. Hold the left trigger and turn the device to aim.

- **Mod** (`src/`): a Windows DLL that runs inside the game, turns motion into camera movement and reads `TR2013Gyro.ini`.
- **Motion service** (`service/`): a small native C# program that reads the controller's gyro on Linux and sends it to the mod. For games with a file in `games/` it aims by itself, without a mod; that part is new and not tried in a game yet. It can also fake a turn for tests.
- **Steam panel** (`decky-plugin/`): a Decky plugin to change the gyro button and sensitivity from Quick Access.
- **Test helpers** (`tools/remote/`): start the game and take a screenshot.

It works with the Ally's own controls and with an 8BitDo Ultimate 2 over Bluetooth in Switch mode.

How it fits together is in [`docs/how-it-works.md`](docs/how-it-works.md), and what is next in [`docs/status.md`](docs/status.md).

## Set up

On the Ally, with the project in `~/development/TR2013Gyro`:

1. Create a Fedora container called `tr-dev` with `cmake ninja-build git-core mingw32-gcc-c++ mingw32-winpthreads-static nodejs22-npm`.
2. Configure once: `distrobox enter tr-dev -- cmake -S . -B build -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_TOOLCHAIN_FILE=$PWD/cmake/mingw32-toolchain.cmake`
3. `./deploy.sh` builds and copies the mod into the game folder.
4. In the game's Proton prefix, set the DLL override `version` to `native,builtin`.
5. On the PC, with the .NET 10 SDK and gcc: `tools/ally.sh service` builds the motion service and installs it on the Ally. Then run `tools/install-linux-helper.sh` on the Ally once, for the 8BitDo.
6. Optional panel: `distrobox enter tr-dev -- bash -c 'cd decky-plugin && npm ci && npm run build'`, then `decky-plugin/install.sh`.

## Uses

[GamepadMotionHelpers](https://github.com/JibbSmart/GamepadMotionHelpers), [SDL 3](https://github.com/libsdl-org/SDL), [MinHook](https://github.com/TsudaKageyu/minhook), [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) and [Decky Loader](https://github.com/SteamDeckHomebrew/decky-loader).

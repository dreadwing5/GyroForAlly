# Linux Gyro

Gyro aiming for shooters on Linux, made on a ROG Ally with Bazzite. Hold the left trigger and turn the device to aim. Tomb Raider (2013) is the first game.

- **Mod** (`src/`): the first version, a Windows DLL inside Tomb Raider that does the same. It rests while the service aims.
- **Motion service** (`service/`): a small native C# program that reads the controller's gyro on Linux. For each game with a file in `games/` it aims by moving a virtual mouse, without a mod. It can also fake a turn for tests.
- **Steam panel** (`decky-plugin/`): a Decky plugin to change the gyro button and sensitivity from Quick Access.
- **Test helpers** (`tools/remote/`): start the game and take a screenshot.

It is early: so far it is tried on one ROG Ally, in Gaming Mode, in Tomb Raider. Use it in single-player games only, because anti-cheat may take a virtual mouse for cheating.

It works with the Ally's own controls and with an 8BitDo Ultimate 2 over Bluetooth in Switch mode.

How it fits together is in [`docs/how-it-works.md`](docs/how-it-works.md), and what is next in [`docs/status.md`](docs/status.md).

## The maths

Fortnite's gyro aiming was built with Julian "Jibb" Smart, who also published how good gyro aiming works. Fortnite's own code is not public. This project follows his public articles and uses his library.

For every reading of the sensors, several hundred times a second:

**1. Take off the drift.** While the controller lies still, the gyro should say zero. What it says instead is the bias.

```math
\omega = \omega_{\mathrm{raw}} - \mathrm{bias}
```

**2. Find gravity.** The gyro turns the last known direction along, and the accelerometer slowly pulls it right.

```math
g \leftarrow \mathrm{rotate}(g,\ -\omega\,\Delta t) + \mathrm{correction}
```

**3. Player Space.** Left and right work the same whether the device is upright, leaned back or flat. Gravity decides the direction, the gyro the speed.

```math
w = -(g_y\,\omega_y + g_z\,\omega_z)
```
```math
\mathrm{yaw} = -\mathrm{sign}(w)\cdot\min\left(1.41\,|w|,\ \sqrt{\omega_y^2 + \omega_z^2}\right) \qquad \mathrm{pitch} = \omega_x
```

**4. Tightening.** Below 3°/s movement shrinks, so a steady hand stays still. It never stops all at once, as it would with a dead zone. With the speed $`v`$ and the movement $`u = (\mathrm{yaw},\ \mathrm{pitch})`$:

```math
u \leftarrow u\cdot\min\left(1,\ \frac{v}{3}\right)
```

From here on $`v`$ is the speed of this smaller movement.

**5. Soft tiered smoothing.** Fast movement goes straight through. Slow movement is smoothed over 0.125 s, and between 3 and 6°/s it is a mix.

```math
d = \mathrm{clamp}\left(\frac{v - 3}{6 - 3},\ 0,\ 1\right)
```
```math
s \leftarrow s + \left((1 - d)\,u - s\right)\left(1 - e^{-\Delta t / 0.125}\right) \qquad u \leftarrow d\,u + s
```

**6. Sensitivity.** In degrees of the camera for each degree of the hands, so 1 is the same turn as in the real world. With acceleration it goes from $`S_{\mathrm{slow}}`$ to $`S_{\mathrm{fast}}`$; when both are equal, there is none.

```math
S = S_{\mathrm{slow}} + (S_{\mathrm{fast}} - S_{\mathrm{slow}})\cdot \mathrm{clamp}\left(\frac{v - v_{\mathrm{slow}}}{v_{\mathrm{fast}} - v_{\mathrm{slow}}},\ 0,\ 1\right)
```

**7. Mouse.** $`C`$ is how many mouse counts turn the camera by one degree. It differs from game to game. Up and down is scaled by 0.8, and what is left after rounding goes into the next reading.

```math
\mathrm{counts} = u\cdot S\cdot C\cdot\Delta t
```

In Valve's games $`C = 1 / (0.022\cdot \mathrm{sensitivity})`$, which is 15.15 at the usual sensitivity of 3.

The code is in [`service/LinuxGyro/Aiming`](service/LinuxGyro/Aiming): `Stillness.cs` (1), `Motion.cs` (2, 3) and `Aim.cs` (4 to 7). The tests compare it with the mod's C++, reading by reading.

### Read more

| | |
|---|---|
| Player Space (3) | [Player Space Gyro (and Alternatives) Explained](https://gyrowiki.jibbsmart.com/blog:player-space-gyro-and-alternatives-explained) |
| Gravity (2) | [Finding Gravity with Sensor Fusion](https://gyrowiki.jibbsmart.com/blog:finding-gravity-with-sensor-fusion) |
| Sensitivity, acceleration, tightening (4, 6) | [Good Gyro Controls Part 1: The Gyro is a Mouse](https://gyrowiki.jibbsmart.com/blog:good-gyro-controls-part-1:the-gyro-is-a-mouse) |
| Smoothing (5) | [Tight and Smooth: Soft Tiered Smoothing](https://gyrowiki.jibbsmart.com/blog:tight-and-smooth:soft-tiered-smoothing) |
| Drift, gravity and Player Space in code (1 to 3) | [GamepadMotionHelpers](https://github.com/JibbSmart/GamepadMotionHelpers) |
| Fortnite's gyro | [Game Informer's interview with Jibb Smart](https://gameinformer.com/2022/02/15/how-a-community-creator-completely-revamped-fortnites-gyro-aiming-controls), [Epic's announcement for v19.30](https://www.fortnite.com/news/gyro-aiming-and-flick-stick-come-to-fortnite-in-v19-30-more-controller-options) |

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

## Made with AI

This was my idea, and Claude Opus 5.6 wrote the code. It is tested, but if anything is wrong I take full responsibility. [Open an issue](https://github.com/dreadwing5/linux-gyro/issues) and tell me, or send a pull request: see [CONTRIBUTING.md](CONTRIBUTING.md).

## Licence

[MIT](LICENSE). The libraries keep their own: [GamepadMotionHelpers](third_party/GamepadMotion.LICENSE.txt), [SDL 3](third_party/SDL3/share/licenses/SDL3/LICENSE.txt) and [Ultimate ASI Loader](dist/version.LICENSE.txt).

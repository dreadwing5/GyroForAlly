# GyroForAlly

Gyro aiming for shooters on Linux, made on a ROG Ally with Bazzite. Hold the left trigger and turn the device to aim. Tomb Raider (2013) is the first game.

- **Service** (`service/`): a small native C# program that reads the controller's gyro and moves a virtual mouse. Nothing is loaded into the game. It can also fake a turn for tests.
- **Games** (`games/`): one settings file for each game.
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

The code is in [`service/GyroForAlly/Aiming`](service/GyroForAlly/Aiming): `Stillness.cs` (1), `Motion.cs` (2, 3) and `Aim.cs` (4 to 7). The tests compare it with the C++ of the first version, reading by reading.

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

On a PC with the .NET 10 SDK and gcc, with the Ally reachable as `ssh ally`:

1. `tools/ally.sh service` builds the service and installs it on the Ally.
2. Copy the files of your games from `games/` to `~/.config/gyro-for-ally/games` on the Ally. Changes work while the game runs.
3. Only for an 8BitDo: `tools/ally.sh push`, then run `tools/install-linux-helper.sh` on the Ally once.

## Uses

The maths of [GamepadMotionHelpers](https://github.com/JibbSmart/GamepadMotionHelpers) by Jibb Smart.

## Made with AI

This was my idea, and Claude Opus 5.6 wrote the code. It is tested, but if anything is wrong I take full responsibility. [Open an issue](https://github.com/dreadwing5/GyroForAlly/issues) and tell me, or send a pull request: see [CONTRIBUTING.md](CONTRIBUTING.md).

## Licence

[MIT](LICENSE). GamepadMotionHelpers keeps [its own](third_party/GamepadMotion.LICENSE.txt).

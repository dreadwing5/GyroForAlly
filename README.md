# GyroForAlly

Gyro aiming for shooters on Linux, made on a ROG Ally with Bazzite. Hold the left trigger and turn the device to aim. Tomb Raider (2013) is the first game.

- **Service** (`service/`): a small native C# program that reads the controller's gyro and moves a virtual mouse. Nothing is loaded into the game. It can also fake a turn for tests.
- **Games** (`games/`): one settings file for each game.
- **Panel** (`panel/`): a plugin for [Decky Loader](https://decky.xyz) that changes these settings in the Quick Access menu, while the game runs.
- **Test helpers** (`tools/remote/`): start the game and take a screenshot.

It is early: so far it is tried on one ROG Ally, in Gaming Mode, in Tomb Raider. Use it in single-player games only, because anti-cheat may take a virtual mouse for cheating.

It works with the Ally's own controls and with an 8BitDo Ultimate 2 over Bluetooth in Switch mode.

How it fits together is in [`docs/how-it-works.md`](docs/how-it-works.md), and what is next in [`docs/status.md`](docs/status.md).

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

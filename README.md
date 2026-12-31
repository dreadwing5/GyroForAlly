# GyroForAlly

Gyro aiming for shooters on Linux, made on a ROG Ally with Bazzite. Hold the left trigger and turn the device to aim. Tomb Raider (2013) is the first game.

- **Service** (`service/`): a small native C# program that reads the controller's gyro and moves a virtual mouse. Nothing is loaded into the game. It can also fake a turn for tests.
- **Games** (`games/`): one settings file for each game.
- **Plugin** (`panel/`): everything in one plugin for [Decky Loader](https://decky.xyz). It runs the service and changes the settings in the Quick Access menu, while the game runs.
- **Test helpers** (`tools/remote/`): start the game and take a screenshot.

It is early: so far it is tried on one ROG Ally, in Gaming Mode, in Tomb Raider. Use it in single-player games only, because anti-cheat may take a virtual mouse for cheating.

It works with the device's own controls. Other controllers come later.

How it fits together is in [`docs/how-it-works.md`](docs/how-it-works.md), and what is next in [`docs/status.md`](docs/status.md).

## Set up

You need [Decky Loader](https://decky.xyz), and Steam Deck as the controller type of the device.

1. On a PC with the .NET 10 SDK, gcc, Node and pnpm, `tools/build.sh` makes `build/GyroForAlly.zip`. Copy it to the device.
2. In Decky's settings, switch on Developer mode. Under Developer, choose Install Plugin from ZIP File.
3. Start a game, open GyroForAlly in the Quick Access menu, and press "Use the gyro in this game".
4. Switch off Steam's own gyro for that game, or both move the camera.

## Uses

The maths of [GamepadMotionHelpers](https://github.com/JibbSmart/GamepadMotionHelpers) by Jibb Smart.

## Made with AI

This was my idea, and Claude Opus 5.6 wrote the code. It is tested, but if anything is wrong I take full responsibility. [Open an issue](https://github.com/dreadwing5/GyroForAlly/issues) and tell me, or send a pull request: see [CONTRIBUTING.md](CONTRIBUTING.md).

## Licence

[MIT](LICENSE). GamepadMotionHelpers keeps [its own](third_party/GamepadMotion.LICENSE.txt).

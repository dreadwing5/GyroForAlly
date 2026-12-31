# GyroForAlly

Gyro aiming for the ROG Ally on Bazzite. Hold the left trigger, move the Ally, aim.

![Aiming a bow in Tomb Raider by moving the Ally](docs/gameplay.webp)

## Why I made it

Steam already has gyro aiming, but it never felt good to me. So I tried [Gyro4All](https://github.com/gfgerard/Gyro4All) in Tomb Raider (2013), and getting it to run on the Ally was miserable:

- On Bazzite it doesn't recognise the Ally's controller, so I had to make the Ally pretend to be a PlayStation one.
- I had to change Steam's launch options, turn off Steam Input and move files around in the game's folder.
- When the controller type changed while the game was running, the buttons died and the camera got stuck looking at the sky.

I got it working in the end, and then removed it. I just want to press install and play. So I'm making my own.

| | GyroForAlly | Gyro4All |
|---|---|---|
| Made for | the Ally, on Bazzite | Windows |
| The Ally's own gyro | works | only as a pretend PlayStation controller |
| How it turns the camera | moves the mouse | changes the camera inside the game |
| Games | shooters that accept a mouse | a long tested list, and others often work |
| Looking around without aiming in Tomb Raider | no | yes |
| Flick stick | no | yes |

## What it does

- Small wrist movements for fine aiming, when the thumbstick isn't precise enough.
- You pick the buttons that turn it on, or leave it always on.
- Every game gets its own sensitivity, acceleration and smoothing. You change them from the Quick Access menu while you play.

![Choosing the buttons that turn the gyro on](docs/buttons.png)

It works by moving a virtual mouse, so any shooter that accepts a mouse should work. So far I've only tested it in Tomb Raider.

## What it can't do

The plugin has no access to the game itself, and that has a price:

- **Flick stick:** not supported.
- **Different settings for aiming and looking around**, like Call of Duty: Mobile has: not yet. One set of settings covers the whole game.
- **Zoom:** it can't tell when you look through a scope, so it won't slow down for you.
- **Some games only take a mouse while you aim.** Tomb Raider is one, so there's no gyro while you run around.

**Please stick to single-player games.** Anti-cheat could mistake it for a cheat and ban you.

## Install

You need an Ally with Bazzite and [Decky Loader](https://decky.xyz).

1. On the Ally, in Desktop Mode, download [GyroForAlly.zip](https://github.com/dreadwing5/GyroForAlly/releases/latest/download/GyroForAlly.zip).
2. Back in Gaming Mode, press the **…** button, open Decky and tap the gear.
3. Under **General**, turn on **Developer mode**.
4. Under **Developer**, choose **Install Plugin from ZIP File** and pick `GyroForAlly.zip`.

## Set it up

<img src="docs/panel.png" width="320" alt="The GyroForAlly panel: game, Enable Gyro, Gyro Buttons, Gyro Sensitivity, Advanced">

1. Start a game, press **…** and open GyroForAlly.
2. Press **Use the gyro in this game**.
3. Pick your **Gyro Button(s)** and move **Gyro Sensitivity** until it feels right. Changes apply right away.
4. Turn off Steam's own gyro for that game, or the two will fight over the camera.

If it says it can't find a gyro, set the Ally's controller type to Steam Deck and restart.

## Made with AI

I wrote this with Claude Opus 5.6, but some of the ideas were mine. If anything is wrong with it, I take full responsibility. [Open an issue](https://github.com/dreadwing5/GyroForAlly/issues) and tell me.

## Licence

[MIT](LICENSE). The gyro maths comes from [GamepadMotionHelpers](https://github.com/JibbSmart/GamepadMotionHelpers) by Jibb Smart, also MIT.

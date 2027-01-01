# GyroForAlly

Gyro aiming for the ROG Ally on Bazzite. It turns the game's own camera, so you look around by moving the Ally. So far it works in Tomb Raider (2013).

[![Aiming a bow in Tomb Raider by moving the Ally](docs/gameplay.webp)](https://github.com/dreadwing5/GyroForAlly/releases/latest/download/GyroForAlly.mp4)

[Watch the whole video](https://github.com/dreadwing5/GyroForAlly/releases/latest/download/GyroForAlly.mp4) (a minute and a half, with sound).

## Why I made it

I want to understand how gyro aiming works, and be able to change every part of it. [Gyro4All](https://github.com/gfgerard/Gyro4All) showed me that a game's camera can follow the gyro directly, so I'm building something similar for the Ally, with my own code.

## What Steam's gyro can't do

Steam's gyro is good, and it works in far more games. But the game thinks it's a mouse. In Tomb Raider that makes a difference:

| | Steam's gyro as a mouse | GyroForAlly |
|---|---|---|
| Looking around while Lara walks | only after the game has switched to keyboard and mouse | always |
| In menus and on the map | moves the cursor | does nothing |
| Button pictures | can change to keyboard keys | stay the same |
| Crosshair while Lara walks | no | if you turn it on, and it goes away when she aims or you open a menu |

And since the camera is in our hands, there's a lot more to try. Next on my list:

- a button that levels the view
- flick stick

## What you can change

- **Active Mode:** the gyro is always on, or only while you aim (ADS Only). You can also choose buttons that turn it on or off.
- **Gyro Sensitivity** for looking around and **ADS Sensitivity** for aiming. With Zoom Scaling, it also gets slower the more you zoom in.
- Acceleration, smoothing, and how steady it is when your hands shake a little.
- How much it slows down while you shoot.
- A crosshair while Lara walks, if you want one: shape, color, size, thickness, gap, opacity and outline. Put it on something, pull the trigger, and that's what you aim at.

You do all of it from the Quick Access menu while you play, and every game keeps its own settings.

![Choosing the buttons that turn the gyro on](docs/buttons.png)

## Supported games

| Game | |
|---|---|
| Tomb Raider (2013), Steam version | supported |
| Borderlands 2 | planned |

Every game keeps its camera somewhere else, so each one has to be added by hand. They all come with the plugin, so there's nothing extra to download. Everywhere else, use Steam's gyro.

**Single-player games only.** It changes the game's memory while it runs, and in an online game anti-cheat could ban you for that.

## Install

You need an Ally with Bazzite and [Decky Loader](https://decky.xyz).

1. On the Ally, in Desktop Mode, download [GyroForAlly.zip](https://github.com/dreadwing5/GyroForAlly/releases/latest/download/GyroForAlly.zip).
2. Back in Gaming Mode, press the **…** button, open Decky and tap the gear.
3. Under **General**, turn on **Developer mode**.
4. Under **Developer**, choose **Install Plugin from ZIP File** and pick `GyroForAlly.zip`.

## Set it up

<img src="docs/panel.png" width="320" alt="The GyroForAlly panel: game, Enable Gyro, Active Mode, Gyro Sensitivity, ADS Sensitivity">

1. Start Tomb Raider, press **…** and open GyroForAlly.
2. Press **Use the gyro in this game**.
3. Move **Gyro Sensitivity** until looking around feels right, then **ADS Sensitivity** for aiming. Changes apply right away.
4. Turn off Steam's own gyro for that game, or the two will fight over the camera.

**Coming from 1.0.0?** The same numbers turn the camera faster now. Start again at about 2.5.

If it says it can't find a gyro, set the Ally's controller type to Steam Deck and restart.

## Made with AI

I wrote this with Claude Opus 5.6, but some of the ideas were mine. If anything is wrong with it, I take full responsibility. [Open an issue](https://github.com/dreadwing5/GyroForAlly/issues) and tell me.

## Licence

[MIT](LICENSE). The gyro maths comes from [GamepadMotionHelpers](https://github.com/JibbSmart/GamepadMotionHelpers) by Jibb Smart, also MIT.

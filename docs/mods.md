# Plan: mods

Today the plugin moves a mouse and knows nothing about the game. This plan adds what Call of Duty: Mobile and Fortnite do with a gyro. Some of it works from outside the game. For the rest, a mod can be switched on for a game.

This is only a plan. Nothing here is built yet.

## What we want

### Aim slow, look around fast

![Turning far while roaming, then small corrections while the left trigger is held](mods/aim-and-roam.gif)

Call of Duty: Mobile has a gyro sensitivity for each situation. A guide for its battle royale mode suggests these values:

| Situation | Gyro sensitivity |
|---|---|
| Third person | 95 |
| Turning in first person | 75 |
| Tactical scope | 30 |
| 3x, 4x, 6x, 8x scope | 25, 20, 15, 9 |
| Sniper scope | 20 |

The exact numbers are one player's taste. The pattern is what counts: the closer the zoom, the slower the gyro.

Fortnite lets you choose when the gyro is on: only with a scope, while aiming, or always, with its own choice for building. It has a button that pauses the gyro, a ratio for up and down, and acceleration. Its default is on while aiming.

### Flick stick

![The stick points somewhere and the player turns there at once](mods/flick-stick.gif)

Push the right stick in a direction and you face that way. Roll it to keep turning. The gyro does the fine aiming, and also up and down. Fortnite has it as an option and tells new players to leave it off.

## Who can do what

| | Mouse, as now | With Gyro4All |
|---|---|---|
| Free roam and aiming settings | yes, switched by the aim button | yes |
| Gyro in Tomb Raider without aiming | no | yes |
| Slower with more zoom | only by button | yes, but only if it reads the gyro itself |
| Flick stick | hard: the game must stop using the right stick | yes, in some games |
| Works in | shooters that accept a mouse | games it supports |

## How it looks

![Two tabs, Free Roam and Aiming, each with its own settings](mods/panel.png)

**Camera** is Mouse or Gyro4All, chosen for each game. Mouse stays the default. A mod only shows up for games it is known to work in.

![Choosing the camera, installing the mod, and the message after a game update](mods/camera.png)

The game has to be closed to switch. If it's running, the panel asks you to close it first.

## Step 1: Free Roam and Aiming

No mod needed.

- The settings file gets an `[Aiming]` section. While the aim button is held, its values replace those in `[Gyro]`.
- Files without that section work as before.
- The panel gets two tabs. Everything on the page belongs to the open tab.
- A third set for scopes can come later, on its own button.

**Done when** the camera changes speed without a jump as LT goes down and up, and old settings files still give the same result in the tests.

## Step 2: Try Gyro4All by hand in Tomb Raider

There are two ways to give it the Ally's gyro. We try the easy one first.

**A. Our mouse, its camera.** Gyro4All can take mouse movement and turn it into camera movement. Its docs say that under Proton it takes every mouse, so ours should count too. The Ally stays a Steam Deck controller, Steam Input stays on, and our own settings keep working. Its zoom adjustment doesn't apply this way.

**B. A pretend controller just for the gyro.** The plugin makes a virtual PlayStation controller that only sends motion. Gyro4All then reads the gyro itself, so everything it has should work. The risk is the game grabbing that controller too, which is what killed the buttons in Tomb Raider before.

| Check | A passes when |
|---|---|
| Roaming | the camera follows the Ally without LT |
| Aiming | it moves once, not twice |
| Buttons | everything still works after ten minutes |
| Feel | better than the mouse, says the owner |

If A fails, we try B. If B fails too, the plugin stays with the mouse and Step 1.

## Step 3: The switch in the panel

- Each mod gets a folder in `mods/` that says which games it fits, which files go where and which launch options it needs.
- The plugin downloads Gyro4All from its own release page and compares the checksum. Tomb Raider also needs an ASI loader, from its own page.
- Before anything changes, the original files are backed up. Switching back to Mouse restores them exactly.
- If a game update breaks the mod, the panel says so and offers Mouse.

**Done when** switching there and back leaves the game folder the same, file by file.

## Step 4: Flick stick

Through Gyro4All first, in a game where it works. Doing it with our own mouse comes after that, if we still want it.

## Things to watch

- **Licence.** Gyro4All is GPL and we are MIT. None of its code or files go into this repo or our ZIP.
- **Bans.** A mod inside a game is riskier than a mouse. Single-player only, and never next to anti-cheat.
- **Steam's own gyro** must be off, or the camera moves twice.

## Sources

The pictures above are our own. These show the real thing:

- **Fortnite:** [Epic's announcement of gyro and flick stick](https://www.fortnite.com/news/gyro-aiming-and-flick-stick-come-to-fortnite-in-v19-30-more-controller-options?lang=en-US), [Epic's help page for the gyro settings](https://www.epicgames.com/help/c-34254770/c-33726977/how-do-i-use-gyro-settings-in-fortnite-a11142371), [PC Gamer on the settings](https://www.pcgamer.com/gyro-fortnite-controls-settings)
- **Call of Duty: Mobile:** [gyro sensitivities for each scope](https://www.sportskeeda.com/esports/cod-mobile-best-gyroscope-sensitivity-settings), [the same for multiplayer and battle royale](https://sportskeeda.com/esports/how-select-best-gyroscope-settings-cod-mobile-season-13). Both are fan guides and a few years old; we found nothing official.
- **Flick stick:** [explained by Jibb Smart, who invented it](http://gyrowiki.jibbsmart.com/blog:good-gyro-controls-part-2:the-flick-stick), [SolarLight showing gyro and flick stick in Team Fortress 2](https://www.youtube.com/watch?v=PJIqEX93vL8)
- **Gyro4All:** [mouse movement turned into camera movement](https://github.com/gfgerard/Gyro4All/blob/HEAD/docs/ADVANCED.md#steam-input-mouse-block--convert-movement), [supported games](https://gfgerard.github.io/Gyro4All/GAMES.html)

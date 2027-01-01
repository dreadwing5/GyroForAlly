# Decisions

The choices that still matter, newest first. Older versions of this file are in git.

**As few settings as possible (2027-01-01).** The owner wants no clutter: a setting only gets into the menu if a good default or something automatic cannot do its job. `SpeedDeadzone` still works in the settings file, but the menu leaves it out. The crosshair is never drawn while Lara aims, because the game has its own then. It is off for new players and its page is under Advanced. With the gyro off the menu shows nothing else, because nothing else does anything then. Each setting whose name does not explain itself has one short line that does.

**Active Mode: Always or ADS Only (2027-01-01).** The name is Fortnite's. ADS Only looks at the camera that the game shows, because the owner wants it automatic: it needs no button, and it stays right when aiming is on another one. Gyro buttons still work on top of it.

**ADS Sensitivity (2027-01-01).** The owner wanted the name that players know from other shooters, and one that also fits Borderlands 2. The camera that the game shows decides, so it is right with any button. A file without the setting aims as fast as before, and Zoom Scaling starts switched off.

**The crosshair stays in the middle and the camera makes up for the aim (2027-01-01).** In Tomb Raider the aim lands beside what was in the middle of the screen. First the crosshair moved to where the aim would be, but the owner wants it to stay where it is, and what is under it to be what Lara aims at. So the aiming camera gets a small turn when it starts. [A Godot project](https://github.com/Ryubara/gdstudio/pull/1094) does the same when its camera changes shoulders.

**Steam draws the crosshair (2027-01-01).** As in The Finals or Fortnite, it shows where the aim will be before the trigger is pulled. Drawing inside the game would need a hook in its graphics for every game. gamescope takes only one overlay window from outside, and the performance overlay is one already. Steam's own layer works for every game and a plugin may use it. The price may be a little speed, because gamescope then has to put two pictures together.

**No virtual mouse any more (2027-01-01).** Steam's gyro moves a mouse as well as ours did, and the owner likes it. What is left is what Steam cannot do: turning the camera itself. The price: the plugin does nothing in a game until somebody has added that game. All of them live in the one plugin, so nobody downloads anything for a game. The mouse is in the version 1.0.0.

**Turning the camera inside the game (2027-01-01).** The service turns Tomb Raider's camera in the game itself, like Gyro4All. The owner tried it and found it much better than the mouse. It puts a small function of ours into the game's memory, which adds the turn when the game updates the camera. No library is loaded, no file of the game changes, and all of it is C#. We first wrote the angles from outside, but that is out of step with the game, and Gyro4All's author found that this makes the view judder. The price: every game needs its own work, and it may only be used in single-player games. Which two classes hold the angles, and where in them, we learned from [Gyro4All](https://github.com/gfgerard/Gyro4All) by gfgerard. Its code is GPL and ours is MIT, so none of it is copied: we take the facts, check them in the game's own program, and write the rest ourselves.

**One Decky plugin (2026-12-31).** The plugin carries the gyro service and runs it, so an install is one ZIP with no terminal or password. The price is that there is no gyro without Decky.

**8BitDo on its own branch (2026-12-31).** It needs a udev rule that only root can install, which would spoil the simple install. The code is on `feature/8bitdo` until we decide how to support other controllers.

**Buttons are chosen like in Steam (2026-12-31).** Same layout and same words as Steam's own dialog. We first tried clicking on a drawing of the Ally, and it was confusing: the parts are tiny and the back buttons are hidden.

**Named GyroForAlly (2026-12-31).** It was TR2013Gyro, then linux-gyro. ROG Ally is a name of ASUS, so the name may have to change if they mind or if other handhelds are supported.

**Ideas from Gyro4All, no code (2026-12-31).** Slowing down while shooting, a speed dead zone and a pause button. Gyro4All is GPL and this project is MIT, so its code must stay out.

**Our own gyro (2026-12-31).** The point is to understand how gyro aiming works and to be able to change all of it. Windows already has JoyShockMapper and Gyro4All, so there is no Windows version.

**C# (2026-12-31).** The service is one native program without a runtime. Decky only loads Python, so `main.py` exists and stays tiny.

**The old mod is gone (2026-12-31).** It was a C++ DLL for Tomb Raider only. The last version is in commit 6485b48, and the tests still compare our maths with it.

**Always on (2027-01-01).** The default in Tomb Raider, now that the gyro also works while Lara walks. Before, it was the left trigger, because the game took the mouse only while aiming.

# Decisions

The choices that still matter, newest first. Older versions of this file are in git.

**One Decky plugin (2026-12-31).** The plugin carries the gyro service and runs it, so an install is one ZIP with no terminal or password. The price is that there is no gyro without Decky.

**8BitDo on its own branch (2026-12-31).** It needs a udev rule that only root can install, which would spoil the simple install. The code is on `feature/8bitdo` until we decide how to support other controllers.

**Buttons are chosen like in Steam (2026-12-31).** Same layout and same words as Steam's own dialog. We first tried clicking on a drawing of the Ally, and it was confusing: the parts are tiny and the back buttons are hidden.

**Named GyroForAlly (2026-12-31).** It was TR2013Gyro, then linux-gyro. ROG Ally is a name of ASUS, so the name may have to change if they mind or if other handhelds are supported.

**Nothing goes into the game (2026-12-31).** The service moves a virtual mouse from outside. Gyro4All turns the game's own camera and felt good, but it needed a lot of setup in Tomb Raider and broke several times in one evening. A mouse works in many games and survives game updates. The price: in Tomb Raider the gyro works only while aiming, and it doesn't know about zoom.

**Ideas from Gyro4All, no code (2026-12-31).** Slowing down while shooting, a speed dead zone and a pause button. Gyro4All is GPL and this project is MIT, so its code must stay out.

**Our own gyro (2026-12-31).** Steam has one, and it doesn't feel good to the owner. The feel is the point of this project. Windows already has JoyShockMapper, so there is no Windows version.

**C# (2026-12-31).** The service is one native program without a runtime. Decky only loads Python, so `main.py` exists and stays tiny.

**The old mod is gone (2026-12-31).** It was a C++ DLL for Tomb Raider only. The last version is in commit 6485b48, and the tests still compare our maths with it.

**Hold the left trigger (2026-11-24).** The default, because that is how you aim. Always on and the right trigger were tried first.

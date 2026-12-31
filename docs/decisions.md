# Decisions

What was chosen, why, what it costs, and when to look at it again. Newest first. Those of 2026-11-24 were written down later, from the notes and the code.

## 2026-12-31: Everything in one Decky plugin, the 8BitDo on its own branch

**Decision.** The plugin contains the service and runs it. `main` supports only the device's own controls. The 8BitDo Ultimate 2 stays on `feature/8bitdo`.

**Why.** Somebody with another Ally should install one ZIP, without a PC, a terminal or a password. The 8BitDo needs a udev rule, which only root can install. The owner wants to think about other controllers later.

**Trade-off.** No gyro without Decky, and none while Decky restarts. The 8BitDo does not work with the plugin.

**Revisit when** other controllers are added.

## 2026-12-31: Buttons are chosen as in Steam, on a page

**Decision.** The page has the layout and the words of Steam's own dialog, with a drawing of the Ally in the middle, and of a normal controller on other devices.

**Why.** The owner knows Steam's dialog and wanted the same. A drawing to click on was tried first and was confusing: its parts are small, and triggers and back buttons can hardly be seen from the front.

**Trade-off.** Two drawings to keep, and a page depends on Decky's way into Steam's pages.

**Revisit when** another handheld deserves its own drawing.

## 2026-12-31: The name is GyroForAlly

**Decision.** `linux-gyro` is now GyroForAlly, everywhere: the repo, the program `gyro-for-ally`, its service and its folder `~/.config/gyro-for-ally`. Before that it was TR2013Gyro. Recordings and entries below keep the old names.

**Why.** The owner: "Linux gyro is bad name", and chose this one. The old name said what it runs on and not what it is for.

**Trade-off.** It names one device, though other controllers work too, and "ROG Ally" is a name of ASUS. GitHub sends the old address on to the new one.

**Revisit when** it supports other handhelds, or ASUS minds.

## 2026-12-31: A new panel, and three ideas from Gyro4All

**Decision.** The Decky panel is back, for every game that has a settings file, and it can make one for the game that runs. The service can now slow down while the right trigger moves, ignore very slow movement, and pause while a button is held. All three are off at first.

**Why.** The owner asked for the panel and for "few options" from Gyro4All. These three need nothing from inside the game. Only the ideas are taken, no code: Gyro4All is GPL, this project MIT. Not taken: flick stick and zoom compensation, which need the game's own camera.

**Trade-off.** Decky wants TypeScript and a Python file. The Python only starts `gyro-for-ally settings`, where the reading, checking and saving is done and tested. The panel has no way to press a button to choose it.

**Revisit when** Decky changes its interface.

## 2026-12-31: Nothing goes into the game

**Decision.** The gyro stays outside: a service and a virtual mouse, made to work well on the Ally. No mod and no camera hook, also not somebody else's.

**Why.** The owner tried Gyro4All in Tomb Raider, which turns the game's own camera. It felt good, but it needed the Ally as a DualSense, Steam Input off for the game, two of the game's libraries set aside and other launch options, and it broke several times in one evening. Ours needs none of that, works in any game that takes a mouse, and cannot be broken by an update of the game.

**Trade-off.** The gyro does only what the game lets a mouse do: in Tomb Raider that is aiming, not looking around. It does not know the zoom, and mouse and pad are mixed.

**Revisit when** a game the owner cares about does not take the mouse at all.

## 2026-12-31: The mod and its panel are gone

**Decision.** The C++ mod for Tomb Raider and the Decky panel that set it up are out of the repo. The service aims in every game.

**Why.** The service does the same with the same maths, without a Windows build, a loader or SDL. The panel could change only the mod's file.

**Trade-off.** Settings are changed in a text file until there is a new panel. The camera hook that the mod had a place for would start from nothing. Its last version is in commit 6485b48. Two pieces of its maths stay in `service/GyroForAlly.Tests/Golden/mod.inc`, because the tests compare with them.

The panel for the service came later on the same day, see above.

## 2026-12-31: Our own gyro, although Steam has one

**Decision.** Go on with our own gyro on Linux. No Windows version for now, and the name `linux-gyro` can stay.

**Why.** The owner knows Steam's gyro and says it does not feel good. Steam Input, OpenController, Keymasq, padctl and JoyShockMapper do much of the same, so the feel is what this project is for. Windows is well served by JoyShockMapper.

**Trade-off.** We keep up something that exists elsewhere in other forms.

**Revisit when** Steam's gyro feels as good to the owner, or they want an easier program for Windows.

## 2026-12-31: The service aims, with a file for each game

**Decision.** The motion service does the aiming itself and moves a virtual mouse, in every game that has a settings file. The mod stays for Tomb Raider until the owner has tried both.

**Why.** The owner wants the gyro in many shooters. A mod must be loaded into each game in its own way; a mouse from outside works the same for all, and Tomb Raider's camera follows it. The files use the mod's names, so the tuned values can be copied.

**Trade-off.** It needs games that take mouse movement while a pad is in use. The game in front is only known in Gaming Mode. The maths exists twice, in C++ and in C#; the tests compare the two.

**Revisit when** a game refuses the mouse.

## 2026-12-31: The motion service in C#

**Decision.** The motion service and the fake turn are one native C# program, built on the PC. Decky's `main.py` stays Python, and the mod stays C++ with CMake.

**Why.** The owner does not like Python. Decky loads nothing else, which the owner accepted. The mod is a 32-bit Windows DLL: .NET cannot build that natively from Linux, and a second runtime inside an old game is a risk without a gain.

**Trade-off.** The Ally cannot build the service itself; `tools/ally.sh service` does it from the PC. In return it needs no .NET there, and about half the processor time of before.

**Revisit when** .NET can build Windows programs on Linux, or Decky takes other languages.

## 2026-12-31: The PC has the main copy, the Ally builds and runs

**Decision.** The repo lives on the owner's PC as `linux-gyro`. The Ally keeps its folder `~/development/TR2013Gyro`, and changes go there with `tools/ally.sh`.

**Why.** The owner wants to control the Ally from the PC. The code had no commit yet, and the session that made it was already gone.

**Trade-off.** Two copies can drift apart. `diff` shows it, and `push` never replaces a newer file or deletes one.

**Revisit when** the mod is built on the PC, or the Ally clones from GitHub.

## 2026-11-24: Settings in a Decky panel

**Decision.** The settings file is the only place settings live. A Decky plugin edits it, with Steam's look and button names.

**Why.** The owner wanted to change the button and the sensitivity from Steam's menu or the game's. Adding to the game's own menu would mean changing the game's interface.

**Trade-off.** Decky must match the Steam client, and the panel shows only in Gaming Mode and Big Picture.

**Revisit when** Decky breaks again, or other games are added.

## 2026-11-24: A motion service on Linux instead of a pad with gyro in Wine

**Decision.** A small service reads the gyro and sends it over DSU. (In Python at first.) Steam Input stays on for buttons.

**Why.** Handing the real controller to Wine cost the 8BitDo its buttons, and the Ally had to pretend to be a DualSense Edge. DSU is a known protocol, and nothing in it depends on the game.

**Trade-off.** One more thing that must run, and a udev rule that needs root once.

**Revisit when** Proton passes motion through on its own.

## 2026-11-24: Mouse movement instead of a camera hook

**Decision.** The mod moves the camera by sending mouse movement.

**Why.** It works without knowing the game's insides.

**Trade-off.** The scale must be found by hand (`MouseCountsPerDegree`), and mouse and pad input are mixed.

**Revisit when** aiming feels limited by it. The mod had an empty place for the other way.

## 2026-11-24: Hold the left trigger

**Decision.** The gyro is on only while the left trigger is held.

**Why.** The owner's choice, after trying always on and the right trigger. The left trigger aims in this game.

**Trade-off.** No gyro for looking around. Another button or mode in the panel does not change that, because the game takes mouse movement only while aiming.

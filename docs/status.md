# Status

2027-01-01. Update this when something changes.

## Works

- Gyro aiming in Tomb Raider with the Ally's own controls, in Gaming Mode. The owner checked it with the all-in-one plugin.
- 1.0.0 is on GitHub. The ZIP comes from `tools/build.sh`.
- The menu and the button page, over the running game (pressed by a script so far).
- The all-in-one plugin: the owner installed the ZIP in Decky on 2026-12-31 with Tomb Raider open, and the service started and found the controls.
- All tests. They compare the maths with the first version over 362,000 recorded readings, and run a made-up Deck through the kernel to a mouse. The delay there is under 0.1 ms.

## Not tested

- `Camera=Game` in Tomb Raider (branch `feature/camera`). The tests run our function in a small 32-bit program, and the running game has the room and the cameras where we expect them. Nothing has been changed in the running game yet. To find out: does it judder, does it stay still in the pause menu, and where is the zoom, so that the gyro can get slower with it?
- Aiming in a game with slowing down while shooting, the dead zone and the pause button.
- Any device other than the owner's Ally.

## Next

1. Install 1.0.0 on another Ally.
2. Tomb Raider: `SmoothingTime` is 0 on the Ally as a trial, because smoothing delays slow movement by up to 0.125 s. How does it feel?
3. Tomb Raider: `MouseCountsPerDegree` is a guess of 10. Two steps of `tools/remote/circle.sh` say about 19; a full circle gives the exact number. Change the sensitivity with it, so the speed stays the same.
4. Portal 2, Left 4 Dead 2 and Borderlands 2. The first two can start any map from the console. Borderlands 2 needs a copy of a save.
5. Other controllers, starting from `feature/8bitdo`.

## Good to know

- Tomb Raider's sensitivity is 3.52. It was 4.8 before the Ally's units were corrected. At 5.8 the aim overshot in 63 % of the moves, at 4.0 in 46 %, but the stick had to help more often.
- The Ally is held leaned back by 29° to 64°, so tests must cover a leaned device.
- Tomb Raider's test place is kept as a save: slot 2, brought back by `tools/remote/savepoint.sh put` with the game closed. The owner's story is in slot 1.

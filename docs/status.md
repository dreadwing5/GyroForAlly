# Status

2027-01-01. Update this when something changes.

## Works

- Tomb Raider's own camera follows the gyro while Lara walks and while she aims. In the pause menu nothing moves. The owner tried it and found it much better than the mouse.
- Everything is in one Decky plugin, from `tools/build.sh`. 2.0.0 is the first release that turns the camera. The owner played with it on 2027-01-01 and recorded the video of the README.
- All tests. They compare the maths with the first version over 362,000 recorded readings, and run a made-up Deck through the kernel to the camera of a small 32-bit program.

## Not tested

- The crosshair in cut scenes, and whether the aim really lands where it was. It is drawn over the game, which kept its 60 frames per second in the recordings.
- Keeping the target when Lara aims. It has run in the real game since 2027-01-01 without a crash. Still to see: is the same thing under the crosshair before, during and after the aim, near and far, standing and crouched?
- Active Mode: ADS Only kept still until Lara aimed in the owner's recording. Is there a delay one can feel?
- ADS Sensitivity and Zoom Scaling. Both do nothing until they are changed. Does `+588` get smaller with a real scope?
- Slowing down while shooting, the dead zone and the pause button, in a game.
- Any device other than the owner's Ally.

## Next

1. The owner's play tests: slow and fast turns, letting go of the trigger, long play without drift, any judder.
2. A button that levels the view.
3. A camera finder: most of what we looked up by hand in Tomb Raider can be found by a program.
4. Flick stick.
5. Borderlands 2.

## Good to know

- The owner's values for the camera: 2.5 times, always on, smoothing 0.045 s. They are what a new player starts with.
- The Ally is held leaned back by 29° to 64°, so tests must cover a leaned device.
- Tomb Raider's test place is kept as a save: slot 2, brought back by `tools/remote/savepoint.sh put` with the game closed. The owner's story is in slot 1.

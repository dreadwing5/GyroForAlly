# Status

2027-01-01. Update this when something changes.

## Works

- Tomb Raider's own camera follows the gyro while Lara walks and while she aims. In the pause menu nothing moves. The owner tried it and found it much better than the mouse.
- Everything is in one Decky plugin, from `tools/build.sh`. The owner installed 1.0.0 this way on 2026-12-31.
- All tests. They compare the maths with the first version over 362,000 recorded readings, and run a made-up Deck through the kernel to the camera of a small 32-bit program.

## Not tested

- The plugin with the camera in it. The owner tried the service on its own (`gyro-camera-test`). GitHub still has 1.0.0, which moves a mouse.
- The crosshair, on the Ally. The service tells walking, aiming and menus apart, which we saw in the running game. Not seen yet: does Steam draw it over the game, what does that cost in frames, is it there in cut scenes, and does the aim really land where it was?
- Slowing down while shooting, the dead zone and the pause button, in a game.
- Any device other than the owner's Ally.

## Next

1. The owner's play tests: slow and fast turns, letting go of the trigger, long play without drift, any judder.
2. Slower with zoom. We do not know yet where the game keeps its field of view; the owner has to aim several times while a script reads. Gyro4All slows down by tan(half the angle) / tan(27.5°).
3. The crosshair where the aim will really be: a little right of the middle and above it, more for near things ([how it works](how-it-works.md#tomb-raiders-camera)). It needs the distance to what is there, so look for the function with which the game itself casts a ray (`AGGetTargetUnderReticle` uses what is under its crosshair).
4. Different settings for walking and aiming.
5. Flick stick.
6. Borderlands 2.

## Good to know

- The owner's values for the camera: 2.5 times, always on, smoothing 0.045 s. They are what a new player starts with.
- The Ally is held leaned back by 29° to 64°, so tests must cover a leaned device.
- Tomb Raider's test place is kept as a save: slot 2, brought back by `tools/remote/savepoint.sh put` with the game closed. The owner's story is in slot 1.

# Contributing

Ideas, bugs and pull requests are welcome. For something big, [open an issue](https://github.com/dreadwing5/GyroForAlly/issues) first so we can talk about it.

## Build it

You need Linux with the .NET 10 SDK, gcc, Node and pnpm. This makes the whole plugin, `build/GyroForAlly.zip`:

```sh
tools/build.sh
```

And this runs the tests:

```sh
cd service
dotnet tool restore
GyroForAlly.Tests/Golden/make.sh
dotnet test GyroForAlly.Tests
```

`make.sh` lets the C++ maths of the first version work out the answers that the tests compare with.

## Before you send it

- `dotnet csharpier format .` and `dotnet test GyroForAlly.Tests` pass, and you have tried the change in a game.
- Another game needs two things: a class in `service/GyroForAlly/Cameras/` that finds and turns its camera, like `TombRaiderCamera.cs`, and a file in `games/`, named after its number in Steam, with values to start from. Single-player games only: anti-cheat bans people for changing a game's memory.
- [Gyro4All](https://github.com/gfgerard/Gyro4All) knows many cameras, but its licence is GPL and this one is MIT, so don't copy its code.
- The code follows the rules in [CLAUDE.md](CLAUDE.md). Why things are the way they are is in [docs/decisions.md](docs/decisions.md).
- If AI helped you write it, say so. You are still responsible for what you send.

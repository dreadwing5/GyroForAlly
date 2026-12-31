# Contributing

Ideas, bugs and pull requests are welcome. For something big, [open an issue](https://github.com/dreadwing5/GyroForAlly/issues) first so we can talk about it.

## Build it

The motion service is written in C#. You need Linux, the .NET 10 SDK and gcc.

```sh
cd service
dotnet tool restore
GyroForAlly.Tests/Golden/make.sh
dotnet test GyroForAlly.Tests
dotnet publish GyroForAlly -c Release -o out
```

`make.sh` lets the C++ maths of the first version work out the answers that the tests compare with.

## Before you send it

- `dotnet csharpier format .` and `dotnet test GyroForAlly.Tests` pass, and you have tried the change in a game.
- For another game, add a file to `games/`, named after its number in Steam. Single-player games only: anti-cheat may take a virtual mouse for cheating.
- The code follows the rules in [CLAUDE.md](CLAUDE.md). Why things are the way they are is in [docs/decisions.md](docs/decisions.md).
- If AI helped you write it, say so. You are still responsible for what you send.

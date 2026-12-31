using System.Globalization;

namespace GyroForAlly.Cameras;

/// <summary>gyro-for-ally camera: looks into a running game, to find out whether its camera can be reached.</summary>
static class CameraCommand
{
    static readonly TimeSpan pause = TimeSpan.FromSeconds(0.25);

    public static int Run(string game, string[] rest, TextWriter output, CancellationToken stop)
    {
        if (!int.TryParse(game, CultureInfo.InvariantCulture, out var number) || GameCamera.For(number) is not { } camera)
            throw new FormatException($"no camera known for game {game}");
        switch (rest)
        {
            case []:
                break;
            case ["--turn", var right, var up]:
                output.WriteLine(camera.Turn(Number(right), Number(up)) ? "turned" : "nothing to turn");
                break;
            default:
                throw new FormatException($"unknown option {rest[0]}");
        }
        string? last = null;
        do
        {
            var now = string.Join(" | ", camera.Describe());
            if (now != last)
                output.WriteLine(now.Length > 0 ? now : "no camera");
            last = now;
        } while (!stop.WaitHandle.WaitOne(pause));
        return 0;
    }

    /// <summary>gyro-for-ally mouse: whether the game takes the mouse while Lara walks.</summary>
    public static int RunMouse(string game, string[] rest, TextWriter output)
    {
        if (game != TombRaiderCamera.Game.ToString(CultureInfo.InvariantCulture))
            throw new FormatException($"nothing known about the mouse in game {game}");
        bool? wanted = rest switch
        {
            [] => null,
            ["on"] => true,
            ["off"] => false,
            _ => throw new FormatException($"unknown option {rest[0]}"),
        };
        if (ProcessMemory.Find(TombRaiderCamera.Program) is not { } memory)
        {
            output.WriteLine("the game does not run");
            return 1;
        }
        var mouse = new TombRaiderMouse(memory);
        var done = wanted is not { } on || mouse.Set(on);
        foreach (var line in mouse.Describe())
            output.WriteLine(line);
        return done ? 0 : 1;
    }

    static float Number(string word) =>
        float.TryParse(word, CultureInfo.InvariantCulture, out var value) ? value : throw new FormatException($"not a number: {word}");
}

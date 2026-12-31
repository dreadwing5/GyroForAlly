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
                camera.Turn(0, 0); // NOTE: a turn counts from the camera's first update on
                stop.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(CameraHook.Pause / 2));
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

    static float Number(string word) =>
        float.TryParse(word, CultureInfo.InvariantCulture, out var value) ? value : throw new FormatException($"not a number: {word}");
}

using System.Globalization;

namespace GyroForAlly.Cameras;

/// <summary>gyro-for-ally camera: shows where the camera of a running game looks, and changes nothing.</summary>
static class CameraCommand
{
    static readonly TimeSpan pause = TimeSpan.FromSeconds(0.25);

    public static int Run(string game, TextWriter output, CancellationToken stop)
    {
        if (!int.TryParse(game, CultureInfo.InvariantCulture, out var number) || GameCamera.For(number) is not { } camera)
            throw new FormatException($"no camera known for game {game}");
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
}

using System.Diagnostics;

namespace LinuxGyro;

/// <summary>Pretends that the controller turns, to test the mod without touching the Ally.</summary>
/// <param name="Yaw">Degrees to the right.</param>
/// <param name="Pitch">Degrees up.</param>
sealed record FakeTurn(double Yaw, double Pitch, TimeSpan Duration, bool HoldTrigger, TimeSpan Patience, int Port)
{
    const string Service = "tr2013gyro-dsu.service";
    const int Rate = 250;
    const double Noise = 0.03;

    /// <summary>At rest before the turn, so that the mod can calibrate.</summary>
    const int StillSamples = 3 * Rate;
    const int EndSamples = Rate / 2;

    public int Run(CancellationToken stop)
    {
        var replaces = Port == Dsu.Port && Systemctl("is-active", "--quiet") == 0;
        try
        {
            if (replaces)
                Systemctl("stop");
            return Send(stop) ? 0 : 1;
        }
        finally
        {
            if (replaces && Systemctl("start") != 0)
                Log.Say($"could not start {Service} again");
        }
    }

    bool Send(CancellationToken stop)
    {
        using var subscribers = new Subscribers(Port);
        var id = Dsu.IdFor("fake-gyro");
        var start = Stopwatch.GetTimestamp();
        for (; subscribers.Count == 0; Thread.Sleep(20))
        {
            subscribers.Answer(id);
            if (stop.IsCancellationRequested)
                return false;
            if (Stopwatch.GetElapsedTime(start) < Patience)
                continue;
            Log.Say("the mod does not ask for motion; is the game running with the mod in it?");
            return false;
        }

        start = Stopwatch.GetTimestamp();
        var count = 0;
        foreach (var (pad, sample) in Motion((ulong)Stopwatch.GetElapsedTime(0).TotalMicroseconds))
        {
            if (stop.IsCancellationRequested)
                return false;
            subscribers.Answer(id);
            subscribers.Send(id, pad, sample);
            var wait = TimeSpan.FromSeconds((double)++count / Rate) - Stopwatch.GetElapsedTime(start);
            if (wait > TimeSpan.Zero)
                Thread.Sleep(wait);
        }
        Console.WriteLine(FormattableString.Invariant($"sent yaw {Yaw}, pitch {Pitch} degrees over {Duration.TotalSeconds} s"));
        return true;
    }

    /// <summary>
    /// Rest, turn, rest. The turn eases in and out and has a little noise: the mod takes a perfectly even turn for a controller at rest.
    /// </summary>
    internal IEnumerable<(Pad Pad, Sample Sample)> Motion(ulong begin)
    {
        var random = new Random(1); // NOTE: the same noise on every run
        var up = new Axes(0, 1, 0);
        var turn = (int)Math.Round(Duration.TotalSeconds * Rate);
        for (var i = 0; i < StillSamples + turn + EndSamples; i++)
        {
            var isTurning = i >= StillSamples && i < StillSamples + turn;
            var share = isTurning ? (1 - Math.Cos(2 * Math.PI * (i - StillSamples + 0.5) / turn)) / Duration.TotalSeconds : 0;
            var (x, y) = (Pitch * share, -Yaw * share); // NOTE: y turns to the left
            up = Turned(up, double.DegreesToRadians(x) / Rate, double.DegreesToRadians(y) / Rate);
            var pad = isTurning && HoldTrigger ? new Pad(Buttons.LeftTrigger, LeftTrigger: byte.MaxValue) : default;
            var turning = new Axes(x + Gaussian(random), y + Gaussian(random), Gaussian(random));
            yield return (pad, new(begin + (ulong)i * 1_000_000 / Rate, up, turning));
        }
    }

    static Axes Turned(Axes up, double x, double y)
    {
        var turned = new Axes(up.X - y * up.Z, up.Y + x * up.Z, up.Z + y * up.X - x * up.Y);
        var length = Math.Sqrt(turned.X * turned.X + turned.Y * turned.Y + turned.Z * turned.Z);
        return new(turned.X / length, turned.Y / length, turned.Z / length);
    }

    static double Gaussian(Random random) => Noise * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    static int Systemctl(params string[] words)
    {
        var start = new ProcessStartInfo("systemctl", ["--user", .. words, Service]);
        // NOTE: missing when we come in over SSH.
        start.Environment.TryAdd("XDG_RUNTIME_DIR", $"/run/user/{Linux.UserId}");
        using var process = Process.Start(start)!;
        process.WaitForExit();
        return process.ExitCode;
    }
}

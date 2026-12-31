using System.Diagnostics;

namespace LinuxGyro;

/// <summary>Takes the place of the motion service and sends made-up motion, until it is disposed.</summary>
sealed class FakeController : IDisposable
{
    const string Service = "tr2013gyro-dsu.service";
    const int Rate = 250;

    static readonly byte[] id = Dsu.IdFor("fake-gyro");

    readonly bool replacesService;
    readonly Subscribers subscribers;
    readonly FakeMotion motion = new(Rate);
    readonly CancellationToken stop;
    readonly long start = Stopwatch.GetTimestamp();
    readonly ulong begin = (ulong)Stopwatch.GetElapsedTime(0).TotalMicroseconds;
    long sent;

    public FakeController(int port, CancellationToken stop)
    {
        this.stop = stop;
        replacesService = port == Dsu.Port && Systemctl("is-active", "--quiet") == 0;
        if (replacesService)
            Systemctl("stop");
        try
        {
            subscribers = new(port);
        }
        catch
        {
            BringServiceBack();
            throw;
        }
    }

    public bool WaitForMod(TimeSpan patience)
    {
        for (var from = Stopwatch.GetTimestamp(); Stopwatch.GetElapsedTime(from) < patience && !stop.IsCancellationRequested; Thread.Sleep(20))
        {
            subscribers.Answer(id);
            if (subscribers.Count > 0)
                return true;
        }
        return false;
    }

    public void Rest(TimeSpan time, bool holdTrigger) => Turn(0, 0, time, holdTrigger);

    /// <param name="right">Degrees.</param>
    /// <param name="up">Degrees.</param>
    public void Turn(double right, double up, TimeSpan time, bool holdTrigger)
    {
        var pad = holdTrigger ? new Pad(Buttons.LeftTrigger, LeftTrigger: byte.MaxValue) : default;
        // NOTE: after a pause the clock is far ahead. Go on from now, or the motion would be sent all at once.
        sent = Math.Max(sent, (long)(Stopwatch.GetElapsedTime(start).TotalSeconds * Rate));
        foreach (var (acceleration, turning) in motion.Turn(right, up, time))
        {
            stop.ThrowIfCancellationRequested();
            subscribers.Answer(id);
            subscribers.Send(id, pad, new(begin + (ulong)(sent * 1_000_000 / Rate), acceleration, turning));
            var wait = TimeSpan.FromSeconds((double)++sent / Rate) - Stopwatch.GetElapsedTime(start);
            if (wait > TimeSpan.Zero)
                Thread.Sleep(wait);
        }
    }

    public void Dispose()
    {
        subscribers.Dispose();
        BringServiceBack();
    }

    void BringServiceBack()
    {
        if (replacesService && Systemctl("start") != 0)
            Log.Say($"could not start {Service} again");
    }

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

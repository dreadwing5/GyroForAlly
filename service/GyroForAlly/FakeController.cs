using System.Diagnostics;
using GyroForAlly.Aiming;

namespace GyroForAlly;

/// <summary>Takes the place of the motion service and does the same with made-up motion, until it is disposed.</summary>
sealed class FakeController : IDisposable
{
    const string Service = "gyro-for-ally.service";
    const int Rate = 250;
    const string Device = "fake-gyro";

    static readonly byte[] id = Dsu.IdFor(Device);

    readonly bool replacesService;
    readonly Subscribers subscribers;
    readonly FakeMotion motion = new(Rate);
    readonly CancellationToken stop;
    readonly Aimer aimer;
    bool isOurs;
    readonly long start = Stopwatch.GetTimestamp();
    readonly ulong begin = (ulong)Stopwatch.GetElapsedTime(0).TotalMicroseconds;
    long sent;

    public FakeController(int port, Aimer aimer, CancellationToken stop)
    {
        this.aimer = aimer;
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

    /// <summary>True as soon as the mod asks for motion, or the game in front has settings of its own.</summary>
    public bool WaitForGame(TimeSpan patience)
    {
        for (var from = Stopwatch.GetTimestamp(); Stopwatch.GetElapsedTime(from) < patience && !stop.IsCancellationRequested; Thread.Sleep(20))
        {
            Send(default, new(0, 1, 0), default);
            if (isOurs || subscribers.Count > 0)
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
            Send(pad, acceleration, turning);
            var wait = TimeSpan.FromSeconds((double)sent / Rate) - Stopwatch.GetElapsedTime(start);
            if (wait > TimeSpan.Zero)
                Thread.Sleep(wait);
        }
    }

    void Send(Pad pad, Axes acceleration, Axes turning)
    {
        var sample = new Sample(begin + (ulong)(sent++ * 1_000_000 / Rate), acceleration, turning);
        subscribers.Answer(id);
        isOurs = aimer.TryTake(Device, pad, sample);
        if (!isOurs)
            subscribers.Send(id, pad, sample);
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

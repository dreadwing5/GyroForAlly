using System.Diagnostics;
using System.Net.Sockets;
using GyroForAlly.Aiming;

namespace GyroForAlly;

/// <summary>Takes the place of the motion service and does the same with made-up motion, until it is disposed.</summary>
sealed class FakeController : IDisposable
{
    const int Rate = 250;
    const string Device = "fake-gyro";

    static readonly byte[] id = Dsu.IdFor(Device);
    static readonly TimeSpan timeToEnd = TimeSpan.FromSeconds(1.5);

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
        subscribers = TakeOver(port);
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

    public void Dispose() => subscribers.Dispose();

    /// <summary>The plugin starts it again every two seconds, and that works as soon as we are done with the port.</summary>
    static Subscribers TakeOver(int port)
    {
        foreach (var process in Process.GetProcessesByName("gyro-for-ally"))
            using (process)
                if (port == Dsu.Port && File.ReadAllText($"/proc/{process.Id}/cmdline").Split('\0').Contains("serve"))
                    Linux.End(process.Id);
        for (var from = Stopwatch.GetTimestamp(); ; Thread.Sleep(20))
            try
            {
                return new(port);
            }
            catch (SocketException) when (Stopwatch.GetElapsedTime(from) < timeToEnd) { }
    }
}

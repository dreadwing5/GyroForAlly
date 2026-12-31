using GyroForAlly.Controllers;

namespace GyroForAlly;

/// <summary>
/// Lets a test run only while the owner holds the left trigger and nothing else. It must never take the camera from somebody who plays.
/// </summary>
sealed class CalmHold
{
    const double CalmDegreesPerSecond = 12;
    const int LongestWaitMs = 200;

    /// <summary>Longer than the owner's longest calm aim in recorded play, which was 6 seconds.</summary>
    static readonly TimeSpan timeToStart = TimeSpan.FromSeconds(7);

    ulong? since;

    public bool HasStarted { get; private set; }
    public bool HasEnded { get; private set; }

    public void Look(in Pad pad, in Sample sample)
    {
        // NOTE: the trigger's own button comes and goes near the end of its way, so only the others count.
        var onlyTrigger = pad.LeftTrigger > byte.MaxValue / 2 && (pad.Buttons & ~Buttons.LeftTrigger) == 0;
        if (HasStarted)
        {
            HasEnded |= !onlyTrigger;
            return;
        }
        var (x, y, z) = sample.Turning;
        if (!onlyTrigger || Math.Sqrt(x * x + y * y + z * z) > CalmDegreesPerSecond)
            since = null;
        else
            since ??= sample.Microseconds;
        HasStarted = since is { } start && sample.Microseconds - start >= timeToStart.TotalMicroseconds;
    }

    /// <summary>Waits for a calm hold and returns true. From then on, letting go calls <paramref name="end"/>.</summary>
    public static bool Wait(TimeSpan patience, Action end, CancellationToken stop)
    {
        var found = new Finder().FindNew(new Dictionary<string, Controller>()).ToList();
        var controller = found.OfType<DeckController>().FirstOrDefault() ?? throw new IOException("no controller to watch");
        foreach (var other in found.Where(c => c != controller))
            other.Close();

        var hold = new CalmHold();
        using var started = new ManualResetEventSlim();
        var watching = new Thread(() => Watch(controller, hold, started, end, stop)) { IsBackground = true };
        watching.Start();
        return started.Wait(patience, stop) && !hold.HasEnded;
    }

    static void Watch(DeckController controller, CalmHold hold, ManualResetEventSlim started, Action end, CancellationToken stop)
    {
        Linux.Watch[] watches = [new() { Handle = controller.Handles[0], Wanted = Linux.Readable }];
        var samples = new List<Sample>();
        try
        {
            while (!stop.IsCancellationRequested && !hold.HasEnded)
            {
                Linux.Wait(watches, LongestWaitMs);
                samples.Clear();
                controller.Read(watches[0].Handle, samples);
                foreach (var sample in samples)
                    hold.Look(controller.Pad, sample);
                if (hold.HasStarted && !started.IsSet)
                    started.Set();
            }
        }
        catch (IOException)
        {
            // NOTE: the controller is gone, so nobody holds it.
        }
        end();
    }
}

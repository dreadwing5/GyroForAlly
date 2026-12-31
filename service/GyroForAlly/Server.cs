using System.Diagnostics;
using GyroForAlly.Aiming;
using GyroForAlly.Controllers;

namespace GyroForAlly;

/// <summary>Reads all controllers and aims with the one that was used last.</summary>
sealed class Server(Aimer aimer, Finder? finder = null)
{
    const int LongestWaitMs = 500;

    static readonly TimeSpan betweenLooks = TimeSpan.FromSeconds(2);

    readonly Dictionary<string, Controller> controllers = [];
    readonly Finder finder = finder ?? new();
    readonly List<Sample> samples = [];
    Controller? active;
    long lastSample;

    public void Run(CancellationToken stop)
    {
        Log.Say("listening to the controls"); // NOTE: main.py waits for the first word
        long? lastLook = null;
        Linux.Watch[] watches = [];
        while (!stop.IsCancellationRequested)
        {
            if (lastLook is not { } look || Stopwatch.GetElapsedTime(look) >= betweenLooks)
            {
                lastLook = Stopwatch.GetTimestamp();
                foreach (var found in finder.FindNew(controllers).ToList())
                    controllers[found.Device] = found;
                watches = Watches();
            }

            Linux.Wait(watches, LongestWaitMs);
            if (Stopwatch.GetElapsedTime(lastSample).TotalMilliseconds > LongestWaitMs)
                aimer.Rest();
            var gone = controllers.Values.Where(c => !TryServe(c, watches)).ToList();
            foreach (var controller in gone)
                Drop(controller);
            if (gone.Count > 0)
                watches = Watches();
        }
        foreach (var controller in controllers.Values)
            controller.Close();
    }

    /// <summary>False when the controller is gone.</summary>
    bool TryServe(Controller controller, Linux.Watch[] watches)
    {
        foreach (var handle in controller.Handles)
        {
            if (Array.Find(watches, w => w.Handle == handle).Happened == 0)
                continue;
            samples.Clear();
            try
            {
                controller.Read(handle, samples);
            }
            catch (IOException)
            {
                return false;
            }

            if (controller != active && (controller.WasPressed || (active is null && samples.Count > 0)))
            {
                active = controller;
                Log.Say($"in use: {controller.Name}");
            }
            controller.WasPressed = false;
            if (controller != active)
                continue;
            if (samples.Count > 0)
                lastSample = Stopwatch.GetTimestamp();
            foreach (var sample in samples)
                aimer.Take(controller.Device, controller.Pad, sample);
        }
        return true;
    }

    void Drop(Controller controller)
    {
        Log.Say($"{controller.Name} is gone");
        controller.Close();
        controllers.Remove(controller.Device);
        if (active == controller)
            active = null;
    }

    Linux.Watch[] Watches() => [.. controllers.Values.SelectMany(c => c.Handles).Select(h => new Linux.Watch { Handle = h, Wanted = Linux.Readable })];
}

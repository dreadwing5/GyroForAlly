using System.Diagnostics;
using GyroForAlly.Aiming;
using GyroForAlly.Controllers;

namespace GyroForAlly;

/// <summary>
/// Aims with the controller that was used last in the games that have settings. In all others it sends the motion to every program that asks.
/// </summary>
sealed class Server(int port, Aimer aimer)
{
    const int LongestWaitMs = 500;

    static readonly TimeSpan betweenLooks = TimeSpan.FromSeconds(2);

    readonly Dictionary<string, Controller> controllers = [];
    readonly Finder finder = new();
    readonly List<Sample> samples = [];
    Controller? active;

    public void Run(CancellationToken stop)
    {
        using var subscribers = new Subscribers(port);
        Log.Say($"listening on 127.0.0.1:{port}");
        long? lastLook = null;
        Linux.Watch[] watches = [];
        while (!stop.IsCancellationRequested)
        {
            if (lastLook is not { } look || Stopwatch.GetElapsedTime(look) >= betweenLooks)
            {
                lastLook = Stopwatch.GetTimestamp();
                foreach (var found in finder.FindNew(controllers).ToList())
                    controllers[found.Device] = found;
                watches = Watches(subscribers.Handle);
            }

            Linux.Wait(watches, LongestWaitMs);
            if (watches[0].Happened != 0)
                subscribers.Answer(active?.Id);

            var gone = controllers.Values.Where(c => !TryServe(c, watches, subscribers)).ToList();
            foreach (var controller in gone)
                Drop(controller);
            if (gone.Count > 0)
                watches = Watches(subscribers.Handle);

            foreach (var controller in controllers.Values)
                controller.KeepAwake();
        }
        foreach (var controller in controllers.Values)
            controller.Close();
    }

    /// <summary>False when the controller is gone.</summary>
    bool TryServe(Controller controller, Linux.Watch[] watches, Subscribers subscribers)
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
            foreach (var sample in samples)
                if (!aimer.TryTake(controller.Device, controller.Pad, sample))
                    subscribers.Send(controller.Id, controller.Pad, sample);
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

    Linux.Watch[] Watches(int socket) =>
        [.. controllers.Values.SelectMany(c => c.Handles).Prepend(socket).Select(h => new Linux.Watch { Handle = h, Wanted = Linux.Readable })];
}

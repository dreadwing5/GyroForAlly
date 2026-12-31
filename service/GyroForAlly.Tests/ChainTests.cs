using System.Buffers.Binary;
using System.Diagnostics;
using GyroForAlly.Aiming;
using GyroForAlly.Controllers;
using Xunit.Abstractions;

namespace GyroForAlly.Tests;

/// <summary>The whole way through the kernel: the reports of a made-up Deck in, the movement of the made-up mouse out.</summary>
public sealed class ChainTests(ITestOutputHelper output)
{
    const int Game = 1;
    const int Rate = 250;

    /// <summary>The mouse says it is Valve's, because Steam's udev rules let the owner read its devices.</summary>
    const ushort Valve = 0x28DE;

    [VirtualDevicesFact]
    public void MotionComesOutAsMouseMovement()
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        File.WriteAllText(
            Path.Combine(folder, $"{Game}.ini"),
            "[Gyro]\nSensitivity=2\nVerticalScale=1\n[Button]\nMode=Always\n[Output]\nMouseCountsPerDegree=10"
        );
        using var stop = new CancellationTokenSource();
        using var deck = new VirtualDeck();
        using var aimer = new Aimer(() => Game, new(folder), () => new(Valve));
        var server = Task.Run(() => new Server(0, aimer, deck.Finder).Run(stop.Token));
        try
        {
            var motion = new FakeMotion(Rate);
            var delays = new List<double>();
            // NOTE: at rest the mouse appears but does not move. Take it over then, or the test would move the owner's pointer.
            Send(motion.Turn(0, 0, TimeSpan.FromSeconds(3)), null);
            using var mouse = new GrabbedMouse();
            Send(motion.Turn(30, 0, TimeSpan.FromSeconds(1)), mouse);
            Send(motion.Turn(0, 0, TimeSpan.FromSeconds(0.5)), mouse);
            Assert.InRange(mouse.Right, 585, 610);
            Assert.InRange(mouse.Down, -8, 8);
            Send(motion.Turn(-30, 10, TimeSpan.FromSeconds(1)), mouse);
            Send(motion.Turn(0, 0, TimeSpan.FromSeconds(0.5)), mouse);
            Assert.InRange(mouse.Right, -15, 15);
            Assert.InRange(mouse.Down, -210, -180);

            delays.Sort();
            output.WriteLine(
                $"{delays.Count} movements, delay in the middle {delays[delays.Count / 2]:0.000} ms, 99 of 100 under {delays[delays.Count * 99 / 100]:0.000} ms"
            );
            Assert.True(delays[delays.Count / 2] < 1, $"{delays[delays.Count / 2]} ms is too slow");

            void Send(IEnumerable<(Axes Acceleration, Axes Turning)> turn, GrabbedMouse? mouse)
            {
                var begin = Stopwatch.GetTimestamp();
                var count = 0;
                foreach (var (acceleration, turning) in turn)
                {
                    var start = Stopwatch.GetTimestamp();
                    deck.Send(acceleration, turning);
                    if (mouse?.Read(TimeSpan.FromSeconds(1.0 / Rate)) == true)
                        delays.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    // NOTE: a sleep is only good to a millisecond, and a turn that is played too fast is a smaller turn.
                    var due = TimeSpan.FromSeconds(++count / (double)Rate);
                    while (Stopwatch.GetElapsedTime(begin) < due)
                        Thread.Sleep(due - Stopwatch.GetElapsedTime(begin) > TimeSpan.FromMilliseconds(2) ? 1 : 0);
                }
            }
        }
        finally
        {
            stop.Cancel();
            server.Wait(TimeSpan.FromSeconds(2));
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Reads the made-up mouse in a way that nobody else gets its movement.</summary>
    sealed class GrabbedMouse : IDisposable
    {
        const uint Grab = 0x40044590;
        const ushort Movement = 2;

        readonly int handle;

        public GrabbedMouse()
        {
            var name = Directory
                .GetDirectories("/sys/devices/virtual/input", "input*")
                .Single(d =>
                    File.ReadAllText(Path.Combine(d, "name")).Trim() == "GyroForAlly Mouse" && File.ReadAllText(Path.Combine(d, "id/vendor")).Trim() == "28de"
                );
            handle = Linux.OpenToRead("/dev/input/" + Path.GetFileName(Directory.GetDirectories(name, "event*").Single()));
            Linux.Tell(handle, Grab, 1);
        }

        public int Right { get; private set; }
        public int Down { get; private set; }

        /// <summary>True when it moved in time.</summary>
        public bool Read(TimeSpan patience)
        {
            Linux.Watch[] watches = [new() { Handle = handle, Wanted = Linux.Readable }];
            Linux.Wait(watches, (int)patience.TotalMilliseconds);
            Span<byte> data = stackalloc byte[InputEvent.Length * 32];
            data = data[..Linux.Read(handle, data)];
            var moved = data.Length > 0;
            for (; data.Length > 0; data = data[InputEvent.Length..])
            {
                var item = new InputEvent(data);
                if (item.Kind == Movement && item.Code == 0)
                    Right += item.Value;
                if (item.Kind == Movement && item.Code == 1)
                    Down += item.Value;
            }
            return moved;
        }

        public void Dispose() => Linux.Close(handle);
    }
}

/// <summary>The motion reports of a Steam Deck, through a pipe that stands where its device would be.</summary>
sealed class VirtualDeck : IDisposable
{
    /// <summary>As long as the service reads at once, so that two reports never come together.</summary>
    const int ReportLength = 128;
    const double CountsPerG = 16384;
    const double CountsPerDegree = 16.384;

    readonly string folder = Directory.CreateTempSubdirectory("gyro-for-ally-deck-").FullName;
    readonly string pipe;
    int? handle;

    public VirtualDeck()
    {
        var device = Directory.CreateDirectory(Path.Combine(folder, "list/hidraw9/device")).FullName;
        File.WriteAllText(Path.Combine(device, "uevent"), "DRIVER=hid-steam\nHID_ID=0003:000028DE:00001205\nHID_NAME=Test Deck\n");
        pipe = Path.Combine(folder, "hidraw9");
        Process.Start("mkfifo", [pipe]).WaitForExit();
        Finder = new(Path.Combine(folder, "list"), folder);
    }

    public Finder Finder { get; }

    public void Send(Axes acceleration, Axes turning)
    {
        handle ??= Linux.OpenToWrite(pipe); // NOTE: waits until the service has found it
        var report = new byte[ReportLength];
        report[0] = 1;
        report[2] = 9;
        Put(24, acceleration.X * CountsPerG);
        Put(26, -acceleration.Z * CountsPerG);
        Put(28, acceleration.Y * CountsPerG);
        Put(30, turning.X * CountsPerDegree);
        Put(32, -turning.Z * CountsPerDegree);
        Put(34, turning.Y * CountsPerDegree);
        Linux.Write(handle.Value, report);

        void Put(int place, double value) => BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(place), (short)Math.Round(value));
    }

    public void Dispose()
    {
        if (handle is { } open)
            Linux.Close(open);
        Directory.Delete(folder, recursive: true);
    }
}

sealed class VirtualDevicesFactAttribute : FactAttribute
{
    public VirtualDevicesFactAttribute()
    {
        try
        {
            Linux.Close(Linux.OpenToWrite("/dev/uinput"));
            if (!File.Exists("/usr/lib/udev/rules.d/60-steam-input.rules") && !File.Exists("/usr/lib/udev/rules.d/70-steam-input.rules"))
                Skip = "needs Steam's udev rules";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Skip = e.Message;
        }
    }
}

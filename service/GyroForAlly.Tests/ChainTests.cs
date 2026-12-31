using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using GyroForAlly.Aiming;
using GyroForAlly.Controllers;
using Xunit.Abstractions;

namespace GyroForAlly.Tests;

/// <summary>The whole way through the kernel: a made-up motion sensor in, the movement of the made-up mouse out.</summary>
public sealed class ChainTests(ITestOutputHelper output)
{
    const int Game = 1;
    const int Rate = 250;

    [VirtualDevicesFact]
    public void MotionComesOutAsMouseMovement()
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        File.WriteAllText(
            Path.Combine(folder, $"{Game}.ini"),
            "[Gyro]\nSensitivity=2\nVerticalScale=1\n[Button]\nMode=Always\n[Output]\nMouseCountsPerDegree=10"
        );
        using var stop = new CancellationTokenSource();
        using var sensor = new VirtualSensor();
        using var aimer = new Aimer(() => Game, new(folder), () => new(VirtualSensor.Vendor));
        var server = Task.Run(() => new Server(0, aimer).Run(stop.Token));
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
                    sensor.Send(acceleration, turning);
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

/// <summary>A motion sensor that exists only in software, like the one the kernel shows for a gamepad.</summary>
sealed class VirtualSensor : IDisposable
{
    /// <summary>Valve's, because Steam's udev rules let the owner read its devices.</summary>
    public const ushort Vendor = 0x28DE;

    const uint Create = 0x5501;
    const uint Destroy = 0x5502;
    const uint Setup = 0x405C5503;
    const uint SetupAxis = 0x401C5504;
    const uint AllowKind = 0x40045564;
    const uint AllowAxis = 0x40045567;
    const uint AllowProperty = 0x4004556E;
    const int Accelerometer = 6;
    const int CountsPerG = 4096;
    const int CountsPerDegree = 16;

    readonly int handle = Linux.OpenToWrite("/dev/uinput");

    public VirtualSensor()
    {
        Linux.Tell(handle, AllowKind, InputEvent.Axis);
        Linux.Tell(handle, AllowProperty, Accelerometer);
        for (ushort axis = 0; axis < SensorEvents.AxisCount; axis++)
        {
            Linux.Tell(handle, AllowAxis, axis);
            var data = new byte[28];
            BinaryPrimitives.WriteUInt16LittleEndian(data, axis);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), -32768);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(12), 32767);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(24), axis < 3 ? CountsPerG : CountsPerDegree);
            Linux.Ask(handle, SetupAxis, data);
        }
        var setup = new byte[92];
        BinaryPrimitives.WriteUInt16LittleEndian(setup, 6);
        BinaryPrimitives.WriteUInt16LittleEndian(setup.AsSpan(2), Vendor);
        Encoding.ASCII.GetBytes("GyroForAlly Test Sensor", setup.AsSpan(8));
        Linux.Ask(handle, Setup, setup);
        Linux.Tell(handle, Create, 0);
        Thread.Sleep(500); // NOTE: until udev has set who may read it
    }

    public void Send(Axes acceleration, Axes turning)
    {
        double[] values =
        [
            acceleration.X * CountsPerG,
            acceleration.Y * CountsPerG,
            acceleration.Z * CountsPerG,
            turning.X * CountsPerDegree,
            turning.Y * CountsPerDegree,
            turning.Z * CountsPerDegree,
        ];
        var events = new byte[(values.Length + 1) * InputEvent.Length];
        for (var axis = 0; axis < values.Length; axis++)
        {
            var place = events.AsSpan(axis * InputEvent.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(place[16..], InputEvent.Axis);
            BinaryPrimitives.WriteUInt16LittleEndian(place[18..], (ushort)axis);
            BinaryPrimitives.WriteInt32LittleEndian(place[20..], (int)Math.Round(values[axis]));
        }
        Linux.Write(handle, events);
    }

    public void Dispose()
    {
        Linux.Tell(handle, Destroy, 0);
        Linux.Close(handle);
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

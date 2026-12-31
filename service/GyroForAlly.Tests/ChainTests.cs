using System.Buffers.Binary;
using System.Diagnostics;
using GyroForAlly.Aiming;
using GyroForAlly.Controllers;
using Xunit.Abstractions;

namespace GyroForAlly.Tests;

/// <summary>The whole way: the reports of a made-up Deck in, the camera of a small running game out.</summary>
public sealed class ChainTests(ITestOutputHelper output)
{
    const int Rate = 250;

    [WithTinyGame]
    public void MotionTurnsTheCamera()
    {
        var folder = Directory.CreateTempSubdirectory("gyro-for-ally-").FullName;
        File.WriteAllText(Path.Combine(folder, "7.ini"), "[Gyro]\nSensitivity=2\nVerticalScale=1\n[Button]\nMode=Always");
        using var stop = new CancellationTokenSource();
        using var game = new TinyGame();
        using var deck = new VirtualDeck();
        var server = Task.Run(() => new Server(new(() => 7, new(folder), _ => game.Camera()), deck.Finder).Run(stop.Token));
        try
        {
            var motion = new FakeMotion(Rate);
            var delays = new List<double>();
            Play(motion.Turn(0, 0, TimeSpan.FromSeconds(3)));
            delays.Clear();
            Play(motion.Turn(30, 0, TimeSpan.FromSeconds(1)));
            Play(motion.Turn(0, 0, TimeSpan.FromSeconds(0.5)));
            var (yaw, pitch, _) = game.Update(0);
            Assert.InRange(float.RadiansToDegrees(yaw), -61, -58.5);
            Assert.InRange(float.RadiansToDegrees(pitch), -0.8, 0.8);
            Play(motion.Turn(-30, 10, TimeSpan.FromSeconds(1)));
            Play(motion.Turn(0, 0, TimeSpan.FromSeconds(0.5)));
            (yaw, pitch, _) = game.Update(0);
            Assert.InRange(float.RadiansToDegrees(yaw), -1.5, 1.5);
            Assert.InRange(float.RadiansToDegrees(pitch), -21, -18);

            delays.Sort();
            output.WriteLine($"delay in the middle {delays[delays.Count / 2]:0.000} ms, 99 of 100 under {delays[delays.Count * 99 / 100]:0.000} ms");
            Assert.True(delays[delays.Count / 2] < 1, $"{delays[delays.Count / 2]} ms is too slow");

            void Play(IEnumerable<(Axes Acceleration, Axes Turning)> turn)
            {
                var begin = Stopwatch.GetTimestamp();
                var count = 0;
                foreach (var (acceleration, turning) in turn)
                {
                    var before = game.Total;
                    var start = Stopwatch.GetTimestamp();
                    deck.Send(acceleration, turning);
                    var due = TimeSpan.FromSeconds(++count / (double)Rate);
                    while (game.Total == before && Stopwatch.GetElapsedTime(begin) < due) { }
                    if (game.Total != before)
                        delays.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    if (count % 4 == 0)
                        game.Update(0);
                    // NOTE: a sleep is only good to a millisecond, and a turn that is played too fast is a smaller turn.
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
    FileStream? stream;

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
        stream ??= new(pipe, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0); // NOTE: waits until the service has found it
        var report = new byte[ReportLength];
        report[0] = 1;
        report[2] = 9;
        Put(24, acceleration.X * CountsPerG);
        Put(26, -acceleration.Z * CountsPerG);
        Put(28, acceleration.Y * CountsPerG);
        Put(30, turning.X * CountsPerDegree);
        Put(32, -turning.Z * CountsPerDegree);
        Put(34, turning.Y * CountsPerDegree);
        stream.Write(report);

        void Put(int place, double value) => BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(place), (short)Math.Round(value));
    }

    public void Dispose()
    {
        stream?.Dispose();
        Directory.Delete(folder, recursive: true);
    }
}

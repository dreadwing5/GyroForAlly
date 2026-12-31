using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GyroForAlly.Aiming;
using GyroForAlly.Controllers;

namespace GyroForAlly.Tests;

/// <summary>The aiming must feel like the first version, a mod. Golden/make.sh wrote down what the mod's own C++ makes of the same motion.</summary>
public sealed class AimTests
{
    static readonly GameSettings plain = new()
    {
        Sensitivity = 4.8f,
        AccelSensitivity = 4.8f,
        Mode = GyroMode.Always,
    };

    static readonly GameSettings accelerated = plain with { Sensitivity = 2, AccelSensitivity = 5, AccelLowSpeed = 5, AccelHighSpeed = 60 };

    [Fact]
    public void TurnsLikeTheMod() => Compare(Path.Combine(AppContext.BaseDirectory, "Golden", "made-up.bin"), 4000);

    [RecordingsFact]
    public void TurnsLikeTheModInRealPlay()
    {
        foreach (var file in Directory.GetFiles(RecordingsFactAttribute.Folder, "*.golden"))
            Compare(file, 100_000);
    }

    [RecordingsFact]
    public void ReadsRealPlayLikeTheMod()
    {
        foreach (var file in Directory.GetFiles(RecordingsFactAttribute.Folder, "*.golden"))
        {
            var golden = Entries(file);
            var recording = File.ReadAllBytes(Path.ChangeExtension(file, ".bin")).AsSpan();
            var count = 0;
            for (; recording.Length >= Recorder.EntryLength; recording = recording[Recorder.EntryLength..])
            {
                var time = BitConverter.ToUInt64(recording);
                if (!DeckController.TryDecode(recording[sizeof(ulong)..Recorder.EntryLength], time, out _, out var sample))
                    continue;
                ref readonly var entry = ref golden[count++];
                Assert.Equal(entry.Microseconds, sample.Microseconds);
                Assert.Equal(entry.Turning, new((float)sample.Turning.X, (float)sample.Turning.Y, (float)sample.Turning.Z));
                Assert.Equal(entry.Acceleration, new((float)sample.Acceleration.X, (float)sample.Acceleration.Y, (float)sample.Acceleration.Z));
            }
            Assert.Equal(golden.Length, count);
        }
    }

    static void Compare(string file, int fewest)
    {
        var entries = Entries(file);
        Assert.True(entries.Length >= fewest);
        var motion = new Motion();
        var (first, second) = (new Counts(10), new Counts(19.3f));
        var (firstCamera, secondCamera) = (new Aim(), new Aim());
        var (firstMoved, secondMoved) = (default(Moved), default(Moved));
        for (var i = 0; i < entries.Length; i++)
        {
            ref readonly var entry = ref entries[i];
            var seconds = motion.Take(new(entry.Microseconds, ToAxes(entry.Acceleration), ToAxes(entry.Turning)));
            if (seconds > 0)
            {
                var turning = motion.PlayerSpace(plain.YawRelaxFactor);
                Near(entry.PlayerSpace, turning, i);
                Near(entry.Plain, firstCamera.Camera(turning, seconds, plain), i);
                Near(entry.Accelerated, secondCamera.Camera(turning, seconds, accelerated), i);
                firstMoved += first.Take(motion, default, seconds, plain);
                secondMoved += second.Take(motion, default, seconds, accelerated);
            }
            Assert.Equal(entry.Confidence, motion.Confidence, 0.001f);
            Near(entry.PlainMoved, firstMoved, i);
            Near(entry.AcceleratedMoved, secondMoved, i);
        }
    }

    static void Near(Vector2 expected, Vector2 actual, int at)
    {
        // NOTE: Windows, C++ and .NET round the last digit differently.
        var allowed = 0.002f + expected.Length() * 0.0005f;
        Assert.True((expected - actual).Length() <= allowed, $"entry {at}: {actual} instead of {expected}");
    }

    static void Near(Moved expected, Moved actual, int at) =>
        Assert.True(Math.Abs(expected.Right - actual.Right) <= 2 && Math.Abs(expected.Down - actual.Down) <= 2, $"entry {at}: {actual} instead of {expected}");

    static ReadOnlySpan<Entry> Entries(string file)
    {
        Assert.Equal(76, Unsafe.SizeOf<Entry>());
        return MemoryMarshal.Cast<byte, Entry>(File.ReadAllBytes(file));
    }

    static Axes ToAxes(Vector3 value) => new(value.X, value.Y, value.Z);

    readonly record struct Moved(int Right, int Down)
    {
        public static Moved operator +(Moved a, (int Right, int Down) b) => new(a.Right + b.Right, a.Down + b.Down);
    }

    /// <summary>As golden.cpp writes it.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    readonly struct Entry
    {
        public readonly ulong Microseconds;
        public readonly Vector3 Acceleration;
        public readonly Vector3 Turning;
        public readonly Vector2 PlayerSpace;
        public readonly Vector2 Plain;
        public readonly Vector2 Accelerated;
        public readonly Moved PlainMoved;
        public readonly Moved AcceleratedMoved;
        public readonly float Confidence;
    }
}

/// <summary>The first version moved a mouse, so its answers are whole counts of a mouse.</summary>
sealed class Counts(float perDegree)
{
    readonly Aim aim = new();
    Vector2 rest;

    public (int Right, int Down) Take(Motion motion, Pad pad, float seconds, GameSettings settings)
    {
        if (aim.Turn(motion, pad, seconds, settings) is not { } turn)
        {
            rest = default;
            return default;
        }
        rest += new Vector2(turn.X, -turn.Y) * perDegree;
        var (right, down) = ((int)rest.X, (int)rest.Y);
        rest -= new Vector2(right, down);
        return (right, down);
    }
}

/// <summary>Needs the mod's answers to the owner's recorded play. They are too large for git, and Golden/make.sh makes them.</summary>
sealed class RecordingsFactAttribute : FactAttribute
{
    public static readonly string Folder = Path.Combine(SourceFolder(), "..", "..", "recordings");

    public RecordingsFactAttribute()
    {
        if (!Directory.Exists(Folder) || Directory.GetFiles(Folder, "*.golden").Length == 0)
            Skip = "run Golden/make.sh once to compare with the owner's recorded play";
    }

    static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

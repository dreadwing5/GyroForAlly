using System.Buffers.Binary;
using System.Diagnostics;

namespace GyroForAlly.Controllers;

/// <summary>A Steam Deck, or the ROG Ally, whose controls InputPlumber shows as a Steam Deck.</summary>
/// <param name="isInputPlumbers">Not a real Deck, but the pad of the same kind that InputPlumber makes.</param>
sealed class DeckController(string device, string name, bool isInputPlumbers) : Controller(device, name)
{
    const double DegreesPerCount = 2000.0 / 32768;
    const double DeckGravityPerCount = 2.0 / 32768;
    const double StandardGravity = 9.80665;
    const double SmallestDeckLength = 1000;

    /// <summary>InputPlumber before 0.82 sends 12 counts for a degree per second, not the 16.384 of a Deck. A game's settings are in true degrees.</summary>
    const double OldTurningScale = 32768.0 / 2000 / 12;

    const int FullTrigger = 32767;
    const int ShortestReport = 48;
    const int LongestReport = 128;

    static readonly (uint Bit, Buttons Button)[] buttonBits =
    [
        (0x00000001, Buttons.RightTrigger),
        (0x00000002, Buttons.LeftTrigger),
        (0x00000004, Buttons.RightShoulder),
        (0x00000008, Buttons.LeftShoulder),
        (0x00000010, Buttons.North),
        (0x00000020, Buttons.East),
        (0x00000040, Buttons.West),
        (0x00000080, Buttons.South),
        (0x00000100, Buttons.Up),
        (0x00000200, Buttons.Right),
        (0x00000400, Buttons.Left),
        (0x00000800, Buttons.Down),
        (0x00001000, Buttons.View),
        (0x00002000, Buttons.Home),
        (0x00004000, Buttons.Menu),
        (0x00008000, Buttons.LeftBack),
        (0x00010000, Buttons.RightBack),
        (0x00400000, Buttons.LeftStick),
        (0x04000000, Buttons.RightStick),
    ];

    static readonly (uint Bit, Buttons Button)[] upperBackBits = [(0x200, Buttons.LeftBack), (0x400, Buttons.RightBack)];

    readonly int handle = Linux.OpenToRead(device);

    public override IReadOnlyList<int> Handles => [handle];

    public override void Read(int _, List<Sample> samples)
    {
        Span<byte> report = stackalloc byte[LongestReport];
        while (Linux.Read(handle, report) is > 0 and var length)
        {
            var now = (ulong)Stopwatch.GetElapsedTime(0).TotalMicroseconds;
            if (!TryDecode(report[..length], now, out var pad, out var sample))
                continue;
            Pad = pad;
            samples.Add(isInputPlumbers ? Corrected(report[..length], sample) : sample);
        }
    }

    internal static bool TryDecode(ReadOnlySpan<byte> report, ulong microseconds, out Pad pad, out Sample sample)
    {
        (pad, sample) = (default, default);
        if (report.Length < ShortestReport || report[0] != 1 || report[2] != 9)
            return false;

        var buttons =
            Pick(BinaryPrimitives.ReadUInt32LittleEndian(report[8..]), buttonBits) | Pick(BinaryPrimitives.ReadUInt32LittleEndian(report[12..]), upperBackBits);
        var left = Trigger(report[44..]);
        var right = Trigger(report[46..]);
        if (left > Pad.TriggerPulled)
            buttons |= Buttons.LeftTrigger;
        if (right > Pad.TriggerPulled)
            buttons |= Buttons.RightTrigger;
        pad = new(buttons, left, right);

        int ax = Short(report[24..]);
        int ay = Short(report[26..]);
        int az = Short(report[28..]);
        var gravity = HasOldUnits(report) ? 1 / StandardGravity : DeckGravityPerCount;
        sample = new(
            microseconds,
            new(ax * gravity, az * gravity, -ay * gravity),
            new(Short(report[30..]) * DegreesPerCount, Short(report[34..]) * DegreesPerCount, -Short(report[32..]) * DegreesPerCount)
        );
        return true;
    }

    /// <summary>InputPlumber before 0.82 sends whole m/s² for gravity, a Deck counts of 1/16384 g.</summary>
    internal static bool HasOldUnits(ReadOnlySpan<byte> report)
    {
        double x = Short(report[24..]);
        double y = Short(report[26..]);
        double z = Short(report[28..]);
        return Math.Sqrt(x * x + y * y + z * z) <= SmallestDeckLength;
    }

    /// <summary>
    /// Old versions of InputPlumber send other units, and 0.86 turns the Y axis of both sensors round, which makes a left-handed system of it:
    /// tipping the device then turns gravity the wrong way. Versions from 0.82 to 0.85 have neither fault and cannot be told from 0.86.
    /// </summary>
    internal static Sample Corrected(ReadOnlySpan<byte> report, Sample sample)
    {
        var (x, y, z) = sample.Turning;
        if (HasOldUnits(report))
            return sample with { Turning = new(x * OldTurningScale, y * OldTurningScale, z * OldTurningScale) };
        return sample with { Turning = new(x, y, -z), Acceleration = sample.Acceleration with { Z = -sample.Acceleration.Z } };
    }

    static Buttons Pick(uint held, (uint Bit, Buttons Button)[] bits)
    {
        var buttons = Buttons.None;
        foreach (var (bit, button) in bits)
            if ((held & bit) != 0)
                buttons |= button;
        return buttons;
    }

    static byte Trigger(ReadOnlySpan<byte> place) =>
        (byte)Math.Min(byte.MaxValue, BinaryPrimitives.ReadUInt16LittleEndian(place) * byte.MaxValue / FullTrigger);

    static short Short(ReadOnlySpan<byte> place) => BinaryPrimitives.ReadInt16LittleEndian(place);
}

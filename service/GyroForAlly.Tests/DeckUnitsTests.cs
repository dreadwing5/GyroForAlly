using System.Buffers.Binary;
using GyroForAlly.Controllers;

namespace GyroForAlly.Tests;

/// <summary>The Ally's controls come through InputPlumber, which changed its units in 0.82. The hand must not feel that.</summary>
public sealed class DeckUnitsTests
{
    [Theory]
    [InlineData(0, 0, 10, true)]
    [InlineData(-27, 16, 32, true)]
    [InlineData(0, 0, 16384, false)]
    [InlineData(0, -8000, 14000, false)]
    public void TellsTheUnitsApart(short x, short y, short z, bool old) => Assert.Equal(old, DeckController.HasOldUnits(Report(x, y, z, 0)));

    [Fact]
    public void ReadsTheSameTurnFromBothUnits()
    {
        const double degreesPerSecond = 100;
        var before = Turning(Report(0, 0, 10, (short)(degreesPerSecond * 12)));
        var after = Turning(Report(0, 0, 16384, (short)(degreesPerSecond * 32768 / 2000)));
        Assert.Equal(degreesPerSecond, before, 0.1);
        Assert.Equal(degreesPerSecond, after, 0.1);
    }

    [Fact]
    public void TurnsTheFlippedAxisBack()
    {
        // The same pose and movement, as InputPlumber 0.81 and 0.86 send them: whole m/s² and counts, and Y the other way round.
        var before = Report(0, 5, 9, 0);
        var after = Report(0, -8192, 14746, 0);
        BinaryPrimitives.WriteInt16LittleEndian(before.AsSpan(32), 1200);
        BinaryPrimitives.WriteInt16LittleEndian(after.AsSpan(32), -1638);

        var (old, now) = (Read(before), Read(after));
        Assert.Equal(old.Turning.Z, now.Turning.Z, 0.1);
        Assert.Equal(old.Acceleration.Y, now.Acceleration.Y, 0.05);
        Assert.Equal(old.Acceleration.Z, now.Acceleration.Z, 0.05);
    }

    static double Turning(byte[] report) => Read(report).Turning.X;

    static Sample Read(byte[] report)
    {
        Assert.True(DeckController.TryDecode(report, 0, out _, out var sample));
        return DeckController.Corrected(report, sample);
    }

    static byte[] Report(short x, short y, short z, short turning)
    {
        var report = new byte[64];
        (report[0], report[2]) = (1, 9);
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(24), x);
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(26), y);
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(28), z);
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(30), turning);
        return report;
    }
}

using System.Buffers.Binary;
using GyroForAlly.Controllers;

namespace GyroForAlly.Tests;

/// <summary>
/// The file holds real reports of the Ally and random ones, each with the network packet that the first version of the service, in Python, made of it.
/// </summary>
public sealed class RecordedTests
{
    const int ReportLength = 64;
    const int PacketLength = 100;

    [Fact]
    public void ReadsReportsLikeTheFirstVersion()
    {
        ReadOnlySpan<byte> data = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Recorded", "deck.bin"));
        var count = 0;
        for (; data.Length > 0; data = data[(ReportLength + PacketLength)..], count++)
        {
            Assert.True(DeckController.TryDecode(data[..ReportLength], 0, out var pad, out var sample));
            var packet = data.Slice(ReportLength, PacketLength);
            Assert.Equal((Buttons)BinaryPrimitives.ReadUInt32LittleEndian(packet[36..]), pad.Buttons);
            Assert.Equal((packet[54], packet[55]), (pad.RightTrigger, pad.LeftTrigger));
            Same(packet[76..], sample.Acceleration);
            Same(packet[88..], sample.Turning);
        }
        Assert.Equal(600, count);
    }

    static void Same(ReadOnlySpan<byte> expected, Axes axes)
    {
        Assert.Equal(BinaryPrimitives.ReadSingleLittleEndian(expected), (float)axes.X);
        Assert.Equal(BinaryPrimitives.ReadSingleLittleEndian(expected[4..]), (float)axes.Y);
        Assert.Equal(BinaryPrimitives.ReadSingleLittleEndian(expected[8..]), (float)axes.Z);
    }
}

using GyroForAlly.Controllers;

namespace GyroForAlly.Tests;

/// <summary>
/// The files hold real reports of the Ally and random ones, each with the packet that the first version of the service, in Python, made of it.
/// </summary>
public sealed class RecordedTests
{
    const uint Server = 0x12345678;
    const int ReportLength = 64;

    [Fact]
    public void DeckReportsBecomeTheSamePackets()
    {
        var data = Load("deck.bin");
        var id = Dsu.IdFor("/dev/hidraw4");
        var packet = new byte[Dsu.PadDataLength];
        var count = 0;
        for (; data.Length > 0; data = data[(ReportLength + packet.Length)..])
        {
            Assert.True(DeckController.TryDecode(data[..ReportLength], (ulong)(1000 + count * 4000), out var pad, out var sample));
            Dsu.WritePadData(packet, Server, (uint)++count, id, pad, sample);
            Assert.Equal(data.Slice(ReportLength, packet.Length), packet);
        }
        Assert.Equal(600, count);
    }

    static ReadOnlySpan<byte> Load(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Recorded", file));
}

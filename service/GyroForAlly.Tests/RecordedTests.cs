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

    [Theory]
    [InlineData("switch.bin", true)]
    [InlineData("other.bin", false)]
    public void SensorEventsBecomeTheSamePackets(string file, bool isNintendo)
    {
        var data = Load(file);
        var length = BitConverter.ToInt32(data);
        var events = data.Slice(4, length);
        var expected = data[(4 + length)..];
        var decoder = new SensorEvents(isNintendo, [4096, 4096, 4096, 14247, 14247, 14247]);
        var samples = new List<Sample>();
        // NOTE: in pieces, because a reading can arrive in two parts.
        for (; events.Length > 0; events = events[Math.Min(events.Length, 5 * InputEvent.Length)..])
            decoder.Decode(events[..Math.Min(events.Length, 5 * InputEvent.Length)], samples);

        Assert.Equal(300, samples.Count);
        var id = Dsu.IdFor("/dev/input/event9");
        var packet = new byte[Dsu.PadDataLength];
        for (var i = 0; i < samples.Count; i++)
        {
            Dsu.WritePadData(packet, Server, (uint)i + 1, id, default, samples[i]);
            Assert.Equal(expected.Slice(i * packet.Length, packet.Length), packet);
        }
    }

    [Fact]
    public void KeyEventsHoldTheSameButtons()
    {
        var pad = default(Pad);
        for (var data = Load("buttons.bin"); data.Length > 0; data = data[(InputEvent.Length + 7)..])
        {
            var expected = data.Slice(InputEvent.Length, 7);
            var next = KeyEvents.Apply(pad, data[..InputEvent.Length]);
            Assert.Equal((Buttons)BitConverter.ToUInt32(expected), next.Buttons);
            Assert.Equal((expected[4], expected[5]), (next.LeftTrigger, next.RightTrigger));
            Assert.Equal(expected[6] != 0, (next.Buttons & ~pad.Buttons) != 0);
            pad = next;
        }
    }

    static ReadOnlySpan<byte> Load(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Recorded", file));
}

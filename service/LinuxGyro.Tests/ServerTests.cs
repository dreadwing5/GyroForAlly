using System.Net;
using System.Net.Sockets;

namespace LinuxGyro.Tests;

public sealed class ServerTests
{
    static readonly byte[] id = Dsu.IdFor("/dev/hidraw4");

    [Fact]
    public void AnswersLikeTheFirstVersion()
    {
        Assert.Equal("44535553e90306005231611b7856341200001000e903", Hex(Dsu.Version(0x12345678)));
        Assert.Equal("44535553e9031000842667b0785634120100100000020202545247d43da50500", Hex(Dsu.PortInfo(0x12345678, 0, id)));
        Assert.Equal("44535553e9031000183280437856341201001000000002020000000000000000", Hex(Dsu.PortInfo(0x12345678, 0, null)));
    }

    [Fact]
    public void SendsOnlyToThoseWhoAsked()
    {
        var port = FreePort();
        using var subscribers = new Subscribers(port);
        using var asks = Client(port);
        using var silent = Client(port);

        asks.Send([.. "DSUC"u8, 0xE9, 3, 12, 0, .. new byte[8], 2, 0, 0x10, 0, .. new byte[8]]);
        silent.Send("something else that is long enough"u8);
        subscribers.Answer(id);
        subscribers.Send(id, default, default);

        Assert.Equal(1, subscribers.Count);
        Assert.Equal(Dsu.PadDataLength, asks.Receive(new byte[256]));
        Assert.Throws<SocketException>(() => silent.Receive(new byte[256]));
    }

    [Theory]
    [InlineData(20, 0, true)]
    [InlineData(-15, 0, false)]
    [InlineData(0, -10, true)]
    public void AFakeTurnAddsUp(double yaw, double pitch, bool hold)
    {
        var motion = new FakeTurn(yaw, pitch, TimeSpan.FromSeconds(2), hold, TimeSpan.Zero, 0).Motion(0).ToList();
        Assert.Equal(-yaw, motion.Sum(m => m.Sample.Turning.Y) / 250, 0.05);
        Assert.Equal(pitch, motion.Sum(m => m.Sample.Turning.X) / 250, 0.05);
        Assert.Equal(hold ? 500 : 0, motion.Count(m => m.Pad.Buttons == Buttons.LeftTrigger && m.Pad.LeftTrigger == 255));
        Assert.Equal(Math.Cos(double.DegreesToRadians(pitch)), motion[^1].Sample.Acceleration.Y, 0.001);
    }

    static Socket Client(int port)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 200 };
        socket.Connect(IPAddress.Loopback, port);
        return socket;
    }

    static int FreePort()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)socket.LocalEndPoint!).Port;
    }

    static string Hex(byte[] data) => Convert.ToHexStringLower(data);
}

using System.Net;
using System.Net.Sockets;

namespace GyroForAlly.Tests;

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
    [InlineData(20, 0)]
    [InlineData(-15, 0)]
    [InlineData(0, -10)]
    public void AFakeTurnAddsUp(double right, double up)
    {
        var motion = new FakeMotion(250).Turn(right, up, TimeSpan.FromSeconds(2)).ToList();
        Assert.Equal(500, motion.Count);
        Assert.Equal(-right, motion.Sum(m => m.Turning.Y) / 250, 0.05);
        Assert.Equal(up, motion.Sum(m => m.Turning.X) / 250, 0.05);
        Assert.Equal(Math.Cos(double.DegreesToRadians(up)), motion[^1].Acceleration.Y, 0.001);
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
